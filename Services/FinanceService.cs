using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using HMS.Application.Common;
using HMS.Application.Common.Interfaces;
using HMS.Application.DTOs;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HMS.Application.Services;

public class FinanceService
{
    public static readonly IReadOnlyList<string> PaymentModes = new[] { "Cash", "UPI", "Card", "Bank transfer" };
    public static readonly IReadOnlyList<string> Priorities = new[] { "Routine", "High", "Urgent" };

    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _user;
    private readonly INumberSequence _numbers;

    private readonly IDoctorAccess _doctors;

    public FinanceService(IAppDbContext db, ICurrentUserService user, INumberSequence numbers, IDoctorAccess? doctors = null)
    {
        _doctors = doctors ?? NoDoctorAccess.Instance;
        _db = db;
        _user = user;
        _numbers = numbers;
    }

    private Guid HospitalId => _user.HospitalId ?? throw AppException.Http(403, new { message = "A hospital account is required." });
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    public async Task<List<DoctorEarningDto>> GetEarnings()
    {
        var hospitalId = HospitalId;
        var me = await _doctors.RestrictedDoctorIdAsync();
        var rows = await _db.DoctorEarnings.Include(e => e.Payments).Where(e => e.HospitalId == hospitalId && (me == null || e.DoctorId == me)).OrderByDescending(e => e.CreatedAtUtc).ToListAsync();
        return rows.Select(ToDto).ToList();
    }

    public async Task<OperationsPageDto<DoctorEarningDto>> GetEarningPage(int page, int pageSize)
    {
        var hospitalId = HospitalId;
        page = Math.Max(page, 1); pageSize = Math.Clamp(pageSize, 1, 100);
        var me = await _doctors.RestrictedDoctorIdAsync();
        var query = _db.DoctorEarnings.AsNoTracking().Where(e => e.HospitalId == hospitalId && (me == null || e.DoctorId == me));
        var total = await query.CountAsync();
        var rows = await query.OrderByDescending(e => e.CreatedAtUtc).ThenBy(e => e.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .Include(e => e.Payments).ToListAsync();
        return new OperationsPageDto<DoctorEarningDto> { Items = rows.Select(ToDto).ToList(), TotalCount = total, Page = page, PageSize = pageSize };
    }

    public async Task<DoctorEarningDto> CreateEarning(CreateDoctorEarningRequest r)
    {
        if (await _doctors.RestrictedDoctorIdAsync() != null)
            throw AppException.Http(403, new { message = "This is not available to a doctor account." });
        var hospitalId = HospitalId;
        var number = (r.SourceNumber ?? "").Trim();
        var doctor = await _db.Doctors.Include(d => d.Employee).FirstOrDefaultAsync(d => d.Id == r.DoctorId && d.HospitalId == hospitalId && d.IsActive);
        if (doctor == null || number.Length == 0) throw AppException.Http(400, new { message = "Select a bill and active doctor." });
        if (await _db.DoctorEarnings.AnyAsync(e => e.HospitalId == hospitalId && e.SourceNumber == number))
            throw AppException.Http(409, new { message = "This bill already has a doctor-share entry." });

        var (type, lines, billedAtUtc) = await BillLinesAsync(hospitalId, number);
        var tariff = await TariffAtAsync(hospitalId, doctor.Id, billedAtUtc);
        decimal op = 100 - (tariff?.HospitalOpSharePercentage ?? 100), ip = 100 - (tariff?.HospitalIpSharePercentage ?? 100),
            diagnostic = 100 - (tariff?.HospitalDiagnosticSharePercentage ?? 100), pharmacy = 100 - (tariff?.HospitalPharmacySharePercentage ?? 100);

        var total = lines.Sum(l => Math.Round(l.Amount * (l.Category == "IP" ? ip : l.Category == "Pharmacy" ? pharmacy
            : l.Category is "Laboratory" or "Radiology" ? diagnostic : op) / 100m, 2, MidpointRounding.AwayFromZero));
        if (total <= 0) throw AppException.Http(400, new { message = "Configure a positive share for this bill category before saving." });

        var discounted = await _db.OpInvoices.AsNoTracking().Where(i => i.HospitalId == hospitalId && i.InvoiceNumber == number && i.DiscountAmount > 0)
            .Select(i => new { i.DiscountAuthorityName, i.DiscountPercent, i.DiscountAmount }).FirstOrDefaultAsync();
        var discountNote = discounted == null ? "" : discounted.DiscountAuthorityName != null
            ? $" · Discount {discounted.DiscountPercent:0.##}% authorised by {discounted.DiscountAuthorityName} (₹{discounted.DiscountAmount:0.00}) already deducted"
            : $" · Discount ₹{discounted.DiscountAmount:0.00} already deducted";

        var breakdown = $"OP {op:0.##}% · IP {ip:0.##}% · Diagnostics {diagnostic:0.##}% · Pharmacy {pharmacy:0.##}%" + discountNote;
        if (breakdown.Length > 200) breakdown = breakdown[..199] + "…";
        var year = DateTime.Now.Year;
        var earning = new DoctorEarning
        {
            Id = Guid.NewGuid(), HospitalId = hospitalId,
            EarningNumber = $"DP-{year}-{await _numbers.NextAsync(hospitalId, $"doctor-earning:{year}"):D5}",
            SourceNumber = number, SourceType = type, DoctorId = doctor.Id, DoctorName = DoctorName(doctor),
            EntitledOn = Today, Total = total,
            Breakdown = breakdown,
        };
        _db.DoctorEarnings.Add(earning);
        await _db.SaveChangesAsync();
        return ToDto(earning);
    }

    private async Task<DoctorTariffSchedule?> TariffAtAsync(Guid hospitalId, Guid doctorId, DateTime billedAtUtc)
    {
        var day = DateOnly.FromDateTime(billedAtUtc);
        var covering = await _db.DoctorTariffSchedules
            .Where(t => t.DoctorId == doctorId && t.HospitalId == hospitalId && t.EffectiveFromDate <= day && (t.EffectiveToDate == null || t.EffectiveToDate >= day))
            .ToListAsync();
        return covering.Where(t => t.CreatedAtUtc <= billedAtUtc).OrderByDescending(t => t.CreatedAtUtc).FirstOrDefault()
               ?? covering.OrderBy(t => t.CreatedAtUtc).FirstOrDefault();
    }

    private async Task<(string Type, List<(string Category, decimal Amount)> Lines, DateTime BilledAtUtc)> BillLinesAsync(Guid hospitalId, string number)
    {
        var invoice = await _db.OpInvoices.Include(i => i.Lines).FirstOrDefaultAsync(i => i.HospitalId == hospitalId && i.InvoiceNumber == number);
        if (invoice != null)
        {
            var lines = new List<(string, decimal)>();
            decimal gross = 0, allocated = 0;
            var ordered = invoice.Lines.ToList();
            for (var i = 0; i < ordered.Count; i++)
            {
                gross += ordered[i].Price * ordered[i].Quantity;
                var upTo = i == ordered.Count - 1 ? invoice.NetTotal
                    : Math.Round(gross * invoice.NetTotal / (invoice.GrossSubtotal == 0 ? 1 : invoice.GrossSubtotal), 2, MidpointRounding.AwayFromZero);
                lines.Add((ordered[i].Category, upTo - allocated));
                allocated = upTo;
            }
            return ("OP invoice", lines, invoice.CreatedAtUtc);
        }
        var admission = await _db.Admissions.FirstOrDefaultAsync(a => a.HospitalId == hospitalId && a.AdmissionNumber == number);
        if (admission != null)
        {
            if (admission.Status != "Discharged") throw AppException.Http(400, new { message = "Only a final (discharged) IP bill can be allocated." });
            return ("Admission", new() { ("IP", admission.NetTotal) }, admission.DischargeDate ?? admission.UpdatedAtUtc);
        }
        var sale = await _db.PharmacySales.FirstOrDefaultAsync(s => s.HospitalId == hospitalId && s.SaleNumber == number);
        if (sale != null) return ("Pharmacy sale", new() { ("Pharmacy", sale.Total) }, sale.SoldAtUtc);
        throw AppException.Http(400, new { message = "Bill not found." });
    }

    public async Task<DoctorEarningDto> PayEarning(Guid id, RecordOperationsPaymentRequest r)
    {
        if (await _doctors.RestrictedDoctorIdAsync() != null)
            throw AppException.Http(403, new { message = "This is not available to a doctor account." });
        var hospitalId = HospitalId;
        var earning = await _db.DoctorEarnings.Include(e => e.Payments).FirstOrDefaultAsync(e => e.Id == id && e.HospitalId == hospitalId)
            ?? throw AppException.Http(404, new { message = "Doctor payment entry not found." });
        var payment = Payment(r, earning.Total, earning.Payments, earning.EntitledOn, hospitalId, p => p.DoctorEarningId = earning.Id);
        earning.Payments.Add(payment);
        earning.PaidTotal += payment.Amount;
        await _db.SaveChangesAsync();
        return ToDto(earning);
    }

    private OperationsPayment Payment(RecordOperationsPaymentRequest r, decimal total, IEnumerable<OperationsPayment> existing, DateOnly accountDate, Guid hospitalId, Action<OperationsPayment> link)
    {
        var balance = total - existing.Sum(p => p.Amount);
        if (r.Amount <= 0 || r.Amount != Math.Round(r.Amount, 2) || r.Amount > balance)
            throw AppException.Http(400, new { message = "Payment must be positive and no more than the balance." });
        if (r.PaymentDate == default || r.PaymentDate > Today) throw AppException.Http(400, new { message = "Choose a valid payment date, today or earlier." });
        if (r.PaymentDate < accountDate) throw AppException.Http(400, new { message = "Payment cannot precede the account date." });
        if (!PaymentModes.Contains(r.Mode)) throw AppException.Http(400, new { message = "Choose a payment mode." });
        var reference = (r.Reference ?? "").Trim();
        if (r.Mode != "Cash" && reference.Length == 0) throw AppException.Http(400, new { message = "Enter the transaction reference." });
        var payment = new OperationsPayment
        {
            Id = Guid.NewGuid(), HospitalId = hospitalId, PaymentDate = r.PaymentDate, Amount = r.Amount, Mode = r.Mode,
            Reference = reference.Length > 100 ? reference[..100] : reference, RecordedByUserId = _user.UserId,
        };
        link(payment);
        return payment;
    }

    private static string DoctorName(Doctor doctor)
    {
        var name = doctor.Employee == null ? "Doctor" : $"{doctor.Employee.FirstName} {doctor.Employee.LastName}".Trim();
        return name.StartsWith("Dr", StringComparison.OrdinalIgnoreCase) ? name : "Dr. " + name;
    }

    private static string Limit(string? value, int max)
    {
        var v = (value ?? "").Trim();
        return v.Length > max ? v[..max] : v;
    }

    private static OperationsPaymentDto ToDto(OperationsPayment p) => new() { Id = p.Id, PaymentDate = p.PaymentDate, Amount = p.Amount, Mode = p.Mode, Reference = p.Reference };

    private static DoctorEarningDto ToDto(DoctorEarning e) => new()
    {
        Id = e.Id, EarningNumber = e.EarningNumber, SourceNumber = e.SourceNumber, SourceType = e.SourceType, DoctorId = e.DoctorId,
        DoctorName = e.DoctorName, EntitledOn = e.EntitledOn, Total = e.Total, Breakdown = e.Breakdown,
        Payments = e.Payments.OrderBy(x => x.PaymentDate).ThenBy(x => x.CreatedAtUtc).Select(ToDto).ToList(),
    };
}
