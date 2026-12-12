using System;
using System.Collections.Generic;

namespace HMS.Application.DTOs;

public class SubscriptionPlanDto
{
    public Guid Id { get; set; }
    public string Name { get; set; }
    public string Code { get; set; }
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public string BillingCycle { get; set; }
    public int MaxBeds { get; set; }
    public int MaxDoctors { get; set; }
    public int MaxUsers { get; set; }
    public List<string> Features { get; set; } = new();
    public bool IsActive { get; set; }
    public int ActiveHospitalsCount { get; set; }
}

public class UpdateSubscriptionPlanRequest
{
    public string Name { get; set; }
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public string BillingCycle { get; set; }
    public int MaxBeds { get; set; }
    public int MaxDoctors { get; set; }
    public int MaxUsers { get; set; }
    public List<string>? Features { get; set; }
}

public class CreateSubscriptionPlanRequest
{
    public string Name { get; set; }
    public string? Code { get; set; }
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public string BillingCycle { get; set; }
    public int MaxBeds { get; set; }
    public int MaxDoctors { get; set; }
    public int MaxUsers { get; set; }
    public List<string>? Features { get; set; }
}

public class HospitalSubscriptionDto
{
    public Guid Id { get; set; }
    public Guid HospitalId { get; set; }
    public string HospitalName { get; set; }
    public string HospitalCode { get; set; }
    public Guid PlanId { get; set; }
    public string PlanName { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public DateTime? GracePeriodEndDate { get; set; }
    public string Status { get; set; }
    public int DaysRemaining { get; set; }
    public decimal? LastPaymentAmount { get; set; }
    public string? LastPaymentMethod { get; set; }
    public string? LastPaymentReference { get; set; }
    public string? LastPaymentReceiptUrl { get; set; }
    public string? Notes { get; set; }
    public List<HospitalSubscriptionHistoryDto> History { get; set; } = new();
}

public class HospitalSubscriptionHistoryDto
{
    public Guid Id { get; set; }
    public Guid HospitalSubscriptionId { get; set; }
    public Guid HospitalId { get; set; }
    public Guid PlanId { get; set; }
    public string PlanName { get; set; }
    public string ActionType { get; set; }
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public decimal AmountPaid { get; set; }
    public string PaymentMethod { get; set; }
    public string? PaymentReference { get; set; }
    public string? PaymentReceiptUrl { get; set; }
    public List<string> AttachmentUrls { get; set; } = new();
    public string? Notes { get; set; }
    public string ChangedBy { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public class AssignSubscriptionRequest
{
    public Guid PlanId { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public decimal AmountPaid { get; set; }
    public string PaymentMethod { get; set; }
    public string? PaymentReference { get; set; }
    public string? PaymentReceiptUrl { get; set; }
    public List<string>? AttachmentUrls { get; set; }
    public string? Notes { get; set; }
}

public class ExtendSubscriptionDateRequest
{
    public DateTime NewEndDate { get; set; }
    public string Reason { get; set; }
    public decimal? AmountPaid { get; set; }
    public string? PaymentMethod { get; set; }
    public string? PaymentReference { get; set; }
    public string? PaymentReceiptUrl { get; set; }
    public List<string>? AttachmentUrls { get; set; }
    public string? Status { get; set; }
}
