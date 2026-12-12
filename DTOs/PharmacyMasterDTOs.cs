using System;
using System.Collections.Generic;

namespace HMS.Application.DTOs;

public class PharmacyMasterQuery
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public string? Search { get; set; }
    public string? Level { get; set; }
    public Guid? ParentId { get; set; }
    public bool? Active { get; set; }
}

public class PharmacyMasterPage<T>
{
    public List<T> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int TotalAll { get; set; }
    public int ActiveCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}

public class MedicineCategoryDto
{
    public Guid Id { get; set; }
    public string Name { get; set; }
    public Guid? ParentCategoryId { get; set; }
    public string? ParentName { get; set; }
    public string Level { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public int MinorCount { get; set; }
    public int MedicineCount { get; set; }
}

public class MedicineCategoryRequest
{
    public string Name { get; set; }
    public Guid? ParentCategoryId { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

public class PharmacyManufacturerDto
{
    public Guid Id { get; set; }
    public string Name { get; set; }
    public string? ContactPerson { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public bool IsActive { get; set; }
    public int MedicineCount { get; set; }
}

public class PharmacyManufacturerRequest
{
    public string Name { get; set; }
    public string? ContactPerson { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public bool IsActive { get; set; } = true;
}

public class PharmacySupplierDto
{
    public Guid Id { get; set; }
    public string Name { get; set; }
    public string? ContactPerson { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? GstNumber { get; set; }
    public string? DrugLicenceNumber { get; set; }
    public bool IsActive { get; set; }
}

public class PharmacySupplierRequest
{
    public string Name { get; set; }
    public string? ContactPerson { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? GstNumber { get; set; }
    public string? DrugLicenceNumber { get; set; }
    public bool IsActive { get; set; } = true;
}

public class LookupOptionDto
{
    public Guid Id { get; set; }
    public string Name { get; set; }
    public string? Detail { get; set; }
}

public class MedicineQuery
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public string? Search { get; set; }
    public Guid? MajorCategoryId { get; set; }
    public Guid? MinorCategoryId { get; set; }
    public Guid? ManufacturerId { get; set; }
    public string? Form { get; set; }
    public bool? Active { get; set; }
}

public class MedicinePageDto
{
    public List<MedicineDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int TotalAll { get; set; }
    public int ActiveCount { get; set; }
    public int NoLocation { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}
