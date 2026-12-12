using System;
using System.Collections.Generic;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class HospitalSubscription : BaseEntity
{
    public Guid HospitalId { get; set; }
    public Hospital Hospital { get; set; } = null!;

    public Guid PlanId { get; set; }
    public SubscriptionPlan Plan { get; set; } = null!;

    public string PlanName { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public DateTime? GracePeriodEndDate { get; set; }
    public string Status { get; set; }

    public decimal? LastPaymentAmount { get; set; }
    public string? LastPaymentMethod { get; set; }
    public string? LastPaymentReference { get; set; }
    public string? LastPaymentReceiptUrl { get; set; }
    public string? Notes { get; set; }

    public ICollection<HospitalSubscriptionHistory> History { get; set; } = new List<HospitalSubscriptionHistory>();
}
