using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HMS.Application.Common;
using HMS.Application.Common.Interfaces;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HMS.Application.Services;

public class CashEntryDto
{
    public string Id { get; set; } = string.Empty;
    public string Module { get; set; } = string.Empty;
    public string Reference { get; set; } = string.Empty;
    public DateOnly Date { get; set; }
    public decimal Amount { get; set; }
    public string Mode { get; set; } = string.Empty;
    public string Direction { get; set; } = string.Empty;
}

public class ReportsService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _user;

    private readonly IDoctorAccess _doctors;

    public ReportsService(IAppDbContext db, ICurrentUserService user, IDoctorAccess? doctors = null)
    {
        _doctors = doctors ?? NoDoctorAccess.Instance;
        _db = db;
        _user = user;
    }

    private Guid HospitalId => _user.HospitalId ?? throw AppException.Http(403, new { message = "A hospital account is required." });
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);
    private static DateOnly LocalDay(DateTime utc) => DateOnly.FromDateTime(DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime());
    private static (DateTime From, DateTime To) Window(DateOnly from, DateOnly to) =>
        (from.AddDays(-1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), to.AddDays(2).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));

    public async Task<List<CashEntryDto>> GetCash(DateOnly from, DateOnly to)
    {
        if (await _doctors.RestrictedDoctorIdAsync() != null)
            throw AppException.Http(403, new { message = "Hospital-wide figures are not available to a doctor account." });
        if (from == default || to == default || from > to || to.DayNumber - from.DayNumber > 400)
            throw AppException.Http(400, new { message = "Choose a valid date range of up to 400 days, with From on or before To." });
        var hospitalId = HospitalId;
        var (wFrom, wTo) = Window(from, to);
        var entries = new List<CashEntryDto>();

        var op = await _db.OpInvoices.Where(i => i.HospitalId == hospitalId).SelectMany(i => i.Payments.Select(p => new { p.Id, p.ReceiptNumber, p.PaymentDate, p.Amount, p.PaymentMode, i.InvoiceNumber }))
            .Where(p => p.PaymentDate >= from && p.PaymentDate <= to).ToListAsync();
        entries.AddRange(op.Select(p => new CashEntryDto { Id = p.Id.ToString(), Module = "OP billing", Reference = p.ReceiptNumber, Date = p.PaymentDate, Amount = p.Amount, Mode = p.PaymentMode, Direction = "In" }));

        var ip = await _db.AdmissionPayments.Where(p => p.HospitalId == hospitalId && p.PaymentDate >= wFrom && p.PaymentDate < wTo).ToListAsync();
        entries.AddRange(ip.Select(p => new CashEntryDto { Id = p.Id.ToString(), Module = "IP billing", Reference = p.ReceiptNumber, Date = LocalDay(p.PaymentDate), Amount = p.Amount, Mode = p.PaymentMode, Direction = "In" }));

        var sales = await _db.PharmacySales.Where(s => s.HospitalId == hospitalId && s.SoldAtUtc >= wFrom && s.SoldAtUtc < wTo && s.Total > 0).ToListAsync();
        entries.AddRange(sales.Select(s => new CashEntryDto { Id = s.Id.ToString(), Module = "Pharmacy", Reference = s.SaleNumber, Date = LocalDay(s.SoldAtUtc), Amount = s.Total, Mode = s.PaymentMode, Direction = "In" }));

        var members = await _db.PatientMemberships.Where(m => m.HospitalId == hospitalId && m.Fee > 0 && m.CreatedAtUtc >= wFrom && m.CreatedAtUtc < wTo).ToListAsync();
        entries.AddRange(members.Select(m => new CashEntryDto { Id = m.Id.ToString(), Module = "Memberships", Reference = m.MembershipNumber, Date = LocalDay(m.CreatedAtUtc), Amount = m.Fee, Mode = m.PaymentMode, Direction = "In" }));

        var outs = await _db.OperationsPayments.Where(p => p.HospitalId == hospitalId && p.PaymentDate >= from && p.PaymentDate <= to).ToListAsync();
        entries.AddRange(outs.Select(p => new CashEntryDto
        {
            Id = p.Id.ToString(), Module = p.VendorPayableId.HasValue ? "Finance" : "Doctor payments", Reference = p.Reference, Date = p.PaymentDate, Amount = p.Amount, Mode = p.Mode, Direction = "Out",
        }));

        return entries.Where(e => e.Date >= from && e.Date <= to).OrderBy(e => e.Date).ThenBy(e => e.Module).ToList();
    }
}
