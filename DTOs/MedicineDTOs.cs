using System;

namespace HMS.Application.DTOs;

public class CreateMedicineRequest
{
    public string? MedicineCode { get; set; }
    public string Name { get; set; }
    public string? GenericName { get; set; }
    public string? Form { get; set; }
    public string? Unit { get; set; }
    public string? Manufacturer { get; set; }
    public decimal UnitPrice { get; set; }
    public int ReorderLevel { get; set; }
    public int StockQuantity { get; set; }
    public string? BatchNumber { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    public string? DrugSchedule { get; set; }
    public Guid? MajorCategoryId { get; set; }
    public Guid? MinorCategoryId { get; set; }
    public Guid? ManufacturerId { get; set; }
    public string? StorageFloor { get; set; }
    public string? StorageRack { get; set; }
    public string? StorageBox { get; set; }
}

public class UpdateMedicineRequest
{
    public string Name { get; set; }
    public string? GenericName { get; set; }
    public string? Form { get; set; }
    public string? Unit { get; set; }
    public string? Manufacturer { get; set; }
    public decimal UnitPrice { get; set; }
    public int ReorderLevel { get; set; }
    public int StockQuantity { get; set; }
    public string? BatchNumber { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    public string? DrugSchedule { get; set; }
    public bool IsActive { get; set; }
    public Guid? MajorCategoryId { get; set; }
    public Guid? MinorCategoryId { get; set; }
    public Guid? ManufacturerId { get; set; }
    public string? StorageFloor { get; set; }
    public string? StorageRack { get; set; }
    public string? StorageBox { get; set; }
}

public class StockAdjustmentRequest
{
    public int QuantityDelta { get; set; }
    public string Reason { get; set; }
    public string? BatchNumber { get; set; }
    public DateOnly? ExpiryDate { get; set; }
}

public class MedicineDto
{
    public Guid Id { get; set; }
    public Guid HospitalId { get; set; }
    public string MedicineCode { get; set; }
    public string Name { get; set; }
    public string? GenericName { get; set; }
    public string Form { get; set; }
    public string Unit { get; set; }
    public string? Manufacturer { get; set; }
    public decimal UnitPrice { get; set; }
    public int ReorderLevel { get; set; }
    public int StockQuantity { get; set; }
    public string? BatchNumber { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    public string DrugSchedule { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public Guid? MajorCategoryId { get; set; }
    public Guid? MinorCategoryId { get; set; }
    public Guid? ManufacturerId { get; set; }
    public string? StorageFloor { get; set; }
    public string? StorageRack { get; set; }
    public string? StorageBox { get; set; }
    public string? MajorCategoryName { get; set; }
    public string? MinorCategoryName { get; set; }
    public string StorageLabel { get; set; } = "";
}
