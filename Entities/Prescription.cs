using System;
using System.Collections.Generic;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class Prescription : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string PrescriptionNumber { get; set; }
    public Guid? AdmissionId { get; set; }
    public Guid? ConsultationId { get; set; }
    public Guid PatientId { get; set; }
    public string PatientName { get; set; }
    public Guid? DoctorId { get; set; }
    public string DoctorName { get; set; }
    public DateOnly PrescriptionDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public decimal TotalAmount { get; set; }
    public bool AmountReceived { get; set; }
    public bool IsExternalPharmacy { get; set; }
    public string Status { get; set; }

    public Hospital Hospital { get; set; } = null!;
    public ICollection<PrescriptionItem> Items { get; set; } = new List<PrescriptionItem>();
}

public class PrescriptionItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PrescriptionId { get; set; }
    public string MedicineName { get; set; }
    public string Dose { get; set; }
    public string Form { get; set; }
    public string Route { get; set; }
    public string Frequency { get; set; }
    public string Duration { get; set; }
    public int Quantity { get; set; }
    public int DispensedQuantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal { get; set; }
    public string? BatchNumber { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    public string? Instructions { get; set; }

    public Prescription Prescription { get; set; } = null!;
}
