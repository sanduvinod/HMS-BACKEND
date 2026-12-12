using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HMS.Application.Common;
using HMS.Application.Common.Interfaces;
using HMS.Application.DTOs;
using HMS.Application.Security;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HMS.Application.Services;

public class NursingCareService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _user;
    private readonly IAuditLog _audit;
    private readonly AdmissionsService _admissions;
    private readonly OpBillingService _opBilling;

    private readonly IDoctorAccess _doctors;
    private readonly DoctorAssignmentsService? _doctorAssignments;

    public NursingCareService(IAppDbContext db, ICurrentUserService user, IAuditLog audit, AdmissionsService admissions, OpBillingService opBilling,
        IDoctorAccess? doctors = null, DoctorAssignmentsService? doctorAssignments = null)
    {
        _db = db; _user = user; _audit = audit; _admissions = admissions; _opBilling = opBilling;
        _doctors = doctors ?? NoDoctorAccess.Instance;
        _doctorAssignments = doctorAssignments;
    }

    private Guid HospitalId => _user.HospitalId ?? throw AppException.Http(403, new { message = "A hospital account is required." });
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);
    private static DateTime DayStartUtc => DateTime.Today.ToUniversalTime();
    private static string Name(Employee e) => $"{e.FirstName} {e.LastName}".Trim();
    private static string Key(string type, Guid id) => type + ":" + id;

    public static string GroupOf(string category) =>
        category.Equals("Laboratory", StringComparison.OrdinalIgnoreCase) ? "Laboratory"
        : category.Equals("Radiology", StringComparison.OrdinalIgnoreCase) ? "Radiology"
        : category.Equals("Pharmacy", StringComparison.OrdinalIgnoreCase) ? "Pharmacy" : "General";

    private static bool IsNurse(Employee e) =>
        string.Equals(e.Department, "Nursing", StringComparison.OrdinalIgnoreCase) || (e.Designation ?? "").Contains("nurse", StringComparison.OrdinalIgnoreCase);

    private async Task<Employee?> MyEmployee()
    {
        if (!_user.UserId.HasValue) return null;
        var uid = _user.UserId.Value;
        return await _db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.UserId == uid && e.IsActive);
    }

    private sealed record Scope(bool Restricted, Employee? Me, HashSet<string> Floors);

    private async Task<Scope> ScopeAsync(List<FloorDuty>? openDuties = null)
    {
        var me = await MyEmployee();
        if (_user.Has(Permissions.NursingManage) || me == null) return new Scope(false, me, new());
        openDuties ??= await _db.FloorDuties.AsNoTracking().Where(d => d.EndedAtUtc == null).ToListAsync();
        var floors = openDuties.Where(d => d.NurseEmployeeId == me.Id).Select(d => d.FloorName.Trim().ToLower()).ToHashSet();
        return new Scope(true, me, floors);
    }

    private sealed class Row
    {
        public NursingPatientDto Dto = new();
        public string FloorKey = "";
    }

    public async Task<NursingBoardDto> GetBoard(NursingBoardQuery q)
    {
        var floors = await _db.Floors.AsNoTracking().Where(f => f.IsActive).OrderBy(f => f.SortOrder).ThenBy(f => f.Name).ToListAsync();
        var duties = await _db.FloorDuties.AsNoTracking().Where(d => d.EndedAtUtc == null).ToListAsync();
        var scope = await ScopeAsync(duties);
        var floorByName = floors.GroupBy(f => f.Name.Trim().ToLower()).ToDictionary(g => g.Key, g => g.First());
        var opFloor = floors.FirstOrDefault(f => f.ServesOutpatients);
        FloorDuty? DutyOf(Guid? floorId) => floorId.HasValue ? duties.FirstOrDefault(d => d.FloorId == floorId.Value) : null;

        var today = Today;
        // A doctor sees only their own patients: IP admissions of patients assigned for IP care, and their own OP appointments.
        var doctorId = await _doctors.RestrictedDoctorIdAsync();
        var ipPatients = await _doctors.AssignedPatientIdsAsync(PatientDoctorAssignment.Ip);
        var opPatients = await _doctors.AssignedPatientIdsAsync(PatientDoctorAssignment.Op);
        var ip = await _db.Admissions.AsNoTracking().Where(a => a.Status == "Admitted" && (ipPatients == null || ipPatients.Contains(a.PatientId)))
            .Select(a => new
            {
                a.Id, a.AdmissionNumber, a.PatientId, a.Patient.FullName, a.Patient.Uhid, a.Patient.AgeYears, a.Patient.Gender, Bed = a.Bed.BedNumber,
                Ward = a.Bed.Ward.Name, WardFloor = a.Bed.Ward.Floor, Doctor = a.Doctor.Employee.FirstName + " " + a.Doctor.Employee.LastName,
            }).ToListAsync();
        var op = await _db.Appointments.AsNoTracking().Where(a => a.AppointmentDate == today && a.Status != "Cancelled"
                && (doctorId == null || (a.DoctorId == doctorId && opPatients!.Contains(a.PatientId))))
            .Select(a => new { a.Id, a.TokenNumber, a.PatientId, a.PatientName, a.PatientAge, a.PatientSex, a.DoctorName, a.AppointmentTime, a.Status, a.InvoiceId }).ToListAsync();
        var opPatientIds = op.Select(o => o.PatientId).Distinct().ToList();
        var opInfo = await _db.Patients.AsNoTracking().Where(p => opPatientIds.Contains(p.Id)).Select(p => new { p.Id, p.Uhid, p.AgeYears, p.Gender }).ToListAsync();
        var admissionIds = ip.Select(a => a.Id).ToList();
        var assigned = await _db.NurseAssignments.AsNoTracking().Where(n => admissionIds.Contains(n.AdmissionId)).ToListAsync();

        var rows = new List<Row>();
        foreach (var a in ip)
        {
            var floor = floorByName.GetValueOrDefault((a.WardFloor ?? "").Trim().ToLower());
            var explicitNurse = assigned.FirstOrDefault(n => n.AdmissionId == a.Id);
            var duty = DutyOf(floor?.Id);
            rows.Add(new Row
            {
                FloorKey = (a.WardFloor ?? "").Trim().ToLower(),
                Dto = new NursingPatientDto
                {
                    Key = Key("IP", a.Id), PatientId = a.PatientId, PatientName = a.FullName, Uhid = a.Uhid, Age = a.AgeYears, Gender = a.Gender, Type = "IP",
                    AdmissionId = a.Id, Reference = a.AdmissionNumber, Floor = string.IsNullOrWhiteSpace(a.WardFloor) ? null : a.WardFloor, FloorId = floor?.Id,
                    Location = $"{a.Ward} · Bed {a.Bed}", DoctorName = (a.Doctor ?? "").Trim(), Status = "Admitted",
                    NurseEmployeeId = explicitNurse?.NurseEmployeeId ?? duty?.NurseEmployeeId, NurseName = explicitNurse?.NurseName ?? duty?.NurseName,
                    NurseSource = explicitNurse != null ? "Patient" : duty != null ? "Floor" : "",
                },
            });
        }
        var opDuty = DutyOf(opFloor?.Id);
        foreach (var a in op)
        {
            var info = opInfo.FirstOrDefault(p => p.Id == a.PatientId);
            rows.Add(new Row
            {
                FloorKey = (opFloor?.Name ?? "").Trim().ToLower(),
                Dto = new NursingPatientDto
                {
                    Key = Key("OP", a.Id), PatientId = a.PatientId, PatientName = a.PatientName, Uhid = info?.Uhid, Age = info?.AgeYears ?? a.PatientAge, Gender = info?.Gender ?? a.PatientSex,
                    Type = "OP", AppointmentId = a.Id, InvoiceId = a.InvoiceId, Reference = "Token " + a.TokenNumber, Floor = opFloor?.Name, FloorId = opFloor?.Id,
                    Location = "Outpatient · " + a.AppointmentTime, DoctorName = a.DoctorName, Status = a.Status,
                    NurseEmployeeId = opDuty?.NurseEmployeeId, NurseName = opDuty?.NurseName, NurseSource = opDuty != null ? "Floor" : "",
                },
            });
        }

        var patientIds = rows.Select(r => r.Dto.PatientId).Distinct().ToList();
        var dayStart = DayStartUtc;
        var last = await _db.PatientVitals.AsNoTracking().Where(v => patientIds.Contains(v.PatientId))
            .GroupBy(v => v.PatientId).Select(g => new { PatientId = g.Key, At = g.Max(v => v.RecordedAtUtc) }).ToListAsync();
        var openAssign = await _db.VitalsRequests.AsNoTracking().Where(r => r.Status == "Pending" && patientIds.Contains(r.PatientId)).ToListAsync();
        var since = DateTime.UtcNow.AddDays(-7);
        var reqs = await _db.NursingServiceRequests.AsNoTracking().Where(r => r.CreatedAtUtc >= since && patientIds.Contains(r.PatientId))
            .Select(r => new { r.PatientId, r.DiagnosticOrderIds }).ToListAsync();
        var orderIds = reqs.SelectMany(r => r.DiagnosticOrderIds).Distinct().ToList();
        var openOrders = (await _db.DiagnosticOrders.AsNoTracking().Where(o => orderIds.Contains(o.Id) && o.Status != "Completed" && o.Status != "Cancelled")
            .Select(o => new { o.Id, o.Department }).ToListAsync()).ToDictionary(o => o.Id, o => o.Department);

        var teamRows = await _db.PatientAssignments.AsNoTracking().Where(a => patientIds.Contains(a.PatientId)).ToListAsync();
        foreach (var r in rows)
        {
            var d = r.Dto;
            var team = teamRows.FirstOrDefault(a => d.Type == "IP" ? a.AdmissionId == d.AdmissionId : a.AppointmentId == d.AppointmentId);
            if (team != null)
            {
                d.AssignedDoctorId = team.DoctorId; d.AssignedDoctorName = team.DoctorName;
                if (team.NurseEmployeeId.HasValue) { d.NurseEmployeeId = team.NurseEmployeeId; d.NurseName = team.NurseName; d.NurseSource = "Patient"; }
            }
            var lastAt = last.FirstOrDefault(l => l.PatientId == d.PatientId)?.At;
            d.LastVitalsAtUtc = lastAt;
            d.VitalsStatus = lastAt.HasValue && lastAt.Value >= dayStart ? "Done" : "Pending";
            var req = openAssign.FirstOrDefault(x => x.PatientType == d.Type && (d.Type == "IP" ? x.AdmissionId == d.AdmissionId : x.AppointmentId == d.AppointmentId));
            if (req != null && d.VitalsStatus == "Pending") { d.NurseEmployeeId = req.AssignedNurseEmployeeId; d.NurseName = req.AssignedNurseName; d.NurseSource = "Vitals"; }
            foreach (var x in reqs.Where(x => x.PatientId == d.PatientId))
                foreach (var id in x.DiagnosticOrderIds)
                    if (openOrders.TryGetValue(id, out var dept)) { if (dept == "Radiology") d.OpenRadiology++; else d.OpenLab++; }
        }

        if (scope.Restricted)
            rows = rows.Where(r => scope.Floors.Contains(r.FloorKey) || r.Dto.NurseEmployeeId == scope.Me!.Id).ToList();

        var kpis = new NursingKpiDto
        {
            Assigned = rows.Count, Ip = rows.Count(r => r.Dto.Type == "IP"), Op = rows.Count(r => r.Dto.Type == "OP"),
            PendingVitals = rows.Count(r => r.Dto.VitalsStatus == "Pending"), CompletedVitals = rows.Count(r => r.Dto.VitalsStatus == "Done"),
            LabOpen = rows.Sum(r => r.Dto.OpenLab), RadiologyOpen = rows.Sum(r => r.Dto.OpenRadiology),
        };
        var visible = rows.Select(r => r.Dto.PatientId).ToHashSet();
        kpis.ServicesToday = await _db.NursingServiceRequests.AsNoTracking().CountAsync(r => r.CreatedAtUtc >= dayStart && (!scope.Restricted || visible.Contains(r.PatientId)));

        var overview = floors.Select(f =>
        {
            var duty = DutyOf(f.Id);
            var inFloor = rows.Where(r => r.Dto.FloorId == f.Id).ToList();
            return new NursingFloorOverviewDto
            {
                Id = f.Id, Name = f.Name, ServesOutpatients = f.ServesOutpatients, NurseEmployeeId = duty?.NurseEmployeeId, NurseName = duty?.NurseName,
                IpPatients = inFloor.Count(r => r.Dto.Type == "IP"), OpPatients = inFloor.Count(r => r.Dto.Type == "OP"), PendingVitals = inFloor.Count(r => r.Dto.VitalsStatus == "Pending"),
            };
        }).Where(f => !scope.Restricted || scope.Floors.Contains(f.Name.Trim().ToLower())).ToList();

        IEnumerable<Row> filtered = rows;
        if (q.Type is "OP" or "IP") filtered = filtered.Where(r => r.Dto.Type == q.Type);
        if (q.FloorId.HasValue) filtered = filtered.Where(r => r.Dto.FloorId == q.FloorId);
        if (q.Vitals is "Pending" or "Done") filtered = filtered.Where(r => r.Dto.VitalsStatus == q.Vitals);
        var s = (q.Search ?? "").Trim();
        if (s.Length > 0)
            filtered = filtered.Where(r => r.Dto.PatientName.Contains(s, StringComparison.OrdinalIgnoreCase) || (r.Dto.Uhid ?? "").Contains(s, StringComparison.OrdinalIgnoreCase)
                || r.Dto.Reference.Contains(s, StringComparison.OrdinalIgnoreCase) || (r.Dto.NurseName ?? "").Contains(s, StringComparison.OrdinalIgnoreCase));
        var ordered = filtered.OrderBy(r => r.Dto.VitalsStatus == "Done").ThenBy(r => r.Dto.Type == "OP" ? 0 : 1).ThenBy(r => r.Dto.PatientName).ToList();
        var page = Math.Max(1, q.Page); var size = Math.Clamp(q.PageSize, 1, 100);
        return new NursingBoardDto
        {
            Kpis = kpis, Floors = overview, TotalCount = ordered.Count, Page = page, PageSize = size,
            Items = ordered.Skip((page - 1) * size).Take(size).Select(r => r.Dto).ToList(),
            Scope = new NursingScopeDto
            {
                Restricted = scope.Restricted, EmployeeId = scope.Me?.Id, EmployeeName = scope.Me == null ? null : Name(scope.Me),
                Floors = floors.Where(f => scope.Floors.Contains(f.Name.Trim().ToLower())).Select(f => f.Name).ToList(),
            },
        };
    }

    private sealed class Encounter
    {
        public string Type = ""; public Guid PatientId; public string PatientName = ""; public Guid? AdmissionId; public Guid? AppointmentId; public Guid? InvoiceId;
        public Guid? FloorId; public string? FloorName; public string? DoctorName; public Guid? ExplicitNurseId;
    }

    private async Task<Encounter> ResolveAsync(EncounterRef r)
    {
        if (r.PatientType == "IP")
        {
            if (!r.AdmissionId.HasValue) throw AppException.Invalid("Choose the admission.");
            var a = await _db.Admissions.AsNoTracking().Where(x => x.Id == r.AdmissionId.Value)
                .Select(x => new { x.Id, x.Status, x.PatientId, x.Patient.FullName, WardFloor = x.Bed.Ward.Floor }).FirstOrDefaultAsync()
                ?? throw AppException.NotFound("Admission not found.");
            if (a.Status != "Admitted") throw AppException.Invalid("Nursing care can be recorded only while the patient is admitted.");
            var key = (a.WardFloor ?? "").Trim().ToLower();
            var floor = await _db.Floors.AsNoTracking().FirstOrDefaultAsync(f => f.Name.ToLower() == key);
            var nurse = await _db.NurseAssignments.AsNoTracking().Where(n => n.AdmissionId == a.Id).Select(n => (Guid?)n.NurseEmployeeId).FirstOrDefaultAsync();
            return new Encounter { Type = "IP", PatientId = a.PatientId, PatientName = a.FullName, AdmissionId = a.Id, FloorId = floor?.Id, FloorName = floor?.Name ?? a.WardFloor, ExplicitNurseId = nurse };
        }
        if (r.PatientType == "OP")
        {
            if (!r.AppointmentId.HasValue) throw AppException.Invalid("Choose the appointment.");
            var ap = await _db.Appointments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == r.AppointmentId.Value) ?? throw AppException.NotFound("Appointment not found.");
            if (ap.Status == "Cancelled") throw AppException.Invalid("This appointment was cancelled.");
            if (ap.AppointmentDate != Today) throw AppException.Invalid("Nursing care for outpatients is recorded on the day of the appointment.");
            var floor = await _db.Floors.AsNoTracking().Where(f => f.IsActive && f.ServesOutpatients).OrderBy(f => f.SortOrder).FirstOrDefaultAsync();
            return new Encounter { Type = "OP", PatientId = ap.PatientId, PatientName = ap.PatientName, AppointmentId = ap.Id, InvoiceId = ap.InvoiceId, FloorId = floor?.Id, FloorName = floor?.Name, DoctorName = ap.DoctorName };
        }
        throw AppException.Invalid("Patient type must be OP or IP.");
    }

    private async Task EnsureAccessAsync(Encounter e)
    {
        // Doctor isolation first: a doctor works only on their own patients, in the matching care type.
        await _doctors.EnsurePatientAsync(e.PatientId, e.Type == "IP" ? PatientDoctorAssignment.Ip : PatientDoctorAssignment.Op);
        var scope = await ScopeAsync();
        if (!scope.Restricted) return;
        if (e.FloorName != null && scope.Floors.Contains(e.FloorName.Trim().ToLower())) return;
        if (e.ExplicitNurseId == scope.Me!.Id) return;
        throw AppException.Forbidden("This patient is not on a floor you are assigned to.");
    }

    private async Task<Employee> ResolveNurseAsync(Guid? requested)
    {
        var scope = await ScopeAsync();
        var id = scope.Restricted ? scope.Me!.Id : (requested ?? scope.Me?.Id);
        if (!id.HasValue) throw AppException.Invalid("Choose the nurse.");
        var hid = HospitalId;
        var nurse = await _db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id.Value && e.HospitalId == hid && e.IsActive)
            ?? throw AppException.Invalid("Select an active nurse from Employees.");
        if (!IsNurse(nurse)) throw AppException.Invalid("Only nursing staff can be selected.");
        return nurse;
    }

    private static VitalDto ToDto(PatientVital v) => new()
    {
        Id = v.Id, PatientId = v.PatientId, PatientName = v.PatientName, PatientType = v.PatientType, AdmissionId = v.AdmissionId, AppointmentId = v.AppointmentId,
        FloorName = v.FloorName, NurseEmployeeId = v.NurseEmployeeId, NurseName = v.NurseName, RecordedAtUtc = v.RecordedAtUtc, TemperatureC = v.TemperatureC,
        PulseRate = v.PulseRate, RespiratoryRate = v.RespiratoryRate, SystolicBp = v.SystolicBp, DiastolicBp = v.DiastolicBp, Spo2 = v.Spo2, WeightKg = v.WeightKg,
        HeightCm = v.HeightCm, BloodSugar = v.BloodSugar, Notes = v.Notes,
    };

    private static void Range(decimal? v, decimal lo, decimal hi, string what)
    {
        if (v.HasValue && (v < lo || v > hi)) throw AppException.Invalid($"{what} must be between {lo:0.#} and {hi:0.#}.");
    }

    public async Task<VitalDto> RecordVitals(RecordVitalsRequest r)
    {
        var e = await ResolveAsync(r);
        await EnsureAccessAsync(e);
        var nurse = await ResolveNurseAsync(r.NurseEmployeeId);
        if (!(r.TemperatureC.HasValue || r.PulseRate.HasValue || r.RespiratoryRate.HasValue || r.SystolicBp.HasValue || r.DiastolicBp.HasValue || r.Spo2.HasValue
              || r.WeightKg.HasValue || r.HeightCm.HasValue || r.BloodSugar.HasValue))
            throw AppException.Invalid("Enter at least one reading.");
        if (r.SystolicBp.HasValue != r.DiastolicBp.HasValue) throw AppException.Invalid("Enter both systolic and diastolic blood pressure.");
        Range(r.TemperatureC, 30, 45, "Temperature (°C)"); Range(r.PulseRate, 20, 250, "Pulse"); Range(r.RespiratoryRate, 4, 80, "Respiration");
        Range(r.SystolicBp, 40, 300, "Systolic BP"); Range(r.DiastolicBp, 20, 200, "Diastolic BP"); Range(r.Spo2, 30, 100, "SpO₂");
        Range(r.WeightKg, 0.3m, 500, "Weight"); Range(r.HeightCm, 20, 260, "Height"); Range(r.BloodSugar, 10, 1500, "Blood sugar");
        if (r.SystolicBp.HasValue && r.SystolicBp <= r.DiastolicBp) throw AppException.Invalid("Systolic pressure must be higher than diastolic.");
        var notes = string.IsNullOrWhiteSpace(r.Notes) ? null : r.Notes.Trim();
        if (notes != null && notes.Length > 1000) throw AppException.Invalid("Notes can be up to 1000 characters.");

        var v = new PatientVital
        {
            HospitalId = HospitalId, PatientId = e.PatientId, PatientName = e.PatientName, PatientType = e.Type, AdmissionId = e.AdmissionId, AppointmentId = e.AppointmentId,
            FloorId = e.FloorId, FloorName = e.FloorName, NurseEmployeeId = nurse.Id, NurseName = Name(nurse), RecordedByUserId = _user.UserId, RecordedAtUtc = DateTime.UtcNow,
            TemperatureC = r.TemperatureC, PulseRate = r.PulseRate, RespiratoryRate = r.RespiratoryRate, SystolicBp = r.SystolicBp, DiastolicBp = r.DiastolicBp, Spo2 = r.Spo2,
            WeightKg = r.WeightKg, HeightCm = r.HeightCm, BloodSugar = r.BloodSugar, Notes = notes,
        };
        _db.PatientVitals.Add(v);
        var open = await _db.VitalsRequests.Where(x => x.Status == "Pending" && x.PatientId == e.PatientId && x.PatientType == e.Type
            && (e.Type == "IP" ? x.AdmissionId == e.AdmissionId : x.AppointmentId == e.AppointmentId)).ToListAsync();
        foreach (var x in open) { x.Status = "Done"; x.CompletedAtUtc = v.RecordedAtUtc; x.VitalId = v.Id; }
        _audit.Record("nursing.vitals_recorded", nameof(PatientVital), v.Id.ToString(), new { v.PatientName, v.PatientType, Nurse = v.NurseName });
        await _db.SaveChangesAsync();
        return ToDto(v);
    }

    public async Task<VitalPageDto> GetVitals(VitalQuery q)
    {
        var scope = await ScopeAsync();
        var page = Math.Max(1, q.Page); var size = Math.Clamp(q.PageSize, 1, 100);
        var query = _db.PatientVitals.AsNoTracking().AsQueryable();
        var mine = await _doctors.AssignedPatientIdsAsync();
        if (mine != null) query = query.Where(v => mine.Contains(v.PatientId));
        if (q.PatientId.HasValue) query = query.Where(v => v.PatientId == q.PatientId);
        if (q.NurseEmployeeId.HasValue) query = query.Where(v => v.NurseEmployeeId == q.NurseEmployeeId);
        if (q.From.HasValue) { var f = DateTime.SpecifyKind(q.From.Value.ToDateTime(TimeOnly.MinValue), DateTimeKind.Local).ToUniversalTime(); query = query.Where(v => v.RecordedAtUtc >= f); }
        if (q.To.HasValue) { var t = DateTime.SpecifyKind(q.To.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Local).ToUniversalTime(); query = query.Where(v => v.RecordedAtUtc < t); }
        if (scope.Restricted && !q.PatientId.HasValue)
        {
            var names = scope.Floors.ToList(); var me = scope.Me!.Id;
            query = query.Where(v => (v.FloorName != null && names.Contains(v.FloorName.ToLower())) || v.NurseEmployeeId == me);
        }
        var total = await query.CountAsync();
        var items = await query.OrderByDescending(v => v.RecordedAtUtc).ThenBy(v => v.Id).Skip((page - 1) * size).Take(size).ToListAsync();
        return new VitalPageDto { Items = items.Select(ToDto).ToList(), TotalCount = total, Page = page, PageSize = size };
    }

    public async Task<VitalsRequestDto> AssignVitals(AssignVitalsRequest r)
    {
        var e = await ResolveAsync(r);
        await EnsureAccessAsync(e);
        var hid = HospitalId;
        var nurse = await _db.Employees.AsNoTracking().FirstOrDefaultAsync(x => x.Id == r.NurseEmployeeId && x.HospitalId == hid && x.IsActive)
            ?? throw AppException.Invalid("Select an active nurse from Employees.");
        if (!IsNurse(nurse)) throw AppException.Invalid("Only nursing staff can be selected.");
        var note = string.IsNullOrWhiteSpace(r.Note) ? null : r.Note.Trim();
        if (note != null && note.Length > 500) throw AppException.Invalid("Note can be up to 500 characters.");
        var open = await _db.VitalsRequests.FirstOrDefaultAsync(x => x.Status == "Pending" && x.PatientId == e.PatientId && x.PatientType == e.Type
            && (e.Type == "IP" ? x.AdmissionId == e.AdmissionId : x.AppointmentId == e.AppointmentId));
        if (open == null)
        {
            open = new VitalsRequest { HospitalId = hid, PatientId = e.PatientId, PatientName = e.PatientName, PatientType = e.Type, AdmissionId = e.AdmissionId, AppointmentId = e.AppointmentId };
            _db.VitalsRequests.Add(open);
        }
        open.AssignedNurseEmployeeId = nurse.Id; open.AssignedNurseName = Name(nurse); open.Note = note; open.RequestedByUserId = _user.UserId;
        _audit.Record("nursing.vitals_assigned", nameof(VitalsRequest), open.Id.ToString(), new { open.PatientName, Nurse = open.AssignedNurseName });
        await _db.SaveChangesAsync();
        return new VitalsRequestDto
        {
            Id = open.Id, PatientId = open.PatientId, PatientName = open.PatientName, PatientType = open.PatientType, AssignedNurseEmployeeId = open.AssignedNurseEmployeeId,
            AssignedNurseName = open.AssignedNurseName, Status = open.Status, Note = open.Note, CreatedAtUtc = open.CreatedAtUtc,
        };
    }

    public async Task<CurrentVitalsDto> GetCurrentVitals(Guid patientId)
    {
        var two = await _db.PatientVitals.AsNoTracking().Where(v => v.PatientId == patientId)
            .OrderByDescending(v => v.RecordedAtUtc).ThenBy(v => v.Id).Take(2).ToListAsync();
        return new CurrentVitalsDto
        {
            Latest = two.Count > 0 ? ToDto(two[0]) : null,
            Previous = two.Count > 1 ? ToDto(two[1]) : null,
            RecordedToday = two.Count > 0 && two[0].RecordedAtUtc >= DayStartUtc,
        };
    }

    private static PatientAssignmentDto ToDto(PatientAssignment a) => new()
    {
        Id = a.Id, PatientId = a.PatientId, PatientName = a.PatientName, PatientType = a.PatientType, AdmissionId = a.AdmissionId, AppointmentId = a.AppointmentId,
        DoctorId = a.DoctorId, DoctorName = a.DoctorName, NurseEmployeeId = a.NurseEmployeeId, NurseName = a.NurseName, AssignedAtUtc = a.AssignedAtUtc,
        ReassignCount = a.ReassignCount, Note = a.Note,
    };

    public async Task<PatientAssignmentPageDto> GetAssignmentPage(PatientAssignmentQuery q)
    {
        var page = Math.Max(1, q.Page); var size = Math.Clamp(q.PageSize, 1, 100);
        var query = _db.PatientAssignments.AsNoTracking().AsQueryable();
        if (q.PatientId.HasValue) query = query.Where(a => a.PatientId == q.PatientId);
        if (q.DoctorId.HasValue) query = query.Where(a => a.DoctorId == q.DoctorId);
        if (q.NurseEmployeeId.HasValue) query = query.Where(a => a.NurseEmployeeId == q.NurseEmployeeId);
        if (q.AppointmentId.HasValue) query = query.Where(a => a.AppointmentId == q.AppointmentId);
        if (q.AdmissionId.HasValue) query = query.Where(a => a.AdmissionId == q.AdmissionId);
        if (q.Type is "OP" or "IP") query = query.Where(a => a.PatientType == q.Type);
        var total = await query.CountAsync();
        var rows = await query.OrderByDescending(a => a.AssignedAtUtc).ThenBy(a => a.Id).Skip((page - 1) * size).Take(size).ToListAsync();
        return new PatientAssignmentPageDto { Items = rows.Select(ToDto).ToList(), TotalCount = total, Page = page, PageSize = size };
    }

    /// <summary>Sends the patient to a doctor and/or hands them to a nurse. Fields left out keep their current value; sending a different doctor or nurse reassigns.</summary>
    public async Task<PatientAssignmentDto> AssignPatient(AssignPatientRequest r)
    {
        if (!r.DoctorId.HasValue && !r.NurseEmployeeId.HasValue) throw AppException.Invalid("Choose a doctor, a nurse, or both.");
        var e = await ResolveAsync(r);
        await EnsureAccessAsync(e);
        var hid = HospitalId;
        var note = string.IsNullOrWhiteSpace(r.Note) ? null : r.Note.Trim();
        if (note != null && note.Length > 500) throw AppException.Invalid("Note can be up to 500 characters.");

        string? doctorName = null;
        if (r.DoctorId.HasValue)
        {
            var d = await _db.Doctors.AsNoTracking().Where(x => x.Id == r.DoctorId.Value && x.HospitalId == hid && x.IsActive)
                .Select(x => new { x.Employee.FirstName, x.Employee.LastName }).FirstOrDefaultAsync()
                ?? throw AppException.Invalid("Select an active doctor.");
            doctorName = ("Dr. " + $"{d.FirstName} {d.LastName}").Trim();
        }
        Employee? nurse = null;
        if (r.NurseEmployeeId.HasValue)
        {
            nurse = await _db.Employees.AsNoTracking().FirstOrDefaultAsync(x => x.Id == r.NurseEmployeeId.Value && x.HospitalId == hid && x.IsActive)
                ?? throw AppException.Invalid("Select an active nurse from Employees.");
            if (!IsNurse(nurse)) throw AppException.Invalid("Only nursing staff can be selected.");
        }

        var row = await _db.PatientAssignments.FirstOrDefaultAsync(x => e.Type == "IP" ? x.AdmissionId == e.AdmissionId : x.AppointmentId == e.AppointmentId);
        var isNew = row == null;
        if (row == null)
        {
            row = new PatientAssignment { HospitalId = hid, PatientId = e.PatientId, PatientName = e.PatientName, PatientType = e.Type, AdmissionId = e.AdmissionId, AppointmentId = e.AppointmentId };
            _db.PatientAssignments.Add(row);
        }
        var previous = new { Doctor = row.DoctorName, Nurse = row.NurseName };
        var changed = false;
        if (r.DoctorId.HasValue && row.DoctorId != r.DoctorId)
        {
            // The hand-off decides who may open the patient in the doctor workspace: the new doctor gets access, the previous one loses it.
            if (_doctorAssignments != null)
                await _doctorAssignments.MoveAsync(e.PatientId, e.Type == "IP" ? PatientDoctorAssignment.Ip : PatientDoctorAssignment.Op,
                    row.DoctorId, r.DoctorId.Value, note ?? "Nursing hand-off", PatientDoctorAssignment.SourceHandOff);
            changed |= row.DoctorId.HasValue; row.DoctorId = r.DoctorId; row.DoctorName = doctorName;
        }
        if (nurse != null && row.NurseEmployeeId != nurse.Id) { changed |= row.NurseEmployeeId.HasValue; row.NurseEmployeeId = nurse.Id; row.NurseName = Name(nurse); }
        if (changed) row.ReassignCount++;
        if (isNew || changed || r.DoctorId.HasValue || nurse != null) { row.AssignedAtUtc = DateTime.UtcNow; row.AssignedByUserId = _user.UserId; }
        if (note != null) row.Note = note;

        if (e.Type == "IP" && nurse != null)
        {
            var na = await _db.NurseAssignments.FirstOrDefaultAsync(x => x.AdmissionId == e.AdmissionId);
            if (na == null) { na = new NurseAssignment { Id = Guid.NewGuid(), HospitalId = hid, AdmissionId = e.AdmissionId!.Value }; _db.NurseAssignments.Add(na); }
            na.NurseEmployeeId = nurse.Id; na.NurseName = Name(nurse);
        }

        _audit.Record(isNew ? "nursing.patient_assigned" : "nursing.patient_reassigned", nameof(PatientAssignment), row.Id.ToString(),
            new { row.PatientName, row.PatientType, Previous = previous, Doctor = row.DoctorName, Nurse = row.NurseName });
        try { await _db.SaveChangesAsync(); }
        catch (DbUpdateException) { throw AppException.Conflict("ASSIGNMENT_CONFLICT", "This patient was just assigned by someone else. Reload and try again."); }
        return ToDto(row);
    }

    public async Task<List<NursingServiceOptionDto>> GetServiceCatalog() =>
        (await _db.BillableServices.AsNoTracking().Where(s => s.IsActive && !s.IsRegistrationFee).OrderBy(s => s.Category).ThenBy(s => s.Name)
            .Select(s => new { s.Id, s.Name, s.Category, s.Price }).ToListAsync())
        .Select(s => new NursingServiceOptionDto { Id = s.Id, Name = s.Name, Category = s.Category, Group = GroupOf(s.Category), Price = s.Price }).ToList();

    private async Task<List<NursingServiceRequestDto>> Describe(List<NursingServiceRequest> rows)
    {
        var ids = rows.SelectMany(r => r.DiagnosticOrderIds).Distinct().ToList();
        var orders = ids.Count == 0 ? new() : await _db.DiagnosticOrders.AsNoTracking().Where(o => ids.Contains(o.Id)).Select(o => new { o.Id, o.OrderNumber, o.Department, o.Status }).ToListAsync();
        return rows.Select(r => new NursingServiceRequestDto
        {
            Id = r.Id, PatientId = r.PatientId, PatientName = r.PatientName, PatientType = r.PatientType, InvoiceId = r.InvoiceId, AdmissionId = r.AdmissionId,
            Category = r.Category, Group = GroupOf(r.Category), ServiceName = r.ServiceName, Quantity = r.Quantity, UnitPrice = r.UnitPrice, Total = r.Total,
            NurseName = r.NurseName, Note = r.Note, CreatedAtUtc = r.CreatedAtUtc,
            Orders = orders.Where(o => r.DiagnosticOrderIds.Contains(o.Id)).Select(o => new OrderStateDto { OrderNumber = o.OrderNumber, Department = o.Department, Status = o.Status }).ToList(),
        }).ToList();
    }

    public async Task<NursingServiceRequestPageDto> GetServiceRequests(NursingServiceRequestQuery q)
    {
        var scope = await ScopeAsync();
        var page = Math.Max(1, q.Page); var size = Math.Clamp(q.PageSize, 1, 100);
        var query = _db.NursingServiceRequests.AsNoTracking().AsQueryable();
        var mine = await _doctors.AssignedPatientIdsAsync();
        if (mine != null) query = query.Where(r => mine.Contains(r.PatientId));
        if (q.PatientId.HasValue) query = query.Where(r => r.PatientId == q.PatientId);
        else if (scope.Restricted)
        {
            var me = scope.Me!.Id; var names = scope.Floors.ToList();
            query = query.Where(r => r.NurseEmployeeId == me || (r.FloorName != null && names.Contains(r.FloorName.ToLower())));
        }
        if (!string.IsNullOrWhiteSpace(q.Group))
        {
            var g = q.Group.ToLower();
            query = g == "general"
                ? query.Where(r => r.Category.ToLower() != "laboratory" && r.Category.ToLower() != "radiology" && r.Category.ToLower() != "pharmacy")
                : query.Where(r => r.Category.ToLower() == g);
        }
        var total = await query.CountAsync();
        var rows = await query.OrderByDescending(r => r.CreatedAtUtc).ThenBy(r => r.Id).Skip((page - 1) * size).Take(size).ToListAsync();
        return new NursingServiceRequestPageDto { Items = await Describe(rows), TotalCount = total, Page = page, PageSize = size };
    }

    public async Task<List<NursingServiceRequestDto>> AddServices(AddNursingServicesRequest r)
    {
        var hid = HospitalId;
        if (r.RequestKey == Guid.Empty) throw AppException.Invalid("The request key is missing. Reload and try again.");
        var same = await _db.NursingServiceRequests.Where(x => x.RequestKey == r.RequestKey).ToListAsync();
        if (same.Count > 0) return await Describe(same);
        if (r.Items == null || r.Items.Count == 0) throw AppException.Invalid("Choose at least one service.");
        if (r.Items.Any(i => i.Quantity < 1 || i.Quantity > 99)) throw AppException.Invalid("Quantity must be 1 to 99.");
        var items = r.Items.GroupBy(i => i.ServiceId).Select(g => new NursingServiceItem { ServiceId = g.Key, Quantity = Math.Min(99, g.Sum(x => x.Quantity)) }).ToList();

        var e = await ResolveAsync(r);
        await EnsureAccessAsync(e);
        var nurse = await ResolveNurseAsync(r.NurseEmployeeId);
        var ids = items.Select(i => i.ServiceId).ToList();
        var services = await _db.BillableServices.AsNoTracking().Where(s => ids.Contains(s.Id) && s.IsActive && !s.IsRegistrationFee).ToListAsync();
        if (services.Count != ids.Count) throw AppException.Invalid("A selected service is not in the hospital's active service list.");

        if (!r.AllowRepeat)
        {
            var prior = await _db.NursingServiceRequests.AsNoTracking().Where(x => x.PatientId == e.PatientId && x.ServiceId != null && ids.Contains(x.ServiceId.Value)
                && (e.Type == "IP" ? x.AdmissionId == e.AdmissionId : x.AppointmentId == e.AppointmentId)).Select(x => x.ServiceName).Distinct().ToListAsync();
            if (prior.Count > 0)
                throw AppException.Conflict("DUPLICATE_SERVICE", $"Already requested for this patient: {string.Join(", ", prior)}. Confirm to add again.");
        }
        var note = string.IsNullOrWhiteSpace(r.Note) ? null : r.Note.Trim();
        if (note != null && note.Length > 500) throw AppException.Invalid("Note can be up to 500 characters.");

        var started = DateTime.UtcNow.AddSeconds(-1);
        var rows = items.Select(i =>
        {
            var s = services.First(x => x.Id == i.ServiceId);
            return new NursingServiceRequest
            {
                HospitalId = hid, RequestKey = r.RequestKey, PatientId = e.PatientId, PatientName = e.PatientName, PatientType = e.Type, AdmissionId = e.AdmissionId,
                AppointmentId = e.AppointmentId, ServiceId = s.Id, Category = s.Category, ServiceName = s.Name, Quantity = i.Quantity, UnitPrice = s.Price,
                Total = s.Price * i.Quantity, NurseEmployeeId = nurse.Id, NurseName = Name(nurse), RequestedByUserId = _user.UserId, FloorName = e.FloorName, Note = note,
            };
        }).ToList();
        _db.NursingServiceRequests.AddRange(rows);

        Guid? invoiceId = null;
        if (e.Type == "IP")
        {
            foreach (var row in rows)
                await _admissions.AddCharge(e.AdmissionId!.Value, new AddAdmissionChargeRequest { Category = row.Category, Description = row.ServiceName, UnitPrice = row.UnitPrice, Quantity = row.Quantity });
        }
        else
        {
            var lines = rows.Select(x => new OpInvoiceLineDto { ServiceId = x.ServiceId, Quantity = x.Quantity }).ToList();
            var invoice = await FindOpInvoiceAsync(e);
            if (invoice == null)
            {
                var created = await _opBilling.CreateInvoice(new CreateOpInvoiceRequest { PatientId = e.PatientId, PatientName = e.PatientName, DoctorName = e.DoctorName, AppointmentId = e.AppointmentId, Lines = lines });
                invoiceId = created.Id;
            }
            else
            {
                await _opBilling.AddLines(invoice.Value, new AddOpInvoiceLinesRequest { Lines = lines });
                invoiceId = invoice;
            }
            foreach (var row in rows) row.InvoiceId = invoiceId;
        }

        var names = rows.Select(x => x.ServiceName).ToList();
        var orders = await _db.DiagnosticOrders.AsNoTracking().Where(o => o.PatientId == e.PatientId && o.CreatedAtUtc >= started && names.Contains(o.TestName)
            && (e.Type == "IP" ? o.AdmissionId == e.AdmissionId : o.InvoiceId == invoiceId)).Select(o => new { o.Id, o.TestName }).ToListAsync();
        foreach (var row in rows) row.DiagnosticOrderIds = orders.Where(o => o.TestName == row.ServiceName).Select(o => o.Id).ToArray();
        _audit.Record("nursing.services_added", nameof(NursingServiceRequest), r.RequestKey.ToString(),
            new { e.PatientName, e.Type, Services = rows.Select(x => $"{x.ServiceName} × {x.Quantity}").ToList(), Nurse = Name(nurse), Total = rows.Sum(x => x.Total) });
        await _db.SaveChangesAsync();
        return await Describe(rows);
    }

    private async Task<Guid?> FindOpInvoiceAsync(Encounter e)
    {
        if (e.InvoiceId.HasValue && await _db.OpInvoices.AnyAsync(i => i.Id == e.InvoiceId.Value)) return e.InvoiceId;
        var start = DayStartUtc;
        return await _db.OpInvoices.AsNoTracking().Where(i => i.PatientId == e.PatientId && i.InvoiceDate >= start).OrderByDescending(i => i.InvoiceDate).Select(i => (Guid?)i.Id).FirstOrDefaultAsync();
    }
}
