using System;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class AdmissionPayment : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public Guid AdmissionId { get; set; }
    public decimal Amount { get; set; }
    public string PaymentMode { get; set; }
    public string? TransactionReference { get; set; }
    public DateTime PaymentDate { get; set; } = DateTime.UtcNow;
    public string ReceiptNumber { get; set; }

    public Admission Admission { get; set; } = null!;
}
