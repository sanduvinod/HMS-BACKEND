using System;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

/// <summary>
/// One calculated share: money collected on one bill, for one service category, split between a recipient
/// (a doctor or a referral doctor) and the hospital. The percentages and amounts are a snapshot taken when the
/// payment was collected, so later changes to the configured shares never rewrite history.
/// </summary>
public class PayoutEntry : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string RecipientType { get; set; } = "Doctor";   // Doctor | Referral
    public Guid RecipientId { get; set; }
    public string RecipientName { get; set; } = "";
    public string SourceType { get; set; } = "OP";           // OP invoice | IP admission | OP pharmacy sale
    public Guid SourceId { get; set; }
    public Guid PaymentRefId { get; set; }                   // the collection event this share came from
    public string BillNumber { get; set; } = "";
    public DateTime BillDateUtc { get; set; }
    /// <summary>When the money behind this share was collected (OP receipt date, IP payment date, pharmacy sale time).</summary>
    public DateTime CollectedAtUtc { get; set; }
    public Guid PatientId { get; set; }
    public string PatientName { get; set; } = "";
    public string PatientUhid { get; set; } = "";
    public string PatientType { get; set; } = "OP";          // OP | IP
    public string Category { get; set; } = "";               // OP Consultation | IP Consultation | Services | Laboratory | Radiology | Pharmacy
    public decimal BilledAmount { get; set; }                // collected amount that falls in this category
    public decimal RecipientPercent { get; set; }
    public decimal RecipientAmount { get; set; }
    public decimal HospitalPercent { get; set; }
    public decimal HospitalAmount { get; set; }
    public Guid? SettlementId { get; set; }                  // null = pending

    public PayoutSettlement? Settlement { get; set; }
}

/// <summary>One settlement: all pending entries of one recipient settled together. Never edited afterwards.</summary>
public class PayoutSettlement : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string SettlementNumber { get; set; } = "";
    public string RecipientType { get; set; } = "Doctor";
    public Guid RecipientId { get; set; }
    public string RecipientName { get; set; } = "";
    public string PaymentMode { get; set; } = "";
    public string Remarks { get; set; } = "";
    public decimal Amount { get; set; }
    public decimal BilledAmount { get; set; }
    public decimal HospitalAmount { get; set; }
    public int EntryCount { get; set; }
    public DateTime SettledAtUtc { get; set; }
    public Guid? SettledByUserId { get; set; }
    public string SettledByName { get; set; } = "";
}

/// <summary>Marks a collection event as already turned into entries, so syncing never counts it twice.</summary>
public class PayoutCollectionMark : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public Guid RefId { get; set; }
}
