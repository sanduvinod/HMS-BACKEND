using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HMS.Application.Common;
using HMS.Application.Common.Interfaces;
using HMS.Application.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace HMS.Application.Services;

public class PeriodCompareDto
{
    public decimal Current { get; set; }
    public decimal Previous { get; set; }
    public decimal? ChangePercent { get; set; }
}

public class ComparisonDto
{
    public DateOnly PreviousFrom { get; set; }
    public DateOnly PreviousTo { get; set; }
    public PeriodCompareDto? NewPatients { get; set; }
    public PeriodCompareDto? Appointments { get; set; }
    public PeriodCompareDto? CompletedAppointments { get; set; }
    public PeriodCompareDto? Admissions { get; set; }
    public PeriodCompareDto? Discharges { get; set; }
    public PeriodCompareDto? Collected { get; set; }
}

public class OperationsInsightsDto
{
    public int Appointments { get; set; }
    public decimal CompletionRate { get; set; }
    public decimal NoShowRate { get; set; }
    public decimal CancellationRate { get; set; }
    public decimal RepeatVisitRate { get; set; }
    public int PatientsSeen { get; set; }
    public List<CountPointDto> ByWeekday { get; set; } = new();
    public List<CountPointDto> ByHour { get; set; } = new();
}

public class StayInsightsDto
{
    public decimal? AverageStayDays { get; set; }
    public int Discharges { get; set; }
    public decimal? BedTurnover { get; set; }
}

public class RankedAmountDto { public string Label { get; set; } = string.Empty; public decimal Amount { get; set; } public int Count { get; set; } }

public class AgeingBucketDto { public string Label { get; set; } = string.Empty; public decimal Amount { get; set; } public int Count { get; set; } }

public class ModeTrendPointDto { public string Bucket { get; set; } = string.Empty; public Dictionary<string, decimal> ByMode { get; set; } = new(); }

public class FinancialInsightsDto
{
    public List<RankedAmountDto> OpRevenueByCategory { get; set; } = new();
    public List<RankedAmountDto> TopServices { get; set; } = new();
    public List<RankedAmountDto> OpBilledByDoctor { get; set; } = new();
    public List<ModeTrendPointDto> PaymentModeTrend { get; set; } = new();
    public List<string> PaymentModes { get; set; } = new();
    public List<AgeingBucketDto> OutstandingAgeing { get; set; } = new();
    public List<RankedAmountDto>? TopMedicines { get; set; }
}

/// <summary>Laboratory or Radiology activity in the chosen dates: how many orders, how many are finished or still open, and what was billed.</summary>
public class DiagnosticDepartmentDto
{
    public string Department { get; set; } = string.Empty;
    /// <summary>Orders raised in the range, not counting cancelled ones.</summary>
    public int Total { get; set; }
    /// <summary>Orders whose report is released.</summary>
    public int Completed { get; set; }
    /// <summary>Orders still on the way: waiting for payment, sample or result.</summary>
    public int Pending { get; set; }
    public int Cancelled { get; set; }
    /// <summary>OP invoice lines plus IP charges in this department, dated in the range.</summary>
    public decimal Revenue { get; set; }
    public List<RankedAmountDto> TopServices { get; set; } = new();
}

public class AnalyticsFilterDto { public Guid? DoctorId { get; set; } public string? PaymentMode { get; set; } }
public class DoctorOptionDto { public Guid Id { get; set; } public string Name { get; set; } = string.Empty; }

public class AnalyticsInsightsDto
{
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public string Granularity { get; set; } = "day";
    public AnalyticsFilterDto Filter { get; set; } = new();
    public List<DoctorOptionDto> DoctorOptions { get; set; } = new();
    public ComparisonDto Comparison { get; set; } = new();
    public OperationsInsightsDto? Operations { get; set; }
    public StayInsightsDto? Stays { get; set; }
    public FinancialInsightsDto? Financial { get; set; }
    /// <summary>One entry each for the departments the caller may see (Laboratory, Radiology).</summary>
    public List<DiagnosticDepartmentDto> Diagnostics { get; set; } = new();
}

public class AnalyticsInsightsService
{
    private const int MaxDays = 400, MonthlyAbove = 92;
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _user;
    private readonly TimeSpan _offset;

    private readonly IDoctorAccess _doctors;

    public AnalyticsInsightsService(IAppDbContext db, ICurrentUserService user, IConfiguration config, IDoctorAccess? doctors = null)
    {
        _doctors = doctors ?? NoDoctorAccess.Instance;
        _db = db;
        _user = user;
        _offset = AnalyticsService.ResolveOffset(config["Analytics:TimeZone"] is { Length: > 0 } z ? z : "Asia/Kolkata");
    }

    private Guid HospitalId => _user.HospitalId ?? throw AppException.Http(403, new { message = "A hospital account is required." });

    public async Task<AnalyticsInsightsDto> Get(DateOnly from, DateOnly to, Guid? doctorId, string? paymentMode, CancellationToken ct)
    {
        if (await _doctors.RestrictedDoctorIdAsync() != null)
            throw AppException.Http(403, new { message = "Hospital-wide figures are not available to a doctor account." });
        if (from == default || to == default || from > to || to.DayNumber - from.DayNumber + 1 > MaxDays)
            throw AppException.Http(400, new { message = $"Choose a valid date range of up to {MaxDays} days, with From on or before To." });
        var hid = HospitalId;
        var mode = string.IsNullOrWhiteSpace(paymentMode) ? null : paymentMode.Trim();
        if (doctorId.HasValue && !await _db.Doctors.AsNoTracking().AnyAsync(d => d.Id == doctorId.Value && d.HospitalId == hid, ct))
            throw AppException.Http(404, new { message = "Doctor not found." });

        var days = to.DayNumber - from.DayNumber + 1;
        var prevTo = from.AddDays(-1);
        var prevFrom = prevTo.AddDays(-(days - 1));
        var monthly = days > MonthlyAbove;
        var minutes = (int)_offset.TotalMinutes;

        var dto = new AnalyticsInsightsDto
        {
            From = from, To = to, Granularity = monthly ? "month" : "day",
            Filter = new AnalyticsFilterDto { DoctorId = doctorId, PaymentMode = mode },
            Comparison = new ComparisonDto { PreviousFrom = prevFrom, PreviousTo = prevTo },
        };

        var canPatients = _user.Has(Permissions.PatientsRead);
        var canAppts = _user.Has(Permissions.AppointmentsRead);
        var canAdm = _user.Has(Permissions.AdmissionsRead);
        var canBeds = _user.Has(Permissions.BedsRead);
        var canRevenue = _user.Has(Permissions.ReportsCashRead);
        var canBilling = _user.Has(Permissions.BillingRead);
        var canPharmacy = _user.Has(Permissions.PharmacyDispense);

        Range Cur() => new(from, to, Utc(from), Utc(to.AddDays(1)));
        Range Prev() => new(prevFrom, prevTo, Utc(prevFrom), Utc(prevTo.AddDays(1)));
        var cur = Cur(); var prev = Prev();

        if (canPatients) dto.Comparison.NewPatients = Compare(await NewPatients(hid, cur, ct), await NewPatients(hid, prev, ct));
        if (canAppts)
        {
            dto.Comparison.Appointments = Compare(await ApptCount(hid, cur, doctorId, false, ct), await ApptCount(hid, prev, doctorId, false, ct));
            dto.Comparison.CompletedAppointments = Compare(await ApptCount(hid, cur, doctorId, true, ct), await ApptCount(hid, prev, doctorId, true, ct));
            dto.Operations = await Operations(hid, cur, doctorId, ct);
            dto.DoctorOptions = await _db.Appointments.AsNoTracking().Where(a => a.HospitalId == hid && a.AppointmentDate >= from && a.AppointmentDate <= to)
                .GroupBy(a => a.DoctorId).Select(g => new DoctorOptionDto { Id = g.Key, Name = g.Max(x => x.DoctorName) }).OrderBy(d => d.Name).Take(300).ToListAsync(ct);
        }
        if (canAdm)
        {
            var (aCur, dCur) = await AdmissionCounts(hid, cur, doctorId, ct);
            var (aPrev, dPrev) = await AdmissionCounts(hid, prev, doctorId, ct);
            dto.Comparison.Admissions = Compare(aCur, aPrev);
            dto.Comparison.Discharges = Compare(dCur, dPrev);
            dto.Stays = await Stays(hid, cur, doctorId, canBeds, ct);
        }
        if (canRevenue)
        {
            dto.Comparison.Collected = Compare(await Collected(hid, cur, minutes, mode, ct), await Collected(hid, prev, minutes, mode, ct));
        }
        if (canRevenue || canBilling || canPharmacy)
            dto.Financial = await Financial(hid, cur, minutes, monthly, mode, canRevenue, canBilling, canPharmacy, ct);
        dto.Diagnostics = await DiagnosticsInsights(hid, cur, canBilling, ct);
        return dto;
    }

    private async Task<List<DiagnosticDepartmentDto>> DiagnosticsInsights(Guid hid, Range r, bool canBilling, CancellationToken ct)
    {
        var result = new List<DiagnosticDepartmentDto>();
        foreach (var department in new[] { "Laboratory", "Radiology" })
        {
            if (!_user.Has(department == "Radiology" ? Permissions.RadiologyRead : Permissions.LabRead)) continue;
            var orders = _db.DiagnosticOrders.AsNoTracking().Where(o => o.HospitalId == hid && o.Department == department && o.CreatedAtUtc >= r.Start && o.CreatedAtUtc < r.End);
            var byStatus = await orders.GroupBy(o => o.Status).Select(g => new { Status = g.Key, N = g.Count() }).ToListAsync(ct);
            int Count(Func<string, bool> pick) => byStatus.Where(x => pick(x.Status)).Sum(x => x.N);
            var item = new DiagnosticDepartmentDto
            {
                Department = department,
                Cancelled = Count(s => s == "Cancelled"),
                Completed = Count(s => s == "Completed"),
                Pending = Count(s => s != "Completed" && s != "Cancelled"),
            };
            item.Total = item.Completed + item.Pending;
            if (canBilling)
            {
                var opLines = _db.OpInvoiceLines.AsNoTracking().Where(l => l.Category == department)
                    .Join(_db.OpInvoices.AsNoTracking().Where(i => i.HospitalId == hid && i.InvoiceDate >= r.Start && i.InvoiceDate < r.End), l => l.InvoiceId, i => i.Id, (l, i) => l);
                var op = await opLines.SumAsync(l => (decimal?)l.LineTotal, ct) ?? 0m;
                var ip = await _db.AdmissionCharges.AsNoTracking().Where(c => c.HospitalId == hid && c.Category == department && c.ChargeDate >= r.From && c.ChargeDate <= r.To)
                    .SumAsync(c => (decimal?)c.TotalPrice, ct) ?? 0m;
                item.Revenue = op + ip;
                item.TopServices = await opLines.GroupBy(l => l.ItemName).Select(g => new RankedAmountDto { Label = g.Key, Amount = g.Sum(x => x.LineTotal), Count = g.Sum(x => x.Quantity) })
                    .OrderByDescending(x => x.Amount).ThenBy(x => x.Label).Take(5).ToListAsync(ct);
            }
            result.Add(item);
        }
        return result;
    }

    private readonly record struct Range(DateOnly From, DateOnly To, DateTime Start, DateTime End);

    private DateTime Utc(DateOnly localDay) => localDay.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc) - _offset;

    private static PeriodCompareDto Compare(decimal current, decimal previous) => new()
    {
        Current = current, Previous = previous,
        ChangePercent = previous == 0 ? null : Math.Round((current - previous) * 100m / previous, 1),
    };

    private static string Bucket(DateOnly d, bool monthly) => monthly ? $"{d.Year:D4}-{d.Month:D2}" : d.ToString("yyyy-MM-dd");

    private static List<string> Buckets(DateOnly from, DateOnly to, bool monthly)
    {
        var list = new List<string>();
        for (var d = from; d <= to; d = d.AddDays(1))
        {
            var b = Bucket(d, monthly);
            if (list.Count == 0 || list[^1] != b) list.Add(b);
        }
        return list;
    }

    private static decimal Pct(int part, int whole) => whole == 0 ? 0 : Math.Round(part * 100m / whole, 1);

    private async Task<int> NewPatients(Guid hid, Range r, CancellationToken ct)
        => await _db.Patients.AsNoTracking().CountAsync(p => p.HospitalId == hid && p.RegisteredDate >= r.From && p.RegisteredDate <= r.To, ct);

    private IQueryable<HMS.Domain.Entities.Appointment> Appts(Guid hid, Range r, Guid? doctorId)
    {
        var q = _db.Appointments.AsNoTracking().Where(a => a.HospitalId == hid && a.AppointmentDate >= r.From && a.AppointmentDate <= r.To);
        return doctorId.HasValue ? q.Where(a => a.DoctorId == doctorId.Value) : q;
    }

    private async Task<int> ApptCount(Guid hid, Range r, Guid? doctorId, bool completedOnly, CancellationToken ct)
        => completedOnly ? await Appts(hid, r, doctorId).CountAsync(a => a.Status == "Completed", ct) : await Appts(hid, r, doctorId).CountAsync(ct);

    private async Task<(int Admitted, int Discharged)> AdmissionCounts(Guid hid, Range r, Guid? doctorId, CancellationToken ct)
    {
        var q = _db.Admissions.AsNoTracking().Where(a => a.HospitalId == hid);
        if (doctorId.HasValue) q = q.Where(a => a.DoctorId == doctorId.Value);
        var admitted = await q.CountAsync(a => a.AdmissionDate >= r.Start && a.AdmissionDate < r.End, ct);
        var discharged = await q.CountAsync(a => a.Status == "Discharged" && a.DischargeDate != null && a.DischargeDate >= r.Start && a.DischargeDate < r.End, ct);
        return (admitted, discharged);
    }

    private async Task<decimal> Collected(Guid hid, Range r, int minutes, string? mode, CancellationToken ct)
    {
        var op = _db.OpInvoicePayments.AsNoTracking().Where(p => p.HospitalId == hid && p.PaymentDate >= r.From && p.PaymentDate <= r.To);
        var ip = _db.AdmissionPayments.AsNoTracking().Where(p => p.HospitalId == hid && p.PaymentDate >= r.Start && p.PaymentDate < r.End);
        var rx = _db.PharmacySales.AsNoTracking().Where(s => s.HospitalId == hid && s.SoldAtUtc >= r.Start && s.SoldAtUtc < r.End && s.Total > 0);
        if (mode != null) { op = op.Where(p => p.PaymentMode == mode); ip = ip.Where(p => p.PaymentMode == mode); rx = rx.Where(s => s.PaymentMode == mode); }
        return (await op.SumAsync(p => (decimal?)p.Amount, ct) ?? 0) + (await ip.SumAsync(p => (decimal?)p.Amount, ct) ?? 0) + (await rx.SumAsync(s => (decimal?)s.Total, ct) ?? 0);
    }

    private async Task<OperationsInsightsDto> Operations(Guid hid, Range r, Guid? doctorId, CancellationToken ct)
    {
        var q = Appts(hid, r, doctorId);
        var byStatus = await q.GroupBy(a => a.Status).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct);
        var total = byStatus.Sum(x => x.N);
        int Of(string s) => byStatus.Where(x => string.Equals(x.Key, s, StringComparison.OrdinalIgnoreCase)).Sum(x => x.N);
        var perPatient = await q.GroupBy(a => a.PatientId).Select(g => g.Count()).ToListAsync(ct);
        var days = await q.GroupBy(a => a.AppointmentDate).Select(g => new { Day = g.Key, N = g.Count() }).ToListAsync(ct);
        var weekdays = new[] { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };
        var perWeekday = new int[7];
        foreach (var d in days) perWeekday[((int)d.Day.DayOfWeek + 6) % 7] += d.N;
        var hours = await q.Where(a => a.AppointmentTime.Length >= 2)
            .GroupBy(a => a.AppointmentTime.Substring(0, 2)).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct);
        return new OperationsInsightsDto
        {
            Appointments = total,
            CompletionRate = Pct(Of("Completed"), total),
            NoShowRate = Pct(Of("No Show"), total),
            CancellationRate = Pct(Of("Cancelled"), total),
            PatientsSeen = perPatient.Count,
            RepeatVisitRate = Pct(perPatient.Count(n => n > 1), perPatient.Count),
            ByWeekday = weekdays.Select((w, i) => new CountPointDto { Label = w, Count = perWeekday[i] }).ToList(),
            ByHour = hours.Where(h => h.Key.All(char.IsDigit)).OrderBy(h => h.Key).Select(h => new CountPointDto { Label = h.Key + ":00", Count = h.N }).ToList(),
        };
    }

    private async Task<StayInsightsDto> Stays(Guid hid, Range r, Guid? doctorId, bool canBeds, CancellationToken ct)
    {
        var q = _db.Admissions.AsNoTracking().Where(a => a.HospitalId == hid && a.Status == "Discharged" && a.DischargeDate != null && a.DischargeDate >= r.Start && a.DischargeDate < r.End);
        if (doctorId.HasValue) q = q.Where(a => a.DoctorId == doctorId.Value);
        var n = await q.CountAsync(ct);
        var avg = n == 0 ? (double?)null : await q.AverageAsync(a => (double?)(a.DischargeDate!.Value - a.AdmissionDate).TotalSeconds, ct);
        decimal? turnover = null;
        if (canBeds)
        {
            var beds = await _db.Beds.AsNoTracking().CountAsync(b => b.HospitalId == hid, ct);
            if (beds > 0) turnover = Math.Round((decimal)n / beds, 2);
        }
        return new StayInsightsDto { Discharges = n, AverageStayDays = avg.HasValue ? Math.Round((decimal)avg.Value / 86400m, 1) : null, BedTurnover = turnover };
    }

    private async Task<FinancialInsightsDto> Financial(Guid hid, Range r, int minutes, bool monthly, string? mode, bool canRevenue, bool canBilling, bool canPharmacy, CancellationToken ct)
    {
        var f = new FinancialInsightsDto();
        if (canBilling)
        {
            var lines = _db.OpInvoiceLines.AsNoTracking()
                .Join(_db.OpInvoices.AsNoTracking().Where(i => i.HospitalId == hid && i.InvoiceDate >= r.Start && i.InvoiceDate < r.End), l => l.InvoiceId, i => i.Id, (l, i) => l);
            f.OpRevenueByCategory = await lines.GroupBy(l => l.Category).Select(g => new RankedAmountDto { Label = g.Key, Amount = g.Sum(x => x.LineTotal), Count = g.Sum(x => x.Quantity) })
                .OrderByDescending(x => x.Amount).Take(12).ToListAsync(ct);
            f.TopServices = await lines.GroupBy(l => l.ItemName).Select(g => new RankedAmountDto { Label = g.Key, Amount = g.Sum(x => x.LineTotal), Count = g.Sum(x => x.Quantity) })
                .OrderByDescending(x => x.Amount).ThenBy(x => x.Label).Take(10).ToListAsync(ct);
            f.OpBilledByDoctor = await _db.OpInvoices.AsNoTracking().Where(i => i.HospitalId == hid && i.InvoiceDate >= r.Start && i.InvoiceDate < r.End && i.DoctorName != null && i.DoctorName != "")
                .GroupBy(i => i.DoctorName).Select(g => new RankedAmountDto { Label = g.Key, Amount = g.Sum(x => x.NetTotal), Count = g.Count() })
                .OrderByDescending(x => x.Amount).ThenBy(x => x.Label).Take(10).ToListAsync(ct);

            var now = DateTime.UtcNow;
            var opOpen = await _db.OpInvoices.AsNoTracking().Where(i => i.HospitalId == hid && i.BalanceDue > 0).Select(i => new { i.InvoiceDate, i.BalanceDue }).ToListAsync(ct);
            var ipOpen = await _db.Admissions.AsNoTracking().Where(a => a.HospitalId == hid && a.Status == "Discharged" && a.BalanceDue > 0)
                .Select(a => new { Date = a.DischargeDate ?? a.AdmissionDate, a.BalanceDue }).ToListAsync(ct);
            var ages = opOpen.Select(x => (Days: (now - x.InvoiceDate).TotalDays, Amt: x.BalanceDue)).Concat(ipOpen.Select(x => (Days: (now - x.Date).TotalDays, Amt: x.BalanceDue))).ToList();
            f.OutstandingAgeing = new[] { ("0-30 days", 0, 30), ("31-60 days", 31, 60), ("61-90 days", 61, 90), ("Over 90 days", 91, int.MaxValue) }
                .Select(b => new AgeingBucketDto
                {
                    Label = b.Item1,
                    Amount = ages.Where(a => Math.Floor(a.Days) >= b.Item2 && Math.Floor(a.Days) <= b.Item3).Sum(a => a.Amt),
                    Count = ages.Count(a => Math.Floor(a.Days) >= b.Item2 && Math.Floor(a.Days) <= b.Item3),
                }).ToList();
        }
        if (canRevenue)
        {
            var op = _db.OpInvoicePayments.AsNoTracking().Where(p => p.HospitalId == hid && p.PaymentDate >= r.From && p.PaymentDate <= r.To);
            var ip = _db.AdmissionPayments.AsNoTracking().Where(p => p.HospitalId == hid && p.PaymentDate >= r.Start && p.PaymentDate < r.End);
            var rx = _db.PharmacySales.AsNoTracking().Where(s => s.HospitalId == hid && s.SoldAtUtc >= r.Start && s.SoldAtUtc < r.End && s.Total > 0);
            if (mode != null) { op = op.Where(p => p.PaymentMode == mode); ip = ip.Where(p => p.PaymentMode == mode); rx = rx.Where(s => s.PaymentMode == mode); }
            var a = await op.GroupBy(p => new { p.PaymentDate, p.PaymentMode }).Select(g => new { Day = g.Key.PaymentDate, Mode = g.Key.PaymentMode, Sum = g.Sum(x => x.Amount) }).ToListAsync(ct);
            var b = await ip.GroupBy(p => new { Day = p.PaymentDate.AddMinutes(minutes).Date, p.PaymentMode }).Select(g => new { g.Key.Day, Mode = g.Key.PaymentMode, Sum = g.Sum(x => x.Amount) }).ToListAsync(ct);
            var c = await rx.GroupBy(s => new { Day = s.SoldAtUtc.AddMinutes(minutes).Date, s.PaymentMode }).Select(g => new { g.Key.Day, Mode = g.Key.PaymentMode, Sum = g.Sum(x => x.Total) }).ToListAsync(ct);
            var rows = a.Select(x => (Day: x.Day, Mode: x.Mode, Amt: x.Sum))
                .Concat(b.Select(x => (Day: DateOnly.FromDateTime(x.Day), Mode: x.Mode, Amt: x.Sum)))
                .Concat(c.Select(x => (Day: DateOnly.FromDateTime(x.Day), Mode: x.Mode, Amt: x.Sum)))
                .Select(x => (x.Day, Mode: string.IsNullOrWhiteSpace(x.Mode) ? "Not recorded" : x.Mode, x.Amt)).ToList();
            f.PaymentModes = rows.GroupBy(x => x.Mode).OrderByDescending(g => g.Sum(x => x.Amt)).Select(g => g.Key).ToList();
            var byBucket = rows.GroupBy(x => Bucket(x.Day, monthly)).ToDictionary(g => g.Key, g => g.GroupBy(x => x.Mode).ToDictionary(m => m.Key, m => m.Sum(x => x.Amt)));
            f.PaymentModeTrend = Buckets(r.From, r.To, monthly).Select(k => new ModeTrendPointDto
            {
                Bucket = k, ByMode = f.PaymentModes.ToDictionary(m => m, m => byBucket.GetValueOrDefault(k)?.GetValueOrDefault(m) ?? 0m),
            }).ToList();
        }
        if (canPharmacy)
        {
            f.TopMedicines = await _db.PharmacySaleLines.AsNoTracking()
                .Join(_db.PharmacySales.AsNoTracking().Where(s => s.HospitalId == hid && s.SoldAtUtc >= r.Start && s.SoldAtUtc < r.End), l => l.SaleId, s => s.Id, (l, s) => l)
                .GroupBy(l => l.MedicineName)
                .Select(g => new RankedAmountDto { Label = g.Key, Amount = g.Sum(x => x.Rate * (x.Quantity - x.ReturnedQuantity)), Count = g.Sum(x => x.Quantity - x.ReturnedQuantity) })
                .OrderByDescending(x => x.Amount).ThenBy(x => x.Label).Take(10).ToListAsync(ct);
        }
        return f;
    }
}
