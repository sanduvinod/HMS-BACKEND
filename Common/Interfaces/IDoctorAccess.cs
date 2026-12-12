using System;
using System.Linq;
using System.Threading.Tasks;

namespace HMS.Application.Common.Interfaces;

/// <summary>
/// Doctor-level data isolation. A signed-in user whose employee record has a doctor profile is a "restricted doctor":
/// they only reach patients that have an active assignment to that doctor. The doctor identity is always worked out on
/// the server from the authenticated user (User -> Employee -> Doctor); it is never read from the request.
/// Users without a doctor profile, and doctors holding the "all patients" permission, are not restricted.
/// </summary>
public interface IDoctorAccess
{
    /// <summary>The doctor id of the signed-in user when they are restricted, otherwise null.</summary>
    Task<Guid?> RestrictedDoctorIdAsync();

    /// <summary>
    /// Patients actively assigned to the restricted doctor (optionally for one care type), or null when the user is unrestricted.
    /// Use as <c>q.Where(x =&gt; ids.Contains(x.PatientId))</c>; it stays a subquery in the database.
    /// </summary>
    Task<IQueryable<Guid>?> AssignedPatientIdsAsync(string? careType = null);

    /// <summary>Throws 404 (not 403, so existence is not revealed) when a restricted doctor has no active assignment for the patient.</summary>
    Task EnsurePatientAsync(Guid patientId, string? careType = null);

    /// <summary>Same check for a patient reached through an admission id.</summary>
    Task EnsureAdmissionAsync(Guid admissionId);

    Task<bool> CanAccessPatientAsync(Guid patientId, string? careType = null);
}
