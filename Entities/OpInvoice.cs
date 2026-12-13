using System;
using System.Collections.Generic;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class OpInvoice : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string InvoiceNumber { get; set; }
    public Guid PatientId { get; set; }
    public string PatientName { get; set; }
    public string DoctorName { get; set; }
    /// <summary>The consulting doctor, matched from the chosen name when the bill is made. Null when the name matches no single doctor.</summary>
    public Guid? DoctorId { get; set; }
    public DateTime InvoiceDate { get; set; } = DateTime.UtcNow;
    public decimal GrossSubtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal NetTotal { get; set; }
    public uint Version { get; set; }
    public decimal TotalPaid { get; set; }
    public decimal BalanceDue { get; set; }
    public string PaymentStatus { get; set; }
    public string PaymentMode { get; set; }
    public string? PaymentReference { get; set; }
    public string? DiscountReason { get; set; }
    public Guid? DiscountAuthorityId { get; set; }
    public string? DiscountAuthorityName { get; set; }
    public decimal? DiscountPercent { get; set; }
    /// <summary>Money collected at booking beyond this bill's total: held for the patient, to be adjusted or refunded.</summary>
    public decimal AdvanceHeld { get; set; }
    /// <summary>Set once, by the bulk Invoice action, when this bill's invoice has been generated for printing. Null = not issued.</summary>
    public DateTime? ReportIssuedAtUtc { get; set; }
    public string? ReportIssuedBy { get; set; }

    public Hospital Hospital { get; set; } = null!;
    public ICollection<OpInvoiceLine> Lines { get; set; } = new List<OpInvoiceLine>();
    public ICollection<OpInvoicePayment> Payments { get; set; } = new List<OpInvoicePayment>();
}

public class OpInvoicePayment : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public Guid InvoiceId { get; set; }
    public string ReceiptNumber { get; set; }
    public DateOnly PaymentDate { get; set; }
    public decimal Amount { get; set; }
    public string PaymentMode { get; set; }
    public string? PaymentReference { get; set; }

    public OpInvoice Invoice { get; set; } = null!;
}

public class OpInvoiceLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid InvoiceId { get; set; }
    public Guid? ServiceId { get; set; }
    public string Category { get; set; }
    public string ItemName { get; set; }
    public decimal Price { get; set; }
    public int Quantity { get; set; }
    public decimal LineTotal { get; set; }
    public bool IsPaid { get; set; }

    public OpInvoice Invoice { get; set; } = null!;
}
