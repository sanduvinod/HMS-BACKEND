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

public class LiveAppointmentDto
{
    public Guid Id { get; set; }
    public string Time { get; set; } = string.Empty;
    public string PatientName { get; set; } = string.Empty;
    public string Doctor { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
}

public class LiveAppointmentsDto
{
    public int TodayTotal { get; set; }
    public int Pending { get; set; }
    public List<CountPointDto> TodayByStatus { get; set; } = new();
    public List<LiveAppointmentDto> Today { get; set; } = new();
    public int Overdue { get; set; }
}

public class LiveAdmissionsDto
{
    public int Active { get; set; }
    public int LongStayDays { get; set; }
    public int LongStay { get; set; }
    public List<LongStayDto> LongStayList { get; set; } = new();
}
public class LongStayDto { public Guid AdmissionId { get; set; } public string AdmissionNumber { get; set; } = string.Empty; public int Days { get; set; } }

public class LiveBedsDto
{
    public int Total { get; set; }
    public List<CountPointDto> ByStatus { get; set; } = new();
    public decimal OccupancyPercent { get; set; }
    public LiveBedGroupDto Icu { get; set; } = new();
    public LiveBedGroupDto General { get; set; } = new();
}

public class LiveBedGroupDto
{
    public int Total { get; set; }
    public int Available { get; set; }
    public int Occupied { get; set; }
    public int Other { get; set; }
}

public class LiveBillingDto { public decimal CollectedToday { get; set; } public int Receipts { get; set; } }

public class LivePharmacyDto
{
    public int PendingPrescriptions { get; set; }
    public int LowStock { get; set; }
    public int OutOfStock { get; set; }
    public int ExpiringSoon { get; set; }
    public int ExpiryWindowDays { get; set; }
}

public class LiveNursingDto { public int OpenTasks { get; set; } public int Overdue { get; set; } }

public class LiveFinanceDto
{
    public decimal CollectedToday { get; set; }
    public decimal CollectedMonth { get; set; }
    public decimal Outstanding { get; set; }
    public int PendingInvoices { get; set; }
}

public class LiveAlertDto
{
    public string Severity { get; set; } = "info";
    public string Title { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
    public string Screen { get; set; } = string.Empty;
}

public class LiveActivityDto
{
    public DateTime AtUtc { get; set; }
    public string Kind { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
}

public class LiveDashboardDto
{
    public DateOnly Today { get; set; }
    public string TimeZone { get; set; } = string.Empty;
    public DateTime GeneratedAtUtc { get; set; }
    public int? TotalPatients { get; set; }
    public List<RecentPatientDto>? RecentPatients { get; set; }
    public LiveAppointmentsDto? Appointments { get; set; }
    public LiveAdmissionsDto? Admissions { get; set; }
    public LiveBedsDto? Beds { get; set; }
    public int? DoctorsActive { get; set; }
    public List<string> Departments { get; set; } = new();
    public LivePharmacyDto? Pharmacy { get; set; }
    public LiveNursingDto? Nursing { get; set; }
    public LiveFinanceDto? Finance { get; set; }
    public LiveBillingDto? OpBilling { get; set; }
    public LiveBillingDto? IpBilling { get; set; }
    public List<LiveAlertDto> Alerts { get; set; } = new();
    public List<LiveActivityDto>? Activity { get; set; }
}
public class RecentPatientDto { public Guid Id { get; set; } public string Uhid { get; set; } = string.Empty; public string Name { get; set; } = string.Empty; public DateTime RegisteredAtUtc { get; set; } }

public class DashboardLiveService
{
    private const int LongStayDays = 7, ExpiryDays = 30, BedWarnPercent = 85, ListSize = 8;
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _user;
    private readonly TimeSpan _offset;

    private readonly IDoctorAccess _doctors;

    public DashboardLiveService(IAppDbContext db, ICurrentUserService user, IConfiguration config, IDoctorAccess? doctors = null)
    {
        _doctors = doctors ?? NoDoctorAccess.Instance;
        _db = db;
        _user = user;
        _offset = AnalyticsService.ResolveOffset(config["Analytics:TimeZone"] is { Length: > 0 } z ? z : "Asia/Kolkata");
        _zone = config["Analytics:TimeZone"] is { Length: > 0 } zz ? zz : "Asia/Kolkata";
    }
    private readonly string _zone;

    private Guid HospitalId => _user.HospitalId ?? throw AppException.Http(403, new { message = "A hospital account is required." });

    public async Task<LiveDashboardDto> Get(Guid? doctorId, string? department, CancellationToken ct)
    {
        var hid = HospitalId;
        var nowUtc = DateTime.UtcNow;
        var localNow = nowUtc + _offset;
        var today = DateOnly.FromDateTime(localNow);
        var dayStart = today.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc) - _offset;
        var dayEnd = dayStart.AddDays(1);
        var monthStart = new DateOnly(today.Year, today.Month, 1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc) - _offset;
        var dept = string.IsNullOrWhiteSpace(department) ? null : department.Trim();
        if (doctorId.HasValue && !await _db.Doctors.AsNoTracking().AnyAsync(d => d.Id == doctorId.Value && d.HospitalId == hid, ct))
            throw AppException.Http(404, new { message = "Doctor not found." });

        // A doctor sees their own day only: own appointments, assigned patients and admissions. Hospital-wide money, nursing load and activity are hidden.
        var me = await _doctors.RestrictedDoctorIdAsync();
        var minePatients = me == null ? null : await _doctors.AssignedPatientIdsAsync();
        var mineIp = me == null ? null : await _doctors.AssignedPatientIdsAsync("IP");
        var mineOp = me == null ? null : await _doctors.AssignedPatientIdsAsync("OP");
        if (me != null) doctorId = me;

        var dto = new LiveDashboardDto { Today = today, TimeZone = _zone, GeneratedAtUtc = nowUtc };
        var canPatients = _user.Has(Permissions.PatientsRead);
        var canAppts = _user.Has(Permissions.AppointmentsRead);
        var canAdm = _user.Has(Permissions.AdmissionsRead);
        var canBeds = _user.Has(Permissions.BedsRead);
        var canDoctors = _user.Has(Permissions.DoctorsRead) || canAppts;
        var canMeds = _user.Has(Permissions.MedicinesRead) || _user.Has(Permissions.PharmacyDispense) || _user.Has(Permissions.PrescriptionsRead);
        var canNursing = _user.Has(Permissions.NursingRead);
        var canCash = _user.Has(Permissions.ReportsCashRead);
        var canBilling = _user.Has(Permissions.BillingRead);
        if (me != null) { canCash = false; canBilling = false; canNursing = false; }
        var alerts = dto.Alerts;

        if (canPatients)
        {
            var pts = _db.Patients.AsNoTracking().Where(p => p.HospitalId == hid);
            if (minePatients != null) pts = pts.Where(p => minePatients.Contains(p.Id));
            dto.TotalPatients = await pts.CountAsync(p => p.IsActive, ct);
            dto.RecentPatients = await pts.OrderByDescending(p => p.CreatedAtUtc).Take(5)
                .Select(p => new RecentPatientDto { Id = p.Id, Uhid = p.Uhid, Name = p.FullName, RegisteredAtUtc = p.CreatedAtUtc }).ToListAsync(ct);
        }
        if (canDoctors)
        {
            dto.DoctorsActive = await _db.Doctors.AsNoTracking().CountAsync(d => d.HospitalId == hid && d.IsActive && (dept == null || d.Specialization == dept), ct);
            dto.Departments = await _db.Doctors.AsNoTracking().Where(d => d.HospitalId == hid && d.IsActive).Select(d => d.Specialization).Distinct().OrderBy(s => s).Take(100).ToListAsync(ct);
        }

        if (canAppts)
        {
            var q = _db.Appointments.AsNoTracking().Where(a => a.HospitalId == hid && a.AppointmentDate == today);
            if (doctorId.HasValue) q = q.Where(a => a.DoctorId == doctorId.Value);
            if (mineOp != null) q = q.Where(a => mineOp.Contains(a.PatientId));
            var rows = await (dept == null
                ? q.Select(a => new { a.Id, a.AppointmentTime, a.PatientName, a.DoctorName, Dept = "", a.Status })
                : q.Join(_db.Doctors.AsNoTracking().Where(d => d.HospitalId == hid && d.Specialization == dept), a => a.DoctorId, d => d.Id,
                    (a, d) => new { a.Id, a.AppointmentTime, a.PatientName, a.DoctorName, Dept = d.Specialization, a.Status }))
                .OrderBy(a => a.AppointmentTime).Take(300).ToListAsync(ct);
            var deptByDoctor = dept != null ? null : await _db.Appointments.AsNoTracking().Where(a => a.HospitalId == hid && a.AppointmentDate == today)
                .Join(_db.Doctors.AsNoTracking().Where(d => d.HospitalId == hid), a => a.DoctorId, d => d.Id, (a, d) => new { a.Id, d.Specialization }).Take(300).ToDictionaryAsync(x => x.Id, x => x.Specialization, ct);
            var nowTime = localNow.ToString("HH:mm");
            dto.Appointments = new LiveAppointmentsDto
            {
                TodayTotal = rows.Count,
                Pending = rows.Count(r => r.Status == "Booked" || r.Status == "Scheduled"),
                Overdue = rows.Count(r => (r.Status == "Booked" || r.Status == "Scheduled") && string.CompareOrdinal(r.AppointmentTime, nowTime) < 0),
                TodayByStatus = rows.GroupBy(r => r.Status).OrderByDescending(g => g.Count()).Select(g => new CountPointDto { Label = g.Key, Count = g.Count() }).ToList(),
                Today = rows.Take(40).Select(r => new LiveAppointmentDto
                {
                    Id = r.Id, Time = r.AppointmentTime, PatientName = r.PatientName, Doctor = r.DoctorName, Status = r.Status,
                    Department = dept ?? (deptByDoctor != null && deptByDoctor.TryGetValue(r.Id, out var s) ? s : ""),
                }).ToList(),
            };
            var ov = dto.Appointments.Overdue;
            if (ov > 0) alerts.Add(new LiveAlertDto { Severity = "warning", Title = $"{ov} appointment(s) past their time", Detail = "Still booked, not yet checked in", Screen = "appointments" });
        }

        if (canAdm)
        {
            var adm = _db.Admissions.AsNoTracking().Where(a => a.HospitalId == hid && a.Status == "Admitted");
            if (doctorId.HasValue) adm = adm.Where(a => a.DoctorId == doctorId.Value);
            if (mineIp != null) adm = adm.Where(a => mineIp.Contains(a.PatientId));
            if (dept != null) adm = adm.Join(_db.Doctors.AsNoTracking().Where(d => d.HospitalId == hid && d.Specialization == dept), a => a.DoctorId, d => d.Id, (a, d) => a);
            var cutoff = nowUtc.AddDays(-LongStayDays);
            var longStay = adm.Where(a => a.AdmissionDate <= cutoff);
            dto.Admissions = new LiveAdmissionsDto
            {
                Active = await adm.CountAsync(ct), LongStayDays = LongStayDays, LongStay = await longStay.CountAsync(ct),
                LongStayList = (await longStay.OrderBy(a => a.AdmissionDate).Take(5).Select(a => new { a.Id, a.AdmissionNumber, a.AdmissionDate }).ToListAsync(ct))
                    .Select(a => new LongStayDto { AdmissionId = a.Id, AdmissionNumber = a.AdmissionNumber, Days = (int)(nowUtc - a.AdmissionDate).TotalDays }).ToList(),
            };
        }

        if (canBeds)
        {
            var byStatus = await _db.Beds.AsNoTracking().Where(b => b.HospitalId == hid).GroupBy(b => b.Status).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct);
            var byWardKind = await _db.Beds.AsNoTracking().Where(b => b.HospitalId == hid)
                .GroupBy(b => new { Icu = EF.Functions.ILike(b.Ward.Name, "%icu%") || EF.Functions.ILike(b.Ward.Name, "%intensive%") || EF.Functions.ILike(b.Ward.Name, "%critical care%"), b.Status })
                .Select(g => new { g.Key.Icu, g.Key.Status, N = g.Count() }).ToListAsync(ct);
            LiveBedGroupDto Split(bool icu)
            {
                var r = byWardKind.Where(x => x.Icu == icu).ToList();
                var total = r.Sum(x => x.N);
                var available = r.Where(x => x.Status == "Available").Sum(x => x.N);
                var occupied = r.Where(x => x.Status == "Occupied").Sum(x => x.N);
                return new LiveBedGroupDto { Total = total, Available = available, Occupied = occupied, Other = total - available - occupied };
            }
            var total = byStatus.Sum(x => x.N);
            var occ = byStatus.Where(x => x.Key == "Occupied").Sum(x => x.N);
            dto.Beds = new LiveBedsDto
            {
                Total = total, OccupancyPercent = total == 0 ? 0 : Math.Round(occ * 100m / total, 1),
                ByStatus = byStatus.OrderByDescending(x => x.N).Select(x => new CountPointDto { Label = x.Key, Count = x.N }).ToList(),
                Icu = Split(true), General = Split(false),
            };
            if (total > 0 && dto.Beds.OccupancyPercent >= BedWarnPercent)
                alerts.Add(new LiveAlertDto { Severity = dto.Beds.OccupancyPercent >= 95 ? "critical" : "warning", Title = $"Bed occupancy at {dto.Beds.OccupancyPercent}%", Detail = $"{occ} of {total} beds occupied", Screen = "inpatient" });
        }

        if (canMeds)
        {
            var meds = _db.Medicines.AsNoTracking().Where(m => m.HospitalId == hid && m.IsActive);
            var expiryLimit = DateOnly.FromDateTime(localNow).AddDays(ExpiryDays);
            var low = await meds.CountAsync(m => m.StockQuantity > 0 && m.StockQuantity <= m.ReorderLevel, ct);
            var out0 = await meds.CountAsync(m => m.StockQuantity <= 0, ct);
            var expiring = await _db.MedicineBatches.AsNoTracking().CountAsync(b => b.HospitalId == hid && b.Quantity > 0 && b.ExpiryDate <= expiryLimit && b.ExpiryDate >= today, ct);
            var pending = await _db.Prescriptions.AsNoTracking().CountAsync(p => p.HospitalId == hid && (p.Status == "Prescribed" || p.Status == "Partially Dispensed") && !p.IsExternalPharmacy && (minePatients == null || minePatients.Contains(p.PatientId)), ct);
            dto.Pharmacy = new LivePharmacyDto { PendingPrescriptions = pending, LowStock = low, OutOfStock = out0, ExpiringSoon = expiring, ExpiryWindowDays = ExpiryDays };
            if (out0 > 0) alerts.Add(new LiveAlertDto { Severity = "critical", Title = $"{out0} medicine(s) out of stock", Detail = "Reorder to keep dispensing", Screen = "pharmacy" });
            if (low > 0) alerts.Add(new LiveAlertDto { Severity = "warning", Title = $"{low} medicine(s) at or below reorder level", Detail = "Pharmacy stock", Screen = "pharmacy" });
            if (expiring > 0) alerts.Add(new LiveAlertDto { Severity = "warning", Title = $"{expiring} batch(es) expire within {ExpiryDays} days", Detail = "Pharmacy stock", Screen = "pharmacy" });
        }

        if (canNursing)
        {
            var tasks = _db.CareTasks.AsNoTracking().Where(t => t.HospitalId == hid && !t.Done);
            var open = await tasks.CountAsync(ct);
            var overdue = await tasks.CountAsync(t => t.DueAtUtc != null && t.DueAtUtc < nowUtc, ct);
            dto.Nursing = new LiveNursingDto { OpenTasks = open, Overdue = overdue };
            if (overdue > 0) alerts.Add(new LiveAlertDto { Severity = "warning", Title = $"{overdue} overdue nursing task(s)", Detail = "Care tasks past their due time", Screen = "nursing" });
        }

        if (canBilling)
        {
            var opToday = _db.OpInvoicePayments.AsNoTracking().Where(p => p.HospitalId == hid && p.PaymentDate >= today && p.PaymentDate <= today);
            dto.OpBilling = new LiveBillingDto { CollectedToday = await opToday.SumAsync(p => (decimal?)p.Amount, ct) ?? 0, Receipts = await opToday.CountAsync(ct) };
        }
        if (canAdm)
        {
            var ipToday = _db.AdmissionPayments.AsNoTracking().Where(p => p.HospitalId == hid && p.PaymentDate >= dayStart && p.PaymentDate < dayEnd);
            dto.IpBilling = new LiveBillingDto { CollectedToday = await ipToday.SumAsync(p => (decimal?)p.Amount, ct) ?? 0, Receipts = await ipToday.CountAsync(ct) };
        }

        if (canCash || canBilling)
        {
            var f = new LiveFinanceDto();
            if (canCash)
            {
                f.CollectedToday = await Collected(hid, today, today, dayStart, dayEnd, ct);
                f.CollectedMonth = await Collected(hid, new DateOnly(today.Year, today.Month, 1), today, monthStart, dayEnd, ct);
            }
            if (canBilling)
            {
                var op = await _db.OpInvoices.AsNoTracking().Where(i => i.HospitalId == hid && i.BalanceDue > 0).GroupBy(i => 1).Select(g => new { Sum = g.Sum(x => x.BalanceDue), N = g.Count() }).FirstOrDefaultAsync(ct);
                var ip = await _db.Admissions.AsNoTracking().Where(a => a.HospitalId == hid && a.Status == "Discharged" && a.BalanceDue > 0).GroupBy(a => 1).Select(g => new { Sum = g.Sum(x => x.BalanceDue), N = g.Count() }).FirstOrDefaultAsync(ct);
                f.Outstanding = (op?.Sum ?? 0) + (ip?.Sum ?? 0);
                f.PendingInvoices = (op?.N ?? 0) + (ip?.N ?? 0);
            }
            dto.Finance = f;
        }

        var activity = new List<LiveActivityDto>();
        if (me == null && canPatients)
            activity.AddRange((await _db.Patients.AsNoTracking().Where(p => p.HospitalId == hid).OrderByDescending(p => p.CreatedAtUtc).Take(5).Select(p => new { p.CreatedAtUtc, p.FullName }).ToListAsync(ct))
                .Select(p => new LiveActivityDto { AtUtc = p.CreatedAtUtc, Kind = "patient", Text = $"Patient registered: {p.FullName}" }));
        if (me == null && canAppts)
            activity.AddRange((await _db.Appointments.AsNoTracking().Where(a => a.HospitalId == hid).OrderByDescending(a => a.CreatedAtUtc).Take(5).Select(a => new { a.CreatedAtUtc, a.PatientName, a.DoctorName }).ToListAsync(ct))
                .Select(a => new LiveActivityDto { AtUtc = a.CreatedAtUtc, Kind = "appointment", Text = $"Appointment booked: {a.PatientName} with {a.DoctorName}" }));
        if (me == null && canAdm)
        {
            activity.AddRange((await _db.Admissions.AsNoTracking().Where(a => a.HospitalId == hid).OrderByDescending(a => a.AdmissionDate).Take(4).Select(a => new { a.AdmissionDate, a.AdmissionNumber }).ToListAsync(ct))
                .Select(a => new LiveActivityDto { AtUtc = a.AdmissionDate, Kind = "admission", Text = $"Admission {a.AdmissionNumber}" }));
            activity.AddRange((await _db.Admissions.AsNoTracking().Where(a => a.HospitalId == hid && a.DischargeDate != null).OrderByDescending(a => a.DischargeDate).Take(4).Select(a => new { At = a.DischargeDate!.Value, a.AdmissionNumber }).ToListAsync(ct))
                .Select(a => new LiveActivityDto { AtUtc = a.At, Kind = "discharge", Text = $"Discharge {a.AdmissionNumber}" }));
        }
        if (canBilling)
            activity.AddRange((await _db.OpInvoices.AsNoTracking().Where(i => i.HospitalId == hid).OrderByDescending(i => i.InvoiceDate).Take(4).Select(i => new { i.InvoiceDate, i.InvoiceNumber, i.NetTotal }).ToListAsync(ct))
                .Select(i => new LiveActivityDto { AtUtc = i.InvoiceDate, Kind = "billing", Text = $"OP bill {i.InvoiceNumber}" }));
        if (me == null && canMeds)
            activity.AddRange((await _db.PharmacySales.AsNoTracking().Where(s => s.HospitalId == hid).OrderByDescending(s => s.SoldAtUtc).Take(4).Select(s => new { s.SoldAtUtc, s.SaleNumber }).ToListAsync(ct))
                .Select(s => new LiveActivityDto { AtUtc = s.SoldAtUtc, Kind = "pharmacy", Text = $"Pharmacy sale {s.SaleNumber}" }));
        if (me == null && (canPatients || canAppts || canAdm || canBilling || canMeds)) dto.Activity = activity.OrderByDescending(a => a.AtUtc).Take(12).ToList();

        dto.Alerts = alerts.OrderBy(a => a.Severity == "critical" ? 0 : a.Severity == "warning" ? 1 : 2).ToList();
        return dto;
    }

    private async Task<decimal> Collected(Guid hid, DateOnly fromDay, DateOnly toDay, DateTime start, DateTime end, CancellationToken ct)
    {
        var op = await _db.OpInvoicePayments.AsNoTracking().Where(p => p.HospitalId == hid && p.PaymentDate >= fromDay && p.PaymentDate <= toDay).SumAsync(p => (decimal?)p.Amount, ct) ?? 0;
        var ip = await _db.AdmissionPayments.AsNoTracking().Where(p => p.HospitalId == hid && p.PaymentDate >= start && p.PaymentDate < end).SumAsync(p => (decimal?)p.Amount, ct) ?? 0;
        var rx = await _db.PharmacySales.AsNoTracking().Where(s => s.HospitalId == hid && s.SoldAtUtc >= start && s.SoldAtUtc < end && s.Total > 0).SumAsync(s => (decimal?)s.Total, ct) ?? 0;
        return op + ip + rx;
    }
}
