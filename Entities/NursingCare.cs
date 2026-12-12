using System;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class PatientVital : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public Guid PatientId { get; set; }
    public string PatientName { get; set; } = string.Empty;
    public string PatientType { get; set; } = "IP";
    public Guid? AdmissionId { get; set; }
    public Guid? AppointmentId { get; set; }
    public Guid? FloorId { get; set; }
    public string? FloorName { get; set; }
    public Guid NurseEmployeeId { get; set; }
    public string NurseName { get; set; } = string.Empty;
    public Guid? RecordedByUserId { get; set; }
    public DateTime RecordedAtUtc { get; set; } = DateTime.UtcNow;
    public decimal? TemperatureC { get; set; }
    public int? PulseRate { get; set; }
    public int? RespiratoryRate { get; set; }
    public int? SystolicBp { get; set; }
    public int? DiastolicBp { get; set; }
    public int? Spo2 { get; set; }
    public decimal? WeightKg { get; set; }
    public decimal? HeightCm { get; set; }
    public decimal? BloodSugar { get; set; }
    public string? Notes { get; set; }
}

public class VitalsRequest : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public Guid PatientId { get; set; }
    public string PatientName { get; set; } = string.Empty;
    public string PatientType { get; set; } = "IP";
    public Guid? AdmissionId { get; set; }
    public Guid? AppointmentId { get; set; }
    public Guid AssignedNurseEmployeeId { get; set; }
    public string AssignedNurseName { get; set; } = string.Empty;
    public Guid? RequestedByUserId { get; set; }
    public string Status { get; set; } = "Pending";
    public string? Note { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public Guid? VitalId { get; set; }
}

public class NursingServiceRequest : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public Guid RequestKey { get; set; }
    public Guid PatientId { get; set; }
    public string PatientName { get; set; } = string.Empty;
    public string PatientType { get; set; } = "IP";
    public Guid? AdmissionId { get; set; }
    public Guid? AppointmentId { get; set; }
    public Guid? InvoiceId { get; set; }
    public Guid? ServiceId { get; set; }
    public string Category { get; set; } = string.Empty;
    public string ServiceName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Total { get; set; }
    public Guid NurseEmployeeId { get; set; }
    public string NurseName { get; set; } = string.Empty;
    public Guid? RequestedByUserId { get; set; }
    public string? FloorName { get; set; }
    public string? Note { get; set; }
    public Guid[] DiagnosticOrderIds { get; set; } = Array.Empty<Guid>();
}

/// <summary>
/// Care-team hand-off for one encounter (an OP appointment or an IP admission): which doctor the patient was sent to
/// and which nurse looks after them. One row per encounter; reassigning updates the row and the audit log keeps the history.
/// It does not change Appointment.DoctorId or Admission.DoctorId (those drive billing and scheduling).
/// </summary>
public class PatientAssignment : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public Guid PatientId { get; set; }
    public string PatientName { get; set; } = string.Empty;
    public string PatientType { get; set; } = "IP";
    public Guid? AdmissionId { get; set; }
    public Guid? AppointmentId { get; set; }
    public Guid? DoctorId { get; set; }
    public string? DoctorName { get; set; }
    public Guid? NurseEmployeeId { get; set; }
    public string? NurseName { get; set; }
    public Guid? AssignedByUserId { get; set; }
    public DateTime AssignedAtUtc { get; set; } = DateTime.UtcNow;
    public int ReassignCount { get; set; }
    public string? Note { get; set; }
}
