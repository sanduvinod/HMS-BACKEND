using System;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class Medicine : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string MedicineCode { get; set; }
    public string Name { get; set; }
    public string? GenericName { get; set; }
    public string Form { get; set; }
    public string Unit { get; set; }
    public string? Manufacturer { get; set; }
    public decimal UnitPrice { get; set; }
    public int StockQuantity { get; set; }
    public string? BatchNumber { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    public string DrugSchedule { get; set; }
    public int ReorderLevel { get; set; }
    public bool IsActive { get; set; }
    public Guid? MajorCategoryId { get; set; }
    public Guid? MinorCategoryId { get; set; }
    public Guid? ManufacturerId { get; set; }
    public string? StorageFloor { get; set; }
    public string? StorageRack { get; set; }
    public string? StorageBox { get; set; }

    public Hospital Hospital { get; set; } = null!;
}
