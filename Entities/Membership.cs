using System;
using System.Collections.Generic;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class MembershipPlan : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string Name { get; set; }
    public int Months { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal PurchaseFee { get; set; }
    public decimal RenewalFee { get; set; }
    public bool IncludesPharmacy { get; set; }
    public bool IsActive { get; set; }
    public List<string> Services { get; set; } = new();
}

public class PatientMembership : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string MembershipNumber { get; set; }
    public Guid PatientId { get; set; }
    public Guid MembershipPlanId { get; set; }
    public string PlanName { get; set; }
    public decimal DiscountPercent { get; set; }
    public bool IncludesPharmacy { get; set; }
    public List<string> Services { get; set; } = new();
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal Fee { get; set; }
    public string PaymentMode { get; set; }
    public string PaymentReference { get; set; }
    public string PurchaseType { get; set; }
    public Guid? RenewedFromMembershipId { get; set; }
    public bool IsCancelled { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public Guid? CancelledByUserId { get; set; }
    public Guid? SoldByUserId { get; set; }

    public Patient Patient { get; set; } = null!;
}
