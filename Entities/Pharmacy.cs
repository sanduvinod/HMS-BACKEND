using System;
using System.Collections.Generic;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class MedicineBatch : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public Guid MedicineId { get; set; }
    public string BatchNumber { get; set; }
    public DateOnly ExpiryDate { get; set; }
    public int ReceivedQuantity { get; set; }
    public int Quantity { get; set; }
    public decimal Rate { get; set; }
    public string Category { get; set; }
    public string? Supplier { get; set; }
    public Guid? SupplierId { get; set; }
    public string? InvoiceReference { get; set; }
    public DateTime ReceivedAtUtc { get; set; } = DateTime.UtcNow;

    public Medicine Medicine { get; set; } = null!;
}

public class PharmacySale : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string SaleNumber { get; set; }
    public Guid? PatientId { get; set; }
    public string PatientName { get; set; }
    public string? CustomerPhone { get; set; }
    public string PrescriptionReference { get; set; }
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public string? DiscountReason { get; set; }
    public decimal Total { get; set; }
    public DateTime SoldAtUtc { get; set; } = DateTime.UtcNow;
    public string PaymentMode { get; set; }
    public string PaymentReference { get; set; }
    public string SaleType { get; set; } = "Walk-in";
    public Guid? AdmissionId { get; set; }
    /// <summary>Set once, by the bulk Invoice action, when this sale's invoice has been generated for printing. Null = not issued.</summary>
    public DateTime? ReportIssuedAtUtc { get; set; }
    public string? ReportIssuedBy { get; set; }

    public ICollection<PharmacySaleLine> Lines { get; set; } = new List<PharmacySaleLine>();
    public ICollection<PharmacyReturn> Returns { get; set; } = new List<PharmacyReturn>();
}

public class PharmacySaleLine : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public Guid SaleId { get; set; }
    public Guid BatchId { get; set; }
    public string MedicineName { get; set; }
    public string BatchNumber { get; set; }
    public DateOnly ExpiryDate { get; set; }
    public decimal Rate { get; set; }
    public int Quantity { get; set; }
    public int ReturnedQuantity { get; set; }

    public PharmacySale Sale { get; set; } = null!;
    public MedicineBatch Batch { get; set; } = null!;
}

public class PharmacyReturn : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public Guid SaleId { get; set; }
    public Guid SaleLineId { get; set; }
    public int Quantity { get; set; }
    public string Reason { get; set; }
    public DateTime ReturnedAtUtc { get; set; } = DateTime.UtcNow;

    public PharmacySale Sale { get; set; } = null!;
    public PharmacySaleLine SaleLine { get; set; } = null!;
}
