using System;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class AdmissionCharge : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public Guid AdmissionId { get; set; }
    public string Category { get; set; }
    public string Description { get; set; }
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public decimal TotalPrice { get; set; }
    public DateOnly ChargeDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public Guid? DoctorId { get; set; }
    public string? DoctorName { get; set; }

    public bool IsAuto { get; set; }

    public Admission Admission { get; set; } = null!;
}
