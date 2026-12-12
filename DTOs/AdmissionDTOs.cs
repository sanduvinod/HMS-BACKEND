using System;
using System.Collections.Generic;

namespace HMS.Application.DTOs;

public class CreateAdmissionRequest
{
    public Guid PatientId { get; set; }
    public Guid DoctorId { get; set; }
    public Guid? RoomId { get; set; }
    public Guid BedId { get; set; }
    public string? AdmissionReason { get; set; }
    public decimal InitialDeposit { get; set; }
    public string? InitialPaymentMode { get; set; }
    public string? InitialPaymentReference { get; set; }
}

public class AddAdmissionChargeRequest
{
    public string? Category { get; set; }
    public string? Description { get; set; }
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public DateOnly? ChargeDate { get; set; }
    public Guid? DoctorId { get; set; }
}

public class AdmissionListQuery
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public string? Search { get; set; }
    public string? Status { get; set; }
    public string? Stay { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public string? SortBy { get; set; }
    public string? SortOrder { get; set; }
}

public class AdmissionPageDto
{
    public List<AdmissionDto> Items { get; set; } = new();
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

public class DoctorIpChargeDto
{
    public Guid ChargeId { get; set; }
    public Guid AdmissionId { get; set; }
    public string AdmissionNumber { get; set; }
    public string PatientName { get; set; }
    public string Description { get; set; }
    public string Category { get; set; }
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public decimal TotalPrice { get; set; }
    public DateOnly ChargeDate { get; set; }
    public string StayStatus { get; set; }
}

public class DoctorIpChargePageDto
{
    public List<DoctorIpChargeDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public decimal TotalAmount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}

public class AddAdmissionPaymentRequest
{
    public DateOnly? PaymentDate { get; set; }
    public decimal Amount { get; set; }
    public string? PaymentMode { get; set; }
    public string? TransactionReference { get; set; }
}

public class TransferAdmissionRequest
{
    public Guid? NewRoomId { get; set; }
    public Guid NewBedId { get; set; }
    public string? Reason { get; set; }
}

public class AdmissionChargeDto
{
    public Guid Id { get; set; }
    public string Category { get; set; }
    public string Description { get; set; }
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public decimal TotalPrice { get; set; }
    public DateOnly ChargeDate { get; set; }
    public Guid? DoctorId { get; set; }
    public string? DoctorName { get; set; }
    public bool IsAuto { get; set; }
}

public class AdmissionPaymentDto
{
    public Guid Id { get; set; }
    public decimal Amount { get; set; }
    public string PaymentMode { get; set; }
    public string? TransactionReference { get; set; }
    public DateTime PaymentDate { get; set; }
    public string ReceiptNumber { get; set; }
}

public class AdmissionDto
{
    public Guid Id { get; set; }
    public Guid HospitalId { get; set; }
    public string AdmissionNumber { get; set; }
    public Guid PatientId { get; set; }
    public string PatientName { get; set; }
    public string PatientUhid { get; set; }
    public Guid DoctorId { get; set; }
    public string DoctorName { get; set; }
    public string DoctorSpecialization { get; set; }
    public Guid? RoomId { get; set; }
    public string RoomNumber { get; set; }
    public string FloorNumber { get; set; }
    public string RoomTier { get; set; }
    public bool IsAc { get; set; }
    public decimal DailyRoomRate { get; set; }
    public decimal DoctorIpVisitFee { get; set; }
    public Guid BedId { get; set; }
    public string BedNumber { get; set; }
    public DateTime AdmissionDate { get; set; }
    public DateTime? DischargeDate { get; set; }
    public string AdmissionReason { get; set; }
    public string Status { get; set; }
    public int CalculatedDays { get; set; }
    public int StayDays { get; set; }
    public List<AdmissionBedStayDto> BedStays { get; set; } = new();
    public List<AdmissionDiagnosticOrderDto> DiagnosticOrders { get; set; } = new();

    public decimal RoomChargesTotal { get; set; }
    public decimal DoctorChargesTotal { get; set; }
    public decimal OtChargesTotal { get; set; }
    public decimal IcuChargesTotal { get; set; }
    public decimal OtherChargesTotal { get; set; }
    public decimal GrossTotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal NetTotal { get; set; }
    public decimal AdvancePaid { get; set; }
    public decimal BalanceDue { get; set; }

    public List<string> History { get; set; } = new();
    public List<AdmissionChargeDto> Charges { get; set; } = new();
    public List<AdmissionPaymentDto> Payments { get; set; } = new();
}

public class AdmissionDiagnosticOrderDto
{
    public string OrderNumber { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public string TestName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
}

public class AdmissionBedStayDto
{
    public string BedNumber { get; set; } = string.Empty;
    public string? WardName { get; set; }
    public string? RoomLabel { get; set; }
    public decimal DailyRate { get; set; }
    public DateTime FromUtc { get; set; }
    public DateTime? ToUtc { get; set; }
    public int Days { get; set; }
}

public class UpdateAdmissionChargeRequest
{
    public int Quantity { get; set; }
}
