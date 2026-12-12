using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HMS.Application.Common;
using HMS.Application.Common.Interfaces;
using HMS.Application.DTOs;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HMS.Application.Services;

/// <summary>
/// Doctor-to-patient assignments. Assignments are never rewritten: reassigning or ending one stamps the old row and
/// (for a reassignment) adds a new one, so the table is the full audit history. Consultations and other clinical
/// records keep the doctor they were written under; only who can reach the patient's workspace changes.
/// </summary>
public class DoctorAssignmentsService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _user;
    private readonly IDoctorAccess _access;
    private readonly IAuditLog _audit;

    public DoctorAssignmentsService(IAppDbContext db, ICurrentUserService user, IDoctorAccess access, IAuditLog audit)
    {
        _db = db;
        _user = user;
        _access = access;
        _audit = audit;
    }

    private Guid HospitalId => _user.HospitalId ?? throw AppException.Forbidden("A hospital account is required.");

    private static string CareTypeOf(string? value)
    {
        var v = (value ?? "").Trim().ToUpperInvariant();
        return v is PatientDoctorAssignment.Op or PatientDoctorAssignment.Ip ? v : throw AppException.Invalid("Care type must be OP or IP.");
    }

    public async Task<DoctorAssignmentPageDto> GetPage(DoctorAssignmentQuery q)
    {
        var hospitalId = HospitalId;
        var page = Math.Max(q.Page, 1);
        var pageSize = Math.Clamp(q.PageSize, 1, 100);
        var query = _db.PatientDoctorAssignments.AsNoTracking().Where(a => a.HospitalId == hospitalId);

        // A doctor sees only their own assignments, whatever doctor id the request names.
        var me = await _access.RestrictedDoctorIdAsync();
        if (me != null) query = query.Where(a => a.DoctorId == me.Value);
        else if (q.DoctorId.HasValue) query = query.Where(a => a.DoctorId == q.DoctorId.Value);
        if (q.PatientId.HasValue) query = query.Where(a => a.PatientId == q.PatientId.Value);
        if (!string.IsNullOrWhiteSpace(q.CareType)) { var ct = CareTypeOf(q.CareType); query = query.Where(a => a.CareType == ct); }
        if (q.ActiveOnly) query = query.Where(a => a.EndedAtUtc == null);

        var total = await query.CountAsync();
        var rows = await query.OrderByDescending(a => a.AssignedAtUtc).ThenBy(a => a.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new DoctorAssignmentPageDto { Items = await Map(rows), TotalCount = total, Page = page, PageSize = pageSize };
    }

    /// <summary>Full history of one patient (a doctor needs a current assignment to the patient to read it).</summary>
    public async Task<List<DoctorAssignmentDto>> GetHistory(Guid patientId)
    {
        await _access.EnsurePatientAsync(patientId);
        var hospitalId = HospitalId;
        var rows = await _db.PatientDoctorAssignments.AsNoTracking()
            .Where(a => a.HospitalId == hospitalId && a.PatientId == patientId)
            .OrderByDescending(a => a.AssignedAtUtc).ThenBy(a => a.Id).ToListAsync();
        return await Map(rows);
    }

    public async Task<DoctorAssignmentDto> Assign(AssignDoctorRequest r)
    {
        await RejectRestrictedDoctor();
        var careType = CareTypeOf(r.CareType);
        await RequirePatientAndDoctor(r.PatientId, r.DoctorId);
        var row = await AddIfMissing(r.PatientId, r.DoctorId, careType, PatientDoctorAssignment.SourceManual, r.Reason);
        await _db.SaveChangesAsync(); // the sync below reads the saved assignments
        await SyncEncounterDoctorAsync(r.PatientId, careType);
        await _db.SaveChangesAsync();
        return (await Map(new List<PatientDoctorAssignment> { row })).Single();
    }

    public async Task<DoctorAssignmentDto> Reassign(ReassignDoctorRequest r)
    {
        await RejectRestrictedDoctor();
        var careType = CareTypeOf(r.CareType);
        await RequirePatientAndDoctor(r.PatientId, r.ToDoctorId);
        var target = await MoveAsync(r.PatientId, careType, r.FromDoctorId, r.ToDoctorId, r.Reason, PatientDoctorAssignment.SourceManual);
        await _db.SaveChangesAsync(); // the sync below reads the saved assignments
        await SyncEncounterDoctorAsync(r.PatientId, careType);
        await _db.SaveChangesAsync();
        return (await Map(new List<PatientDoctorAssignment> { target })).Single();
    }

    /// <summary>
    /// Gives the patient to <paramref name="toDoctorId"/> and ends the previous doctor's assignment (the named one, or every
    /// current doctor for that care type when none is named). Adds changes to the current unit of work; the caller saves.
    /// </summary>
    public async Task<PatientDoctorAssignment> MoveAsync(Guid patientId, string careType, Guid? fromDoctorId, Guid toDoctorId, string? reason, string source)
    {
        var hospitalId = HospitalId;
        var current = await _db.PatientDoctorAssignments.Where(a => a.HospitalId == hospitalId && a.PatientId == patientId
            && a.CareType == careType && a.EndedAtUtc == null).ToListAsync();
        if (fromDoctorId.HasValue) current = current.Where(a => a.DoctorId == fromDoctorId.Value).ToList();
        if (fromDoctorId.HasValue && current.Count == 0 && source == PatientDoctorAssignment.SourceManual)
            throw AppException.Invalid("That doctor does not currently have this patient.");

        var target = await AddIfMissing(patientId, toDoctorId, careType, source, reason);
        var now = DateTime.UtcNow;
        foreach (var old in current.Where(a => a.DoctorId != toDoctorId))
            End(old, reason ?? "Reassigned", now, target.Id);
        return target;
    }

    /// <summary>
    /// Keeps the nursing hand-off rows (PatientAssignment) in step when a doctor is assigned, reassigned or ended here. Only the patient's open
    /// encounters are touched (an admitted IP stay, or a non-cancelled OP appointment today); past encounters keep the doctor they had.
    /// An encounter whose doctor no longer holds an active assignment moves to the most recently assigned active doctor, or to none;
    /// an encounter with no doctor yet takes the most recent one. A doctor who still holds an active assignment is left alone.
    /// Reads saved assignments, so save first; its own changes are left in the unit of work for the caller to save.
    /// </summary>
    private async Task SyncEncounterDoctorAsync(Guid patientId, string careType)
    {
        var hospitalId = HospitalId;
        var active = await _db.PatientDoctorAssignments.AsNoTracking()
            .Where(a => a.HospitalId == hospitalId && a.PatientId == patientId && a.CareType == careType && a.EndedAtUtc == null)
            .OrderByDescending(a => a.AssignedAtUtc).Select(a => a.DoctorId).ToListAsync();
        var rows = await _db.PatientAssignments.Where(a => a.HospitalId == hospitalId && a.PatientId == patientId && a.PatientType == careType).ToListAsync();
        if (rows.Count == 0) return;
        var today = DateOnly.FromDateTime(DateTime.Now);
        var openAdmissions = careType == PatientDoctorAssignment.Ip
            ? (await _db.Admissions.AsNoTracking().Where(a => a.HospitalId == hospitalId && a.PatientId == patientId && a.Status == "Admitted").Select(a => a.Id).ToListAsync()).ToHashSet()
            : new HashSet<Guid>();
        var openAppointments = careType == PatientDoctorAssignment.Op
            ? (await _db.Appointments.AsNoTracking().Where(a => a.HospitalId == hospitalId && a.PatientId == patientId && a.AppointmentDate == today && a.Status != "Cancelled").Select(a => a.Id).ToListAsync()).ToHashSet()
            : new HashSet<Guid>();
        var names = await _db.Doctors.AsNoTracking().Where(d => active.Contains(d.Id))
            .Select(d => new { d.Id, d.Employee.FirstName, d.Employee.LastName }).ToDictionaryAsync(d => d.Id, d => ("Dr. " + $"{d.FirstName} {d.LastName}").Trim());
        foreach (var row in rows)
        {
            var open = (row.AdmissionId.HasValue && openAdmissions.Contains(row.AdmissionId.Value)) || (row.AppointmentId.HasValue && openAppointments.Contains(row.AppointmentId.Value));
            if (!open || (row.DoctorId.HasValue && active.Contains(row.DoctorId.Value))) continue;
            var next = active.Count > 0 ? active[0] : (Guid?)null;
            var before = row.DoctorName;
            row.DoctorId = next;
            row.DoctorName = next.HasValue && names.TryGetValue(next.Value, out var n) ? n : null;
            if (before != row.DoctorName)
                _audit.Record("nursing.patient_doctor_synced", nameof(PatientAssignment), row.Id.ToString(), new { row.PatientName, Previous = before, Doctor = row.DoctorName });
        }
    }

    public async Task<DoctorAssignmentDto> EndAssignment(Guid id, EndDoctorAssignmentRequest r)
    {
        await RejectRestrictedDoctor();
        var hospitalId = HospitalId;
        var row = await _db.PatientDoctorAssignments.FirstOrDefaultAsync(a => a.Id == id && a.HospitalId == hospitalId)
            ?? throw AppException.NotFound("Assignment not found.");
        if (row.EndedAtUtc != null) throw AppException.Conflict("ASSIGNMENT_ALREADY_ENDED", "That assignment has already ended.");
        End(row, r?.Reason ?? "Ended", DateTime.UtcNow, null);
        await _db.SaveChangesAsync(); // the sync below reads the saved assignments
        await SyncEncounterDoctorAsync(row.PatientId, row.CareType);
        await _db.SaveChangesAsync();
        return (await Map(new List<PatientDoctorAssignment> { row })).Single();
    }

    /// <summary>
    /// Used by booking and admission: the doctor a patient is booked or admitted under must be able to see that patient.
    /// Adds the row to the current unit of work (the caller saves). Never ends another doctor's assignment.
    /// </summary>
    public async Task EnsureAssigned(Guid patientId, Guid doctorId, string careType, string source)
    {
        await AddIfMissing(patientId, doctorId, careType, source, null);
    }

    private async Task<PatientDoctorAssignment> AddIfMissing(Guid patientId, Guid doctorId, string careType, string source, string? reason)
    {
        var hospitalId = HospitalId;
        var existing = await _db.PatientDoctorAssignments.FirstOrDefaultAsync(a => a.HospitalId == hospitalId && a.PatientId == patientId
            && a.DoctorId == doctorId && a.CareType == careType && a.EndedAtUtc == null);
        if (existing != null) return existing;
        var row = new PatientDoctorAssignment
        {
            HospitalId = hospitalId, PatientId = patientId, DoctorId = doctorId, CareType = careType, Source = source,
            Reason = Trim(reason), AssignedAtUtc = DateTime.UtcNow, AssignedByUserId = _user.UserId,
        };
        _db.PatientDoctorAssignments.Add(row);
        _audit.Record("patient.assignment.assigned", "PatientDoctorAssignment", row.Id.ToString(),
            new { patientId, doctorId, careType, source, reason = row.Reason });
        return row;
    }

    private void End(PatientDoctorAssignment row, string reason, DateTime now, Guid? replacedBy)
    {
        row.EndedAtUtc = now;
        row.EndedByUserId = _user.UserId;
        row.EndReason = Trim(reason);
        row.ReplacedByAssignmentId = replacedBy;
        _audit.Record(replacedBy == null ? "patient.assignment.ended" : "patient.assignment.reassigned", "PatientDoctorAssignment", row.Id.ToString(),
            new { row.PatientId, row.DoctorId, row.CareType, reason = row.EndReason, replacedBy });
    }

    private async Task RejectRestrictedDoctor()
    {
        // A doctor cannot hand patients to themselves or to colleagues; that is the administrator's decision.
        if (await _access.RestrictedDoctorIdAsync() != null)
            throw AppException.Forbidden("Only an authorised administrator can change patient assignments.");
    }

    private async Task RequirePatientAndDoctor(Guid patientId, Guid doctorId)
    {
        var hospitalId = HospitalId;
        if (!await _db.Patients.AnyAsync(p => p.Id == patientId && p.HospitalId == hospitalId))
            throw AppException.Invalid("Patient not found in this hospital.");
        if (!await _db.Doctors.AnyAsync(d => d.Id == doctorId && d.HospitalId == hospitalId && d.IsActive))
            throw AppException.Invalid("Select an active doctor of this hospital.");
    }

    private static string? Trim(string? s) { s = s?.Trim(); return string.IsNullOrEmpty(s) ? null : (s.Length > 500 ? s[..500] : s); }

    private async Task<List<DoctorAssignmentDto>> Map(List<PatientDoctorAssignment> rows)
    {
        if (rows.Count == 0) return new();
        var patientIds = rows.Select(r => r.PatientId).Distinct().ToList();
        var doctorIds = rows.Select(r => r.DoctorId).Distinct().ToList();
        var userIds = rows.Select(r => r.AssignedByUserId).Concat(rows.Select(r => r.EndedByUserId)).Where(i => i != null).Select(i => i!.Value).Distinct().ToList();
        var patients = await _db.Patients.AsNoTracking().Where(p => patientIds.Contains(p.Id)).Select(p => new { p.Id, p.FullName, p.Uhid }).ToDictionaryAsync(p => p.Id);
        var doctors = await _db.Doctors.AsNoTracking().Where(d => doctorIds.Contains(d.Id))
            .Select(d => new { d.Id, d.Specialization, Name = d.Employee.FirstName + " " + d.Employee.LastName }).ToDictionaryAsync(d => d.Id);
        var users = await _db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id))
            .Select(u => new { u.Id, Name = string.IsNullOrEmpty(u.FullName) ? u.Username : u.FullName }).ToDictionaryAsync(u => u.Id, u => u.Name);
        string UserName(Guid? id) => id != null && users.TryGetValue(id.Value, out var n) ? n : "System";
        return rows.Select(r => new DoctorAssignmentDto
        {
            Id = r.Id, PatientId = r.PatientId, PatientName = patients.GetValueOrDefault(r.PatientId)?.FullName ?? "",
            PatientUhid = patients.GetValueOrDefault(r.PatientId)?.Uhid ?? "", DoctorId = r.DoctorId,
            DoctorName = doctors.GetValueOrDefault(r.DoctorId)?.Name.Trim() ?? "", Specialization = doctors.GetValueOrDefault(r.DoctorId)?.Specialization ?? "",
            CareType = r.CareType, Source = r.Source, Reason = r.Reason, AssignedAtUtc = r.AssignedAtUtc, AssignedBy = UserName(r.AssignedByUserId),
            EndedAtUtc = r.EndedAtUtc, EndedBy = r.EndedAtUtc == null ? null : UserName(r.EndedByUserId), EndReason = r.EndReason, IsActive = r.EndedAtUtc == null,
        }).ToList();
    }
}
