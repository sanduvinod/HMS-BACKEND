using System;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class MedicineCategory : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string Name { get; set; }
    public Guid? ParentCategoryId { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

public class PharmacyManufacturer : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string Name { get; set; }
    public string? ContactPerson { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public bool IsActive { get; set; } = true;
}

public class PharmacySupplier : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string Name { get; set; }
    public string? ContactPerson { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? GstNumber { get; set; }
    public string? DrugLicenceNumber { get; set; }
    public bool IsActive { get; set; } = true;
}
