using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using HMS.Application.Common;
using HMS.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HMS.Application.Services;

public class OpInvoiceHistoryService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _user;

    private readonly IDoctorAccess _doctors;

    public OpInvoiceHistoryService(IAppDbContext db, ICurrentUserService user, IDoctorAccess? doctors = null)
    {
        _doctors = doctors ?? NoDoctorAccess.Instance;
        _db = db;
        _user = user;
    }

    private sealed record Details(string? by, string? InvoiceNumber, decimal? Total, decimal? Gross, decimal? Discount, decimal? Paid, string? Mode, string? DiscountReason,
        string? ReceiptNumber, decimal? Amount, string? Reference, string? Date, decimal? BalanceBefore, decimal? BalanceAfter,
        List<string>? Services, decimal? Added, decimal? TotalBefore, decimal? TotalAfter, decimal? Percent, string? Authority, string? To, string? Error);

    private static readonly string[] Actions = { "opinvoice.created", "opinvoice.payment", "opinvoice.services_added", "opinvoice.authority_emailed", "opinvoice.authority_email_failed" };
    private static string Rs(decimal? v) => "₹" + (v ?? 0).ToString("0.00");

    public async Task<PatientHistoryDto> Get(Guid invoiceId)
    {
        var hospitalId = _user.HospitalId ?? throw AppException.Forbidden("A hospital account is required.");
        var invoice = await _db.OpInvoices.AsNoTracking().Where(i => i.Id == invoiceId && i.HospitalId == hospitalId)
            .Select(i => new { i.Id, i.InvoiceDate, i.PatientId }).FirstOrDefaultAsync()
            ?? throw AppException.NotFound("Invoice not found.");
        await _doctors.EnsurePatientAsync(invoice.PatientId);
        var id = invoiceId.ToString();
        var events = await _db.AuditEvents.AsNoTracking()
            .Where(e => e.HospitalId == hospitalId && e.EntityType == "OpInvoice" && e.EntityId == id && Actions.Contains(e.Action))
            .OrderByDescending(e => e.OccurredAtUtc).Take(500).ToListAsync();

        var ids = events.Where(e => e.ActorUserId != null).Select(e => e.ActorUserId!.Value).Distinct().ToList();
        var names = await _db.Users.IgnoreQueryFilters().AsNoTracking().Where(u => ids.Contains(u.Id))
            .Select(u => new { u.Id, Name = string.IsNullOrEmpty(u.FullName) ? u.Username : u.FullName + " (" + u.Username + ")" })
            .ToDictionaryAsync(u => u.Id, u => u.Name);
        string NameOf(Guid? userId, string? fallback) =>
            userId != null && names.TryGetValue(userId.Value, out var n) ? n : (string.IsNullOrWhiteSpace(fallback) ? "System" : fallback!);

        var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var entries = events.Select(e =>
        {
            Details? d = null;
            try { d = e.DetailsJson == null ? null : JsonSerializer.Deserialize<Details>(e.DetailsJson, opts); } catch { }
            var changes = new List<PatientFieldChangeDto>();
            string action;
            if (e.Action == "opinvoice.created")
            {
                action = "Invoice raised";
                changes.Add(new() { Field = "Invoice total", From = "—", To = Rs(d?.Total) });
                if (!string.IsNullOrWhiteSpace(d?.Authority)) changes.Add(new() { Field = "Discount authority", From = "—", To = d!.Authority + (d.Percent.HasValue ? $" · {d.Percent:0.##}%" : "") });
                if ((d?.Discount ?? 0) > 0) changes.Add(new() { Field = "Discount", From = "—", To = Rs(d!.Discount) + (string.IsNullOrWhiteSpace(d.DiscountReason) ? "" : " (" + d.DiscountReason!.Trim() + ")") });
                if ((d?.Paid ?? 0) > 0) changes.Add(new() { Field = "Paid at billing", From = "—", To = Rs(d!.Paid) + " · " + d.Mode });
            }
            else if (e.Action == "opinvoice.services_added")
            {
                action = "Services added";
                changes.Add(new() { Field = "Services", From = "—", To = string.Join(", ", d?.Services ?? new()) });
                changes.Add(new() { Field = "Invoice total", From = Rs(d?.TotalBefore), To = Rs(d?.TotalAfter) });
            }
            else if (e.Action == "opinvoice.authority_emailed")
            {
                action = "Authority emailed";
                changes.Add(new() { Field = d?.Authority ?? "Authority", From = "—", To = d?.To ?? "" });
            }
            else if (e.Action == "opinvoice.authority_email_failed")
            {
                action = "Authority email failed";
                changes.Add(new() { Field = d?.Authority ?? "Authority", From = "—", To = d?.Error ?? "Email could not be sent" });
            }
            else
            {
                action = "Payment received";
                changes.Add(new() { Field = "Receipt " + d?.ReceiptNumber, From = "—", To = Rs(d?.Amount) + " · " + d?.Mode + (string.IsNullOrWhiteSpace(d?.Reference) ? "" : " · " + d!.Reference) });
                changes.Add(new() { Field = "Balance due", From = Rs(d?.BalanceBefore), To = Rs(d?.BalanceAfter) });
            }
            return new PatientHistoryEntryDto { AtUtc = e.OccurredAtUtc, By = NameOf(e.ActorUserId, d?.by), Action = action, Changes = changes };
        }).ToList();

        var created = events.FirstOrDefault(e => e.Action == "opinvoice.created");
        return new PatientHistoryDto
        {
            RegisteredAtUtc = invoice.InvoiceDate,
            RegisteredBy = created == null ? "System" : NameOf(created.ActorUserId, null),
            Entries = entries,
        };
    }
}
