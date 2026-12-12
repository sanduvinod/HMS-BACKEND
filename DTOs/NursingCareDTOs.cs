using System;
using System.Collections.Generic;

namespace HMS.Application.DTOs;

public class NursingBoardQuery
{
    public string? Type { get; set; }
    public Guid? FloorId { get; set; }
    public string? Vitals { get; set; }
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}

public class NursingKpiDto
{
    public int Assigned { get; set; }
    public int Op { get; set; }
    public int Ip { get; set; }
    public int PendingVitals { get; set; }
    public int CompletedVitals { get; set; }
    public int ServicesToday { get; set; }
    public int LabOpen { get; set; }
    public int RadiologyOpen { get; set; }
}

public class NursingFloorOverviewDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public bool ServesOutpatients { get; set; }
    public Guid? NurseEmployeeId { get; set; }
    public string? NurseName { get; set; }
    public int IpPatients { get; set; }
    public int OpPatients { get; set; }
    public int PendingVitals { get; set; }
}

public class NursingPatientDto
{
    public string Key { get; set; } = "";
    public Guid PatientId { get; set; }
    public string PatientName { get; set; } = "";
    public string? Uhid { get; set; }
    public int? Age { get; set; }
    public string? Gender { get; set; }
    public string Type { get; set; } = "IP";
    public Guid? AdmissionId { get; set; }
    public Guid? AppointmentId { get; set; }
    public Guid? InvoiceId { get; set; }
    public string Reference { get; set; } = "";
    public string? Floor { get; set; }
    public Guid? FloorId { get; set; }
    public string Location { get; set; } = "";
    public string? DoctorName { get; set; }
    public Guid? AssignedDoctorId { get; set; }
    public string? AssignedDoctorName { get; set; }
    public string Status { get; set; } = "";
    public string? NurseName { get; set; }
    public Guid? NurseEmployeeId { get; set; }
    public string NurseSource { get; set; } = "";
    public string VitalsStatus { get; set; } = "Pending";
    public DateTime? LastVitalsAtUtc { get; set; }
    public int OpenLab { get; set; }
    public int OpenRadiology { get; set; }
}

public class NursingScopeDto
{
    public bool Restricted { get; set; }
    public Guid? EmployeeId { get; set; }
    public string? EmployeeName { get; set; }
    public List<string> Floors { get; set; } = new();
}

public class NursingBoardDto
{
    public NursingKpiDto Kpis { get; set; } = new();
    public List<NursingFloorOverviewDto> Floors { get; set; } = new();
    public List<NursingPatientDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public NursingScopeDto Scope { get; set; } = new();
}

public class VitalDto
{
    public Guid Id { get; set; }
    public Guid PatientId { get; set; }
    public string PatientName { get; set; } = "";
    public string PatientType { get; set; } = "";
    public Guid? AdmissionId { get; set; }
    public Guid? AppointmentId { get; set; }
    public string? FloorName { get; set; }
    public Guid NurseEmployeeId { get; set; }
    public string NurseName { get; set; } = "";
    public DateTime RecordedAtUtc { get; set; }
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

public class VitalPageDto
{
    public List<VitalDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}

public class VitalQuery
{
    public Guid? PatientId { get; set; }
    public Guid? NurseEmployeeId { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}

public class EncounterRef
{
    public string PatientType { get; set; } = "";
    public Guid? AdmissionId { get; set; }
    public Guid? AppointmentId { get; set; }
}

public class RecordVitalsRequest : EncounterRef
{
    public Guid? NurseEmployeeId { get; set; }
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

public class AssignVitalsRequest : EncounterRef
{
    public Guid NurseEmployeeId { get; set; }
    public string? Note { get; set; }
}

public class VitalsRequestDto
{
    public Guid Id { get; set; }
    public Guid PatientId { get; set; }
    public string PatientName { get; set; } = "";
    public string PatientType { get; set; } = "";
    public Guid AssignedNurseEmployeeId { get; set; }
    public string AssignedNurseName { get; set; } = "";
    public string Status { get; set; } = "";
    public string? Note { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public class NursingServiceOptionDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string Group { get; set; } = "General";
    public decimal Price { get; set; }
}

public class NursingServiceItem
{
    public Guid ServiceId { get; set; }
    public int Quantity { get; set; } = 1;
}

public class AddNursingServicesRequest : EncounterRef
{
    public Guid RequestKey { get; set; }
    public Guid? NurseEmployeeId { get; set; }
    public string? Note { get; set; }
    public bool AllowRepeat { get; set; }
    public List<NursingServiceItem> Items { get; set; } = new();
}

public class OrderStateDto
{
    public string OrderNumber { get; set; } = "";
    public string Department { get; set; } = "";
    public string Status { get; set; } = "";
}

public class NursingServiceRequestDto
{
    public Guid Id { get; set; }
    public Guid PatientId { get; set; }
    public string PatientName { get; set; } = "";
    public string PatientType { get; set; } = "";
    public Guid? InvoiceId { get; set; }
    public Guid? AdmissionId { get; set; }
    public string Category { get; set; } = "";
    public string Group { get; set; } = "General";
    public string ServiceName { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Total { get; set; }
    public string NurseName { get; set; } = "";
    public string? Note { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public List<OrderStateDto> Orders { get; set; } = new();
}

public class NursingServiceRequestPageDto
{
    public List<NursingServiceRequestDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}

public class NursingServiceRequestQuery
{
    public Guid? PatientId { get; set; }
    public string? Group { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}

public class AssignPatientRequest : EncounterRef
{
    public Guid? DoctorId { get; set; }
    public Guid? NurseEmployeeId { get; set; }
    public string? Note { get; set; }
}

public class PatientAssignmentDto
{
    public Guid Id { get; set; }
    public Guid PatientId { get; set; }
    public string PatientName { get; set; } = "";
    public string PatientType { get; set; } = "";
    public Guid? AdmissionId { get; set; }
    public Guid? AppointmentId { get; set; }
    public Guid? DoctorId { get; set; }
    public string? DoctorName { get; set; }
    public Guid? NurseEmployeeId { get; set; }
    public string? NurseName { get; set; }
    public DateTime AssignedAtUtc { get; set; }
    public int ReassignCount { get; set; }
    public string? Note { get; set; }
}

public class PatientAssignmentQuery
{
    public Guid? PatientId { get; set; }
    public Guid? DoctorId { get; set; }
    public Guid? NurseEmployeeId { get; set; }
    public Guid? AppointmentId { get; set; }
    public Guid? AdmissionId { get; set; }
    public string? Type { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}

public class PatientAssignmentPageDto
{
    public List<PatientAssignmentDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}

public class CurrentVitalsDto
{
    public VitalDto? Latest { get; set; }
    public VitalDto? Previous { get; set; }
    public bool RecordedToday { get; set; }
}
