using System;
using System.Linq;
using System.Threading.Tasks;
using HMS.Application.Common;
using HMS.Application.Common.Interfaces;
using HMS.Application.Security;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HMS.Application.Services;

public class DoctorAccessService : IDoctorAccess
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _user;
    private bool _resolved;
    private Guid? _doctorId;

    public DoctorAccessService(IAppDbContext db, ICurrentUserService user)
    {
        _db = db;
        _user = user;
    }

    public async Task<Guid?> RestrictedDoctorIdAsync()
    {
        if (_resolved) return _doctorId;
        var userId = _user.UserId;
        var hospitalId = _user.HospitalId;
        // Not signed in as a hospital user (platform admin, background work): nothing to restrict here; the endpoint's own rules apply.
        if (userId == null || hospitalId == null || _user.IsPlatformAdmin || _user.Has(Permissions.DoctorWorkspaceAllPatients))
        {
            _resolved = true;
            return _doctorId = null;
        }
        // Includes inactive doctors on purpose: a deactivated doctor stays restricted (sees nothing) instead of becoming unrestricted.
        _doctorId = await _db.Doctors.AsNoTracking()
            .Where(d => d.Employee.UserId == userId && d.HospitalId == hospitalId)
            .Select(d => (Guid?)d.Id).FirstOrDefaultAsync();
        _resolved = true;
        return _doctorId;
    }

    public async Task<IQueryable<Guid>?> AssignedPatientIdsAsync(string? careType = null)
    {
        var doctorId = await RestrictedDoctorIdAsync();
        if (doctorId == null) return null;
        var me = doctorId.Value;
        // No AsNoTracking here: this runs as a subquery, where it would turn the whole outer query (including edits) no-tracking.
        return _db.PatientDoctorAssignments
            .Where(a => a.DoctorId == me && a.EndedAtUtc == null && (careType == null || a.CareType == careType))
            .Select(a => a.PatientId);
    }

    public async Task<bool> CanAccessPatientAsync(Guid patientId, string? careType = null)
    {
        var ids = await AssignedPatientIdsAsync(careType);
        return ids == null || await ids.AnyAsync(id => id == patientId);
    }

    public async Task EnsurePatientAsync(Guid patientId, string? careType = null)
    {
        if (!await CanAccessPatientAsync(patientId, careType)) throw Denied();
    }

    public async Task EnsureAdmissionAsync(Guid admissionId)
    {
        var ids = await AssignedPatientIdsAsync(PatientDoctorAssignment.Ip);
        if (ids == null) return;
        var allowed = await _db.Admissions.AsNoTracking().Where(a => a.Id == admissionId && ids.Contains(a.PatientId)).AnyAsync();
        if (!allowed) throw Denied();
    }

    // Deliberately the same answer as a record that does not exist.
    private static AppException Denied() => AppException.NotFound("Record not found.");
}

/// <summary>Used only where a service is built by hand (tests, tools) without the request pipeline: no doctor restriction.</summary>
public sealed class NoDoctorAccess : IDoctorAccess
{
    public static readonly NoDoctorAccess Instance = new();
    public Task<Guid?> RestrictedDoctorIdAsync() => Task.FromResult<Guid?>(null);
    public Task<IQueryable<Guid>?> AssignedPatientIdsAsync(string? careType = null) => Task.FromResult<IQueryable<Guid>?>(null);
    public Task EnsurePatientAsync(Guid patientId, string? careType = null) => Task.CompletedTask;
    public Task EnsureAdmissionAsync(Guid admissionId) => Task.CompletedTask;
    public Task<bool> CanAccessPatientAsync(Guid patientId, string? careType = null) => Task.FromResult(true);
}
