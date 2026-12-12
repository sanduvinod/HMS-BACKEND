using System;
using System.Collections.Generic;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class SubscriptionPlan : BaseEntity
{
    public string Name { get; set; }
    public string Code { get; set; }
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public string BillingCycle { get; set; }
    public int MaxBeds { get; set; }
    public int MaxDoctors { get; set; }
    public int MaxUsers { get; set; }
    public string? FeaturesJson { get; set; }
    public bool IsActive { get; set; }

    public ICollection<HospitalSubscription> HospitalSubscriptions { get; set; } = new List<HospitalSubscription>();
}
