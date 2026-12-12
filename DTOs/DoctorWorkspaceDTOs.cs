using System;
using System.Collections.Generic;

namespace HMS.Application.DTOs;

public class WorkspaceMeDto
{
    public Guid? DoctorId { get; set; }
    public string? DoctorName { get; set; }
    /// <summary>True when the server limits this user to their own doctor profile; false users may pick a doctor.</summary>
    public bool Restricted { get; set; }
    public bool CanOrderMedicines { get; set; }
}

public class WorkspaceKpiDto
{
    public int TotalAppointments { get; set; }
    public int IpPatients { get; set; }
    public int Open { get; set; }
    public int Closed { get; set; }
    public int TreatedToday { get; set; }
    public int PendingConsultations { get; set; }
}

public class WorkspaceStatusOverviewDto
{
    public int Scheduled { get; set; }
    public int OpWaiting { get; set; }
    public int InConsultation { get; set; }
    public int Treated { get; set; }
    public int Pending { get; set; }
    public int Closed { get; set; }
    public int IpNeedingAttention { get; set; }
}

public class WorkspaceDashboardDto
{
    public DateOnly Date { get; set; }
    public WorkspaceKpiDto Kpis { get; set; } = new();
    public WorkspaceStatusOverviewDto Overview { get; set; } = new();
}

public class WorkspaceListQuery
{
    /// <summary>All, OP, IP, Open or Closed.</summary>
    public string? Filter { get; set; }
    public string? Search { get; set; }
    public Guid? DoctorId { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public class WorkspaceVitalsDto
{
    public DateTime RecordedAtUtc { get; set; }
    public string NurseName { get; set; } = "";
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
    public bool Critical { get; set; }
}

public class WorkspaceRowDto
{
    /// <summary>OP or IP.</summary>
    public string CareType { get; set; } = "OP";
    public Guid PatientId { get; set; }
    public string PatientName { get; set; } = "";
    public string Uhid { get; set; } = "";
    public int? AgeYears { get; set; }
    public string? Gender { get; set; }
    public Guid? AppointmentId { get; set; }
    public string? AppointmentNumber { get; set; }
    public string? AppointmentTime { get; set; }
    public string? AppointmentStatus { get; set; }
    public Guid? AdmissionId { get; set; }
    public string? AdmissionNumber { get; set; }
    public string? Bed { get; set; }
    public Guid DoctorId { get; set; }
    public string DoctorName { get; set; } = "";
    public string? NurseName { get; set; }
    /// <summary>None, Draft or Completed.</summary>
    public string ConsultationStatus { get; set; } = "None";
    /// <summary>Open or Closed.</summary>
    public string State { get; set; } = "Open";
    /// <summary>Urgent when the latest vitals are critical, or an admitted patient has had no consultation today; otherwise Routine.</summary>
    public string Priority { get; set; } = "Routine";
    public WorkspaceVitalsDto? LatestVitals { get; set; }
}

public class WorkspaceListDto
{
    public List<WorkspaceRowDto> Items { get; set; } = new();
    public int Total { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public Dictionary<string, int> Counts { get; set; } = new();
}

public class WorkspaceConsultationSummaryDto
{
    public Guid Id { get; set; }
    public DateOnly ConsultationDate { get; set; }
    public string DoctorName { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Status { get; set; } = "";
    public string? ChiefComplaint { get; set; }
    public string? Diagnosis { get; set; }
    public string? Advice { get; set; }
    public int MedicineCount { get; set; }
}

public class WorkspaceOrderRowDto
{
    public Guid Id { get; set; }
    public string OrderNumber { get; set; } = "";
    public string Department { get; set; } = "";
    public string TestName { get; set; } = "";
    public string Status { get; set; } = "";
    public string Priority { get; set; } = "";
    public string? Source { get; set; }
    public string? DoctorName { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ReleasedAtUtc { get; set; }
    public string? Findings { get; set; }
    public string? Impression { get; set; }
    public List<WorkspaceResultLineDto> Results { get; set; } = new();
}

public class WorkspaceResultLineDto
{
    public string Name { get; set; } = "";
    public string? Value { get; set; }
    public string? Unit { get; set; }
    public string? Range { get; set; }
}

public class WorkspacePrescriptionDto
{
    public Guid Id { get; set; }
    public string PrescriptionNumber { get; set; } = "";
    public DateOnly PrescriptionDate { get; set; }
    public string DoctorName { get; set; } = "";
    public string Status { get; set; } = "";
    public List<WorkspaceMedicineDto> Items { get; set; } = new();
}

public class WorkspaceMedicineDto
{
    public string MedicineName { get; set; } = "";
    public string? Dose { get; set; }
    public string? Route { get; set; }
    public string? Frequency { get; set; }
    public string? Duration { get; set; }
    public int Quantity { get; set; }
    public string? Instructions { get; set; }
}

public class WorkspaceServiceLineDto
{
    public string Source { get; set; } = "";
    public string Category { get; set; } = "";
    public string Name { get; set; } = "";
    public int Quantity { get; set; }
    public decimal Total { get; set; }
    public DateTime At { get; set; }
    public bool Paid { get; set; }
}

public class WorkspaceNoteDto
{
    public string Kind { get; set; } = "";
    public string Text { get; set; } = "";
    public string NurseName { get; set; } = "";
    public DateTime RecordedAtUtc { get; set; }
}

public class WorkspacePatientDto
{
    public Guid Id { get; set; }
    public string Uhid { get; set; } = "";
    public string FullName { get; set; } = "";
    public DateOnly? Dob { get; set; }
    public int? AgeYears { get; set; }
    public string? Gender { get; set; }
    public string? BloodGroup { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? EmergencyContact { get; set; }
}

public class WorkspaceRecordDto
{
    public WorkspacePatientDto Patient { get; set; } = new();
    public WorkspaceRowDto Encounter { get; set; } = new();
    public string? AdmissionReason { get; set; }
    public ConsultationDto? Consultation { get; set; }
    public WorkspaceVitalsDto? LatestVitals { get; set; }
    public List<WorkspaceVitalsDto> VitalsHistory { get; set; } = new();
    public List<WorkspaceNoteDto> NursingNotes { get; set; } = new();
    public List<WorkspaceConsultationSummaryDto> PreviousConsultations { get; set; } = new();
    public List<WorkspaceOrderRowDto> DiagnosticOrders { get; set; } = new();
    public List<WorkspacePrescriptionDto> Prescriptions { get; set; } = new();
    public List<WorkspaceServiceLineDto> Services { get; set; } = new();
    /// <summary>The appointment can still take orders and be closed.</summary>
    public bool CanOrder { get; set; }
    public bool CanStart { get; set; }
    public bool CanClose { get; set; }
}

public class WorkspaceCatalogItemDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public decimal Price { get; set; }
}

public class WorkspaceEncounterRef
{
    public Guid PatientId { get; set; }
    public Guid? AppointmentId { get; set; }
    public Guid? AdmissionId { get; set; }
}

public class WorkspaceServiceItem
{
    public Guid ServiceId { get; set; }
    public int Quantity { get; set; } = 1;
}

public class SubmitDoctorOrdersRequest : WorkspaceEncounterRef
{
    /// <summary>Generated by the browser for one cart. Submitting it again returns the first result and orders nothing more.</summary>
    public Guid RequestKey { get; set; }
    public List<WorkspaceServiceItem> Services { get; set; } = new();
    public List<PrescriptionItemDto> Medicines { get; set; } = new();
    /// <summary>Routine or Urgent: applies to the laboratory and radiology orders of this submit.</summary>
    public string? Priority { get; set; }
    /// <summary>Confirms ordering something already ordered for this visit.</summary>
    public bool AllowRepeat { get; set; }
}

public class DoctorOrderLineDto
{
    public string Kind { get; set; } = "";
    public string Name { get; set; } = "";
    public int Quantity { get; set; }
    public string Status { get; set; } = "";
    public string? Reference { get; set; }
}

public class DoctorOrderResultDto
{
    public Guid BatchId { get; set; }
    public Guid RequestKey { get; set; }
    public Guid ConsultationId { get; set; }
    public bool Replayed { get; set; }
    public string CareType { get; set; } = "OP";
    public string? InvoiceNumber { get; set; }
    public string? PrescriptionNumber { get; set; }
    public int HeldForPayment { get; set; }
    public List<DoctorOrderLineDto> Lines { get; set; } = new();
}

public class SaveWorkspaceConsultationRequest : WorkspaceEncounterRef
{
    public SaveConsultationRequest Consultation { get; set; } = new();
}
