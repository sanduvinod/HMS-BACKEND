using System;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

/// <summary>
/// Which doctor currently looks after a patient, separately for outpatient (OP) and inpatient (IP) care.
/// A row is never edited to point at another doctor: a reassignment ends the row (EndedAtUtc) and adds a new one,
/// so the table is also the audit history. At most one active row exists per patient, doctor and care type; a patient may have several doctors at once.
/// </summary>
public class PatientDoctorAssignment : BaseEntity, IMustHaveTenant
{
    public const string Op = "OP";
    public const string Ip = "IP";
    public const string SourceManual = "Manual";
    public const string SourceAppointment = "Appointment";
    public const string SourceAdmission = "Admission";
    public const string SourceHandOff = "NursingHandOff";
    public const string SourceMigration = "Migration";

    public Guid HospitalId { get; set; }
    public Guid PatientId { get; set; }
    public Guid DoctorId { get; set; }
    public string CareType { get; set; } = Op;
    public string Source { get; set; } = SourceManual;
    public string? Reason { get; set; }
    public DateTime AssignedAtUtc { get; set; } = DateTime.UtcNow;
    public Guid? AssignedByUserId { get; set; }
    public DateTime? EndedAtUtc { get; set; }
    public Guid? EndedByUserId { get; set; }
    public string? EndReason { get; set; }
    /// <summary>The assignment that replaced this one, when it ended because of a reassignment.</summary>
    public Guid? ReplacedByAssignmentId { get; set; }
}
