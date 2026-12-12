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

public class CountPointDto { public string Label { get; set; } = string.Empty; public int Count { get; set; } }
public class AmountPointDto { public string Label { get; set; } = string.Empty; public decimal Amount { get; set; } }
public class TrendPointDto { public string Bucket { get; set; } = string.Empty; public int Value { get; set; } }
public class DualTrendPointDto { public string Bucket { get; set; } = string.Empty; public int Outpatient { get; set; } public int Inpatient { get; set; } public int Discharges { get; set; } }
public class CollectionPointDto { public string Bucket { get; set; } = string.Empty; public decimal OpBilling { get; set; } public decimal IpBilling { get; set; } public decimal Pharmacy { get; set; } }
public class DoctorStatDto { public Guid DoctorId { get; set; } public string Name { get; set; } = string.Empty; public string Specialization { get; set; } = string.Empty; public int Appointments { get; set; } public int Completed { get; set; } public decimal ConsultationFees { get; set; } }
public class WardOccupancyDto { public string Ward { get; set; } = string.Empty; public int Total { get; set; } public int Occupied { get; set; } }

public class PatientAnalyticsDto
{
    public int TotalActive { get; set; }
    public int NewInRange { get; set; }
    public List<TrendPointDto> Registrations { get; set; } = new();
    public List<CountPointDto> ByGender { get; set; } = new();
}

public class AppointmentAnalyticsDto
{
    public int Total { get; set; }
    public List<CountPointDto> ByStatus { get; set; } = new();
    public List<CountPointDto> BySpecialization { get; set; } = new();
    public List<DoctorStatDto> TopDoctors { get; set; } = new();
}

public class AdmissionAnalyticsDto
{
    public int CurrentlyAdmitted { get; set; }
    public int AdmittedInRange { get; set; }
    public int DischargedInRange { get; set; }
    public decimal? AverageStayDays { get; set; }
}

public class BedAnalyticsDto
{
    public int Total { get; set; }
    public int Occupied { get; set; }
    public decimal OccupancyPercent { get; set; }
    public List<CountPointDto> ByStatus { get; set; } = new();
    public List<WardOccupancyDto> ByWard { get; set; } = new();
}

public class RevenueAnalyticsDto
{
    public decimal TotalCollected { get; set; }
    public List<CollectionPointDto> Trend { get; set; } = new();
    public List<AmountPointDto> BySource { get; set; } = new();
    public List<AmountPointDto> ByPaymentMode { get; set; } = new();
}

public class OutstandingAnalyticsDto
{
    public decimal OpOutstanding { get; set; }
    public int OpInvoicesWithBalance { get; set; }
    public decimal IpOutstanding { get; set; }
    public int IpAdmissionsWithBalance { get; set; }
}

public class AnalyticsOverviewDto
{
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public string Granularity { get; set; } = "day";
    public string TimeZone { get; set; } = string.Empty;
    public DateTime GeneratedAtUtc { get; set; }
    public PatientAnalyticsDto? Patients { get; set; }
    public AppointmentAnalyticsDto? Appointments { get; set; }
    public List<DualTrendPointDto>? IpOpTrend { get; set; }
    public AdmissionAnalyticsDto? Admissions { get; set; }
    public BedAnalyticsDto? Beds { get; set; }
    public RevenueAnalyticsDto? Revenue { get; set; }
    public OutstandingAnalyticsDto? Outstanding { get; set; }
}

public class AnalyticsService
{
    private const int MaxDays = 400, MonthlyAbove = 92;
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _user;
    private readonly TimeSpan _offset;
    private readonly string _zoneId;

    private readonly Microsoft.Extensions.Caching.Memory.IMemoryCache? _cache;
    private readonly int _cacheSeconds;

    public AnalyticsService(IAppDbContext db, ICurrentUserService user, IConfiguration config, Microsoft.Extensions.Caching.Memory.IMemoryCache? cache = null, IDoctorAccess? doctors = null)
    {
        _doctors = doctors ?? NoDoctorAccess.Instance;
        _db = db;
        _user = user;
        _cache = cache;
        _cacheSeconds = int.TryParse(config["Analytics:CacheSeconds"], out var cs) && cs >= 0 ? cs : 30;
        _zoneId = config["Analytics:TimeZone"] is { Length: > 0 } z ? z : "Asia/Kolkata";
        _offset = ResolveOffset(_zoneId);
    }

    public static TimeSpan ResolveOffset(string zoneId)
    {
        TimeZoneInfo tz;
        try { tz = TimeZoneInfo.FindSystemTimeZoneById(zoneId); }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        { throw new InvalidOperationException($"Analytics:TimeZone '{zoneId}' is not a known time zone.", ex); }
        if (tz.SupportsDaylightSavingTime && tz.GetAdjustmentRules().Length > 0 && HasOffsetChange(tz))
            throw new InvalidOperationException($"Analytics:TimeZone '{zoneId}' changes its UTC offset during the year; use a fixed-offset zone.");
        return tz.BaseUtcOffset;
    }

    private static bool HasOffsetChange(TimeZoneInfo tz)
    {
        var year = DateTime.UtcNow.Year;
        var first = tz.GetUtcOffset(new DateTime(year, 1, 1, 12, 0, 0, DateTimeKind.Utc));
        for (var m = 2; m <= 12; m++)
            if (tz.GetUtcOffset(new DateTime(year, m, 1, 12, 0, 0, DateTimeKind.Utc)) != first) return true;
        return false;
    }

    private Guid HospitalId => _user.HospitalId ?? throw AppException.Http(403, new { message = "A hospital account is required." });

    private readonly IDoctorAccess _doctors;

    public async Task<AnalyticsOverviewDto> GetOverview(DateOnly from, DateOnly to, CancellationToken ct)
    {
        if (await _doctors.RestrictedDoctorIdAsync() != null)
            throw AppException.Http(403, new { message = "Hospital-wide figures are not available to a doctor account." });
        if (from == default || to == default || from > to || to.DayNumber - from.DayNumber + 1 > MaxDays)
            throw AppException.Http(400, new { message = $"Choose a valid date range of up to {MaxDays} days, with From on or before To." });
        if (_cache == null || _cacheSeconds == 0) return await ComputeOverview(from, to, ct);
        var mask = string.Concat(new[] { Permissions.PatientsRead, Permissions.AppointmentsRead, Permissions.AdmissionsRead, Permissions.BedsRead, Permissions.ReportsCashRead, Permissions.BillingRead }
            .Select(p => _user.Has(p) ? '1' : '0'));
        var key = $"analytics:{HospitalId}:{from:yyyy-MM-dd}:{to:yyyy-MM-dd}:{mask}";
        if (_cache.TryGetValue(key, out var cached) && cached is AnalyticsOverviewDto hit) return hit;
        var flight = InFlight.GetOrAdd(key, _ => new Lazy<Task<AnalyticsOverviewDto>>(() => Task.Run(async () =>
        {
            try
            {
                var fresh = await ComputeOverview(from, to, CancellationToken.None);
                Microsoft.Extensions.Caching.Memory.CacheExtensions.Set(_cache, key, fresh, TimeSpan.FromSeconds(_cacheSeconds));
                return fresh;
            }
            finally { InFlight.TryRemove(key, out var _removed); }
        })));
        try { return await flight.Value.WaitAsync(ct); }
        catch (Exception) when (!ct.IsCancellationRequested) { return await ComputeOverview(from, to, ct); }
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Lazy<Task<AnalyticsOverviewDto>>> InFlight = new();

    private async Task<AnalyticsOverviewDto> ComputeOverview(DateOnly from, DateOnly to, CancellationToken ct)
    {
        var hid = HospitalId;
        var start = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc) - _offset;
        var end = to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc) - _offset;
        var monthly = to.DayNumber - from.DayNumber + 1 > MonthlyAbove;
        var minutes = (int)_offset.TotalMinutes;

        var dto = new AnalyticsOverviewDto
        {
            From = from, To = to, Granularity = monthly ? "month" : "day", TimeZone = _zoneId, GeneratedAtUtc = DateTime.UtcNow,
        };

        var canPatients = _user.Has(Permissions.PatientsRead);
        var canAppts = _user.Has(Permissions.AppointmentsRead);
        var canAdm = _user.Has(Permissions.AdmissionsRead);
        var canBeds = _user.Has(Permissions.BedsRead);
        var canRevenue = _user.Has(Permissions.ReportsCashRead);
        var canBilling = _user.Has(Permissions.BillingRead);

        if (canPatients) dto.Patients = await Patients(hid, from, to, monthly, ct);
        if (canAppts) dto.Appointments = await Appointments(hid, from, to, ct);
        if (canAppts || canAdm) dto.IpOpTrend = await IpOp(hid, from, to, start, end, minutes, monthly, canAppts, canAdm, ct);
        if (canAdm) dto.Admissions = await Admissions(hid, start, end, ct);
        if (canBeds) dto.Beds = await Beds(hid, ct);
        if (canRevenue) dto.Revenue = await Revenue(hid, from, to, start, end, minutes, monthly, ct);
        if (canBilling) dto.Outstanding = await Outstanding(hid, ct);
        return dto;
    }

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

    private static List<TrendPointDto> Fold(IEnumerable<(DateOnly Day, int N)> rows, DateOnly from, DateOnly to, bool monthly)
    {
        var sums = rows.GroupBy(r => Bucket(r.Day, monthly)).ToDictionary(g => g.Key, g => g.Sum(x => x.N));
        return Buckets(from, to, monthly).Select(b => new TrendPointDto { Bucket = b, Value = sums.GetValueOrDefault(b) }).ToList();
    }

    private async Task<PatientAnalyticsDto> Patients(Guid hid, DateOnly from, DateOnly to, bool monthly, CancellationToken ct)
    {
        var q = _db.Patients.AsNoTracking().Where(p => p.HospitalId == hid);
        var total = await q.CountAsync(p => p.IsActive, ct);
        var perDay = await q.Where(p => p.RegisteredDate >= from && p.RegisteredDate <= to)
            .GroupBy(p => p.RegisteredDate).Select(g => new { Day = g.Key, N = g.Count() }).ToListAsync(ct);
        var gender = await q.Where(p => p.IsActive).GroupBy(p => p.Gender).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct);
        return new PatientAnalyticsDto
        {
            TotalActive = total,
            NewInRange = perDay.Sum(x => x.N),
            Registrations = Fold(perDay.Select(x => (x.Day, x.N)), from, to, monthly),
            ByGender = gender.OrderByDescending(x => x.N).Select(x => new CountPointDto { Label = string.IsNullOrWhiteSpace(x.Key) ? "Not recorded" : x.Key, Count = x.N }).ToList(),
        };
    }

    private async Task<AppointmentAnalyticsDto> Appointments(Guid hid, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var q = _db.Appointments.AsNoTracking().Where(a => a.HospitalId == hid && a.AppointmentDate >= from && a.AppointmentDate <= to);
        var byStatus = await q.GroupBy(a => a.Status).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct);
        var bySpec = await q.Join(_db.Doctors.AsNoTracking().Where(d => d.HospitalId == hid), a => a.DoctorId, d => d.Id, (a, d) => d.Specialization)
            .GroupBy(s => s).Select(g => new { g.Key, N = g.Count() }).OrderByDescending(x => x.N).Take(10).ToListAsync(ct);
        var doctors = await q.Join(_db.Doctors.AsNoTracking().Where(d => d.HospitalId == hid), a => a.DoctorId, d => d.Id,
                (a, d) => new { d.Id, a.DoctorName, d.Specialization, a.Status, a.ConsultationFee })
            .GroupBy(x => new { x.Id, x.Specialization })
            .Select(g => new DoctorStatDto
            {
                DoctorId = g.Key.Id, Name = g.Max(x => x.DoctorName), Specialization = g.Key.Specialization, Appointments = g.Count(),
                Completed = g.Count(x => x.Status == "Completed"),
                ConsultationFees = g.Where(x => x.Status == "Completed").Sum(x => (decimal?)x.ConsultationFee) ?? 0m,
            })
            .OrderByDescending(x => x.Appointments).ThenBy(x => x.Name).Take(10).ToListAsync(ct);
        return new AppointmentAnalyticsDto
        {
            Total = byStatus.Sum(x => x.N),
            ByStatus = byStatus.OrderByDescending(x => x.N).Select(x => new CountPointDto { Label = x.Key, Count = x.N }).ToList(),
            BySpecialization = bySpec.Select(x => new CountPointDto { Label = x.Key, Count = x.N }).ToList(),
            TopDoctors = doctors,
        };
    }

    private async Task<List<DualTrendPointDto>> IpOp(Guid hid, DateOnly from, DateOnly to, DateTime start, DateTime end, int minutes, bool monthly, bool canAppts, bool canAdm, CancellationToken ct)
    {
        var op = new List<(DateOnly, int)>();
        var ip = new List<(DateOnly, int)>();
        var dc = new List<(DateOnly, int)>();
        if (canAppts)
        {
            var rows = await _db.Appointments.AsNoTracking()
                .Where(a => a.HospitalId == hid && a.AppointmentDate >= from && a.AppointmentDate <= to && a.Status != "Cancelled" && a.Status != "No Show")
                .GroupBy(a => a.AppointmentDate).Select(g => new { Day = g.Key, N = g.Count() }).ToListAsync(ct);
            op = rows.Select(r => (r.Day, r.N)).ToList();
        }
        if (canAdm)
        {
            var rows = await _db.Admissions.AsNoTracking().Where(a => a.HospitalId == hid && a.AdmissionDate >= start && a.AdmissionDate < end)
                .GroupBy(a => a.AdmissionDate.AddMinutes(minutes).Date).Select(g => new { Day = g.Key, N = g.Count() }).ToListAsync(ct);
            ip = rows.Select(r => (DateOnly.FromDateTime(r.Day), r.N)).ToList();
            var outs = await _db.Admissions.AsNoTracking().Where(a => a.HospitalId == hid && a.DischargeDate != null && a.DischargeDate >= start && a.DischargeDate < end)
                .GroupBy(a => a.DischargeDate!.Value.AddMinutes(minutes).Date).Select(g => new { Day = g.Key, N = g.Count() }).ToListAsync(ct);
            dc = outs.Select(r => (DateOnly.FromDateTime(r.Day), r.N)).ToList();
        }
        var o = Fold(op, from, to, monthly).ToDictionary(p => p.Bucket, p => p.Value);
        var i = Fold(ip, from, to, monthly).ToDictionary(p => p.Bucket, p => p.Value);
        var d = Fold(dc, from, to, monthly).ToDictionary(p => p.Bucket, p => p.Value);
        return o.Keys.Select(b => new DualTrendPointDto { Bucket = b, Outpatient = o[b], Inpatient = i[b], Discharges = d[b] }).ToList();
    }

    private async Task<AdmissionAnalyticsDto> Admissions(Guid hid, DateTime start, DateTime end, CancellationToken ct)
    {
        var q = _db.Admissions.AsNoTracking().Where(a => a.HospitalId == hid);
        var current = await q.CountAsync(a => a.Status == "Admitted", ct);
        var admitted = await q.CountAsync(a => a.AdmissionDate >= start && a.AdmissionDate < end, ct);
        var discharged = q.Where(a => a.Status == "Discharged" && a.DischargeDate != null && a.DischargeDate >= start && a.DischargeDate < end);
        var dischargedCount = await discharged.CountAsync(ct);
        var avgSeconds = dischargedCount == 0 ? (double?)null
            : await discharged.AverageAsync(a => (double?)(a.DischargeDate!.Value - a.AdmissionDate).TotalSeconds, ct);
        return new AdmissionAnalyticsDto
        {
            CurrentlyAdmitted = current, AdmittedInRange = admitted, DischargedInRange = dischargedCount,
            AverageStayDays = avgSeconds.HasValue ? Math.Round((decimal)avgSeconds.Value / 86400m, 1) : null,
        };
    }

    private async Task<BedAnalyticsDto> Beds(Guid hid, CancellationToken ct)
    {
        var q = _db.Beds.AsNoTracking().Where(b => b.HospitalId == hid);
        var byStatus = await q.GroupBy(b => b.Status).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct);
        var byWard = await q.Join(_db.Wards.AsNoTracking().Where(w => w.HospitalId == hid), b => b.WardId, w => w.Id, (b, w) => new { w.Name, b.Status })
            .GroupBy(x => x.Name).Select(g => new WardOccupancyDto { Ward = g.Key, Total = g.Count(), Occupied = g.Count(x => x.Status == "Occupied") })
            .OrderBy(x => x.Ward).ToListAsync(ct);
        var total = byStatus.Sum(x => x.N);
        var occupied = byStatus.Where(x => x.Key == "Occupied").Sum(x => x.N);
        return new BedAnalyticsDto
        {
            Total = total, Occupied = occupied,
            OccupancyPercent = total == 0 ? 0 : Math.Round(occupied * 100m / total, 1),
            ByStatus = byStatus.OrderByDescending(x => x.N).Select(x => new CountPointDto { Label = x.Key, Count = x.N }).ToList(),
            ByWard = byWard,
        };
    }

    private async Task<RevenueAnalyticsDto> Revenue(Guid hid, DateOnly from, DateOnly to, DateTime start, DateTime end, int minutes, bool monthly, CancellationToken ct)
    {
        var op = await _db.OpInvoicePayments.AsNoTracking().Where(p => p.HospitalId == hid && p.PaymentDate >= from && p.PaymentDate <= to)
            .GroupBy(p => new { p.PaymentDate, p.PaymentMode }).Select(g => new { g.Key.PaymentDate, g.Key.PaymentMode, Sum = g.Sum(x => x.Amount) }).ToListAsync(ct);
        var ip = await _db.AdmissionPayments.AsNoTracking().Where(p => p.HospitalId == hid && p.PaymentDate >= start && p.PaymentDate < end)
            .GroupBy(p => new { Day = p.PaymentDate.AddMinutes(minutes).Date, p.PaymentMode }).Select(g => new { g.Key.Day, g.Key.PaymentMode, Sum = g.Sum(x => x.Amount) }).ToListAsync(ct);
        var rx = await _db.PharmacySales.AsNoTracking().Where(s => s.HospitalId == hid && s.SoldAtUtc >= start && s.SoldAtUtc < end && s.Total > 0)
            .GroupBy(s => new { Day = s.SoldAtUtc.AddMinutes(minutes).Date, s.PaymentMode }).Select(g => new { g.Key.Day, g.Key.PaymentMode, Sum = g.Sum(x => x.Total) }).ToListAsync(ct);

        var rows = op.Select(r => (Day: r.PaymentDate, Mode: r.PaymentMode, Src: 0, Amt: r.Sum))
            .Concat(ip.Select(r => (Day: DateOnly.FromDateTime(r.Day), Mode: r.PaymentMode, Src: 1, Amt: r.Sum)))
            .Concat(rx.Select(r => (Day: DateOnly.FromDateTime(r.Day), Mode: r.PaymentMode, Src: 2, Amt: r.Sum))).ToList();

        var trend = rows.GroupBy(r => Bucket(r.Day, monthly)).ToDictionary(g => g.Key, g => g.ToList());
        var points = Buckets(from, to, monthly).Select(b =>
        {
            var l = trend.GetValueOrDefault(b) ?? new();
            return new CollectionPointDto { Bucket = b, OpBilling = l.Where(x => x.Src == 0).Sum(x => x.Amt), IpBilling = l.Where(x => x.Src == 1).Sum(x => x.Amt), Pharmacy = l.Where(x => x.Src == 2).Sum(x => x.Amt) };
        }).ToList();
        return new RevenueAnalyticsDto
        {
            TotalCollected = rows.Sum(r => r.Amt),
            Trend = points,
            BySource = new List<AmountPointDto>
            {
                new() { Label = "OP billing", Amount = rows.Where(r => r.Src == 0).Sum(r => r.Amt) },
                new() { Label = "IP billing", Amount = rows.Where(r => r.Src == 1).Sum(r => r.Amt) },
                new() { Label = "Pharmacy", Amount = rows.Where(r => r.Src == 2).Sum(r => r.Amt) },
            },
            ByPaymentMode = rows.GroupBy(r => string.IsNullOrWhiteSpace(r.Mode) ? "Not recorded" : r.Mode)
                .Select(g => new AmountPointDto { Label = g.Key, Amount = g.Sum(x => x.Amt) }).OrderByDescending(x => x.Amount).ToList(),
        };
    }

    private async Task<OutstandingAnalyticsDto> Outstanding(Guid hid, CancellationToken ct)
    {
        var op = await _db.OpInvoices.AsNoTracking().Where(i => i.HospitalId == hid && i.BalanceDue > 0)
            .GroupBy(i => 1).Select(g => new { Sum = g.Sum(x => x.BalanceDue), N = g.Count() }).FirstOrDefaultAsync(ct);
        var ip = await _db.Admissions.AsNoTracking().Where(a => a.HospitalId == hid && a.Status == "Discharged" && a.BalanceDue > 0)
            .GroupBy(a => 1).Select(g => new { Sum = g.Sum(x => x.BalanceDue), N = g.Count() }).FirstOrDefaultAsync(ct);
        return new OutstandingAnalyticsDto { OpOutstanding = op?.Sum ?? 0, OpInvoicesWithBalance = op?.N ?? 0, IpOutstanding = ip?.Sum ?? 0, IpAdmissionsWithBalance = ip?.N ?? 0 };
    }
}
