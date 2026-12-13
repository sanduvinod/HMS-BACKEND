using System;
using System.Collections.Generic;

namespace HMS.Application.DTOs;

public class BookAppointmentRequest
{
    public string? TokenNumber { get; set; }
    public Guid? PatientId { get; set; }
    public string? PatientName { get; set; }
    public string? PatientPhone { get; set; }
    public int? PatientAge { get; set; }
    public string? PatientSex { get; set; }
    public Guid DoctorId { get; set; }
    public string? DoctorName { get; set; }
    public DateOnly AppointmentDate { get; set; }
    public string? AppointmentTime { get; set; }
    public decimal ConsultationFee { get; set; }
    public bool PaymentReceived { get; set; }
    public string? PaymentMode { get; set; }
    public string? PaymentReference { get; set; }
    public string? Notes { get; set; }
}

public class AppointmentListQuery
{
    public string? Search { get; set; }
    public string? Status { get; set; }
    public Guid? DoctorId { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public string? SortBy { get; set; }
    public string? SortOrder { get; set; }
}

public class AppointmentPageDto
{
    public List<AppointmentDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int TotalAll { get; set; }
    public int PeriodCount { get; set; }
    public Dictionary<string, int> StatusCounts { get; set; } = new();
    public int Page { get; set; }
    public int PageSize { get; set; }
}

public class AppointmentDto
{
    /// <summary>The action buttons this row offers the signed-in user. Decided by the API from the status and the user's permissions.</summary>
    public List<string> AllowedActions { get; set; } = new();
    public Guid? InvoiceId { get; set; }
    public Guid Id { get; set; }
    public Guid HospitalId { get; set; }
    public string TokenNumber { get; set; }
    public Guid PatientId { get; set; }
    public string PatientName { get; set; }
    public string PatientPhone { get; set; }
    public int? PatientAge { get; set; }
    public string? PatientSex { get; set; }
    public Guid DoctorId { get; set; }
    public string DoctorName { get; set; }
    public DateOnly AppointmentDate { get; set; }
    public string AppointmentTime { get; set; }
    public decimal ConsultationFee { get; set; }
    public bool PaymentReceived { get; set; }
    public string PaymentMode { get; set; }
    public string? PaymentReference { get; set; }
    public string Status { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public class SaveConsultationRequest
{
    public string? Kind { get; set; }
    public Guid? AdmissionId { get; set; }
    public string? HospitalCourse { get; set; }
    public string? DischargeCondition { get; set; }
    public List<ClinicalMedicineDto>? Medicines { get; set; }
    public Guid? AppointmentId { get; set; }
    public Guid PatientId { get; set; }
    public string? PatientName { get; set; }
    public Guid DoctorId { get; set; }
    public string? DoctorName { get; set; }
    public string? TokenNumber { get; set; }
    public string ChiefComplaint { get; set; }
    public string? History { get; set; }
    public string? Allergies { get; set; }
    public string? Examination { get; set; }
    public int? BloodPressureSystolic { get; set; }
    public int? BloodPressureDiastolic { get; set; }
    public int? PulseRate { get; set; }
    public decimal? BodyTemperature { get; set; }
    public int? RespiratoryRate { get; set; }
    public int? OxygenSaturation { get; set; }
    public decimal? WeightKg { get; set; }
    public decimal? HeightCm { get; set; }
    public decimal? Bmi { get; set; }
    public string? Diagnosis { get; set; }
    public string? Advice { get; set; }
    public DateOnly? FollowUpDate { get; set; }
    public bool IsAdmittedToIp { get; set; }
    public string? Status { get; set; }
}

public class ConsultationDto
{
    public string Kind { get; set; }
    public Guid? AdmissionId { get; set; }
    public string? HospitalCourse { get; set; }
    public string? DischargeCondition { get; set; }
    public List<ClinicalMedicineDto> Medicines { get; set; } = new();
    public DateTime? FinalizedAtUtc { get; set; }
    public string? FinalizedBy { get; set; }
    public Guid Id { get; set; }
    public Guid HospitalId { get; set; }
    public Guid? AppointmentId { get; set; }
    public Guid PatientId { get; set; }
    public string PatientName { get; set; }
    public Guid DoctorId { get; set; }
    public string DoctorName { get; set; }
    public DateOnly ConsultationDate { get; set; }
    public string? TokenNumber { get; set; }
    public string ChiefComplaint { get; set; }
    public string? History { get; set; }
    public string? Allergies { get; set; }
    public string? Examination { get; set; }
    public int? BloodPressureSystolic { get; set; }
    public int? BloodPressureDiastolic { get; set; }
    public int? PulseRate { get; set; }
    public decimal? BodyTemperature { get; set; }
    public int? RespiratoryRate { get; set; }
    public int? OxygenSaturation { get; set; }
    public decimal? WeightKg { get; set; }
    public decimal? HeightCm { get; set; }
    public decimal? Bmi { get; set; }
    public string Diagnosis { get; set; }
    public string? Advice { get; set; }
    public DateOnly? FollowUpDate { get; set; }
    public bool IsAdmittedToIp { get; set; }
    public string Status { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public class CreatePrescriptionRequest
{
    public Guid? ConsultationId { get; set; }
    public Guid? AdmissionId { get; set; }
    public Guid PatientId { get; set; }
    public string PatientName { get; set; }
    public Guid? DoctorId { get; set; }
    public string DoctorName { get; set; }
    public bool AmountReceived { get; set; }
    public List<PrescriptionItemDto> Items { get; set; } = new();
}

public class PrescriptionItemDto
{
    public string MedicineName { get; set; }
    public string? Dose { get; set; }
    public string? Form { get; set; }
    public string? Route { get; set; }
    public string? Frequency { get; set; }
    public string? Duration { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal { get; set; }
    public string? Instructions { get; set; }
    public string? BatchNumber { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    public int DispensedQuantity { get; set; }
}

public class PrescriptionDto
{
    public Guid Id { get; set; }
    public Guid HospitalId { get; set; }
    public string PrescriptionNumber { get; set; }
    public Guid? ConsultationId { get; set; }
    public Guid? AdmissionId { get; set; }
    public Guid PatientId { get; set; }
    public string PatientName { get; set; }
    public Guid? DoctorId { get; set; }
    public string DoctorName { get; set; }
    public DateOnly PrescriptionDate { get; set; }
    public decimal TotalAmount { get; set; }
    public bool AmountReceived { get; set; }
    public string Status { get; set; }
    public List<PrescriptionItemDto> Items { get; set; } = new();
    public DateTime CreatedAtUtc { get; set; }
}

public class PrescriptionPageDto
{
    public List<PrescriptionDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}

public class CreateOpInvoiceRequest
{
    /// <summary>Use the patient's advance held on earlier OP invoices toward this bill.</summary>
    public bool ApplyAdvance { get; set; }
    public Guid? AppointmentId { get; set; }
    public Guid PatientId { get; set; }
    public string? PatientName { get; set; }
    public string? DoctorName { get; set; }
    public decimal DiscountAmount { get; set; }
    public string? DiscountReason { get; set; }
    public Guid? DiscountAuthorityId { get; set; }
    public decimal? DiscountPercent { get; set; }
    public DateTime? InvoiceDate { get; set; }
    public decimal TotalPaid { get; set; }
    public string? PaymentMode { get; set; }
    public string? PaymentReference { get; set; }
    public List<OpInvoiceLineDto> Lines { get; set; } = new();
}

public class AddOpInvoiceLinesRequest
{
    public List<OpInvoiceLineDto> Lines { get; set; } = new();
}

public class OpReceiptDto
{
    public Guid Id { get; set; }
    public string ReceiptNumber { get; set; }
    public DateOnly PaymentDate { get; set; }
    public decimal Amount { get; set; }
    public string PaymentMode { get; set; }
    public string? PaymentReference { get; set; }
}

public class CollectOpPaymentRequest
{
    public DateOnly? PaymentDate { get; set; }
    public decimal Amount { get; set; }
    public string PaymentMode { get; set; }
    public string? PaymentReference { get; set; }
}

public class OpInvoiceLineDto
{
    public Guid? ServiceId { get; set; }
    public Guid? ConsultationDoctorId { get; set; }
    public string? Category { get; set; }
    public string? ItemName { get; set; }
    public decimal Price { get; set; }
    public int Quantity { get; set; }
    public decimal LineTotal { get; set; }
    public bool IsPaid { get; set; }
}

public class OpInvoiceDto
{
    /// <summary>The action buttons this row offers the signed-in user. Decided by the API from the status and the user's permissions.</summary>
    public List<string> AllowedActions { get; set; } = new();
    public Guid Id { get; set; }
    public Guid HospitalId { get; set; }
    public string InvoiceNumber { get; set; }
    public Guid PatientId { get; set; }
    public string PatientName { get; set; }
    public string DoctorName { get; set; }
    public DateTime InvoiceDate { get; set; }
    public decimal GrossSubtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal NetTotal { get; set; }
    public decimal TotalPaid { get; set; }
    public decimal BalanceDue { get; set; }
    public string PaymentStatus { get; set; }
    public string PaymentMode { get; set; }
    public string? PaymentReference { get; set; }
    public string? DiscountReason { get; set; }
    public Guid? DiscountAuthorityId { get; set; }
    public string? DiscountAuthorityName { get; set; }
    public decimal? DiscountPercent { get; set; }
    public decimal AdvanceHeld { get; set; }
    /// <summary>True once the invoice was generated by the bulk Invoice action; the list shows "Report Issued" in green.</summary>
    public bool ReportIssued { get; set; }
    public DateTime? ReportIssuedAtUtc { get; set; }
    public List<OpReceiptDto> Payments { get; set; } = new();
    public List<OpInvoiceLineDto> Lines { get; set; } = new();
}

public class OpInvoiceListQuery
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public string? Search { get; set; }
    public string? Status { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public string? SortBy { get; set; }
    public string? SortOrder { get; set; }
}

public class OpInvoicePageDto
{
    public List<OpInvoiceDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int TotalAll { get; set; }
    public int PeriodCount { get; set; }
    public decimal PeriodBilled { get; set; }
    public decimal PeriodCollected { get; set; }
    public decimal PeriodDue { get; set; }
    public Dictionary<string, int> StatusCounts { get; set; } = new();
    public int Page { get; set; }
    public int PageSize { get; set; }
}

public class RescheduleAppointmentRequest
{
    public DateOnly AppointmentDate { get; set; }
    public string AppointmentTime { get; set; }
    public Guid? DoctorId { get; set; }
    public string Reason { get; set; }
}

public class ClinicalMedicineDto
{
    public string Name { get; set; }
    public string? Dose { get; set; }
    public string? Route { get; set; }
    public string? Frequency { get; set; }
    public string? Duration { get; set; }
    public string? Instructions { get; set; }
}

public class RefundOpAdvanceRequest
{
    public string? Reason { get; set; }
}

public class OpAdvanceDto
{
    public decimal Available { get; set; }
}

/// <summary>Everything the printable OPD consultation paper shows for one completed appointment, read from the records (nothing typed in the browser).</summary>
public class OpdPaperDto
{
    public Guid AppointmentId { get; set; }
    public string TokenNumber { get; set; } = string.Empty;
    public DateOnly AppointmentDate { get; set; }
    public string AppointmentTime { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string DoctorName { get; set; } = string.Empty;
    public string? DoctorQualification { get; set; }
    public string? DoctorSpecialization { get; set; }
    public string? DoctorRegistrationNo { get; set; }
    public string Uhid { get; set; } = string.Empty;
    public string PatientName { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Gender { get; set; }
    public DateOnly? Dob { get; set; }
    public int? AgeYears { get; set; }
    public string? Address { get; set; }
    public OpdPaperVitalsDto Vitals { get; set; } = new();
    public string? ChiefComplaint { get; set; }
    public string? Diagnosis { get; set; }
    public string? Advice { get; set; }
    public DateOnly? FollowUpDate { get; set; }
    public List<ClinicalMedicineDto> Medicines { get; set; } = new();
}

public class OpdPaperVitalsDto
{
    public decimal? TemperatureC { get; set; }
    public int? Pulse { get; set; }
    public int? Systolic { get; set; }
    public int? Diastolic { get; set; }
    public int? Spo2 { get; set; }
    public decimal? HeightCm { get; set; }
    public decimal? WeightKg { get; set; }
}
