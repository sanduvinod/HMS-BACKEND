using System;
using System.Collections.Generic;

namespace HMS.Application.DTOs;

public class MembershipPlanDto
{
    public Guid Id { get; set; }
    public string Name { get; set; }
    public int Months { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal PurchaseFee { get; set; }
    public decimal RenewalFee { get; set; }
    public bool IncludesPharmacy { get; set; }
    public bool IsActive { get; set; }
    public List<string> Services { get; set; } = new();
}

public class SaveMembershipPlanRequest
{
    public string Name { get; set; }
    public int Months { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal PurchaseFee { get; set; }
    public decimal RenewalFee { get; set; }
    public bool IncludesPharmacy { get; set; }
    public bool? IsActive { get; set; }
    public List<string> Services { get; set; } = new();
}

public class PatientMembershipDto
{
    public Guid Id { get; set; }
    public string MembershipNumber { get; set; }
    public Guid PatientId { get; set; }
    public string PatientName { get; set; }
    public string PatientUhid { get; set; }
    public Guid MembershipPlanId { get; set; }
    public string PlanName { get; set; }
    public decimal DiscountPercent { get; set; }
    public bool IncludesPharmacy { get; set; }
    public List<string> Services { get; set; } = new();
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal Fee { get; set; }
    public string PurchaseType { get; set; }
    public Guid? RenewedFromMembershipId { get; set; }
    public string? RenewedFromNumber { get; set; }
    public bool IsCancelled { get; set; }
    public string PaymentMode { get; set; }
    public string PaymentReference { get; set; }
}

public class CreatePatientMembershipRequest
{
    public Guid PatientId { get; set; }
    public Guid MembershipPlanId { get; set; }
    public DateOnly StartDate { get; set; }
    public Guid? RenewedFromMembershipId { get; set; }
    public string? PaymentMode { get; set; }
    public string? PaymentReference { get; set; }
}
