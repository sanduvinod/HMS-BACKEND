using System;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class HospitalSubscriptionHistory : BaseEntity
{
    public Guid HospitalSubscriptionId { get; set; }
    public HospitalSubscription HospitalSubscription { get; set; } = null!;

    public Guid HospitalId { get; set; }
    public Hospital Hospital { get; set; } = null!;

    public Guid PlanId { get; set; }
    public string PlanName { get; set; }

    public string ActionType { get; set; }
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public decimal AmountPaid { get; set; }
    public string PaymentMethod { get; set; }
    public string? PaymentReference { get; set; }
    public string? PaymentReceiptUrl { get; set; }
    public string? AttachmentUrlsJson { get; set; }
    public string? Notes { get; set; }
    public string ChangedBy { get; set; }
}
