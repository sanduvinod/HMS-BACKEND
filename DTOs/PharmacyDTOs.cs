using System;
using System.Collections.Generic;

namespace HMS.Application.DTOs;

public class MedicineBatchDto
{
    public Guid Id { get; set; }
    public Guid MedicineId { get; set; }
    public string MedicineName { get; set; }
    public string Form { get; set; }
    public string Unit { get; set; }
    public int ReorderLevel { get; set; }
    public string BatchNumber { get; set; }
    public DateOnly ExpiryDate { get; set; }
    public int Quantity { get; set; }
    public int ReceivedQuantity { get; set; }
    public decimal Rate { get; set; }
    public string Category { get; set; }
    public string? Supplier { get; set; }
    public DateTime ReceivedAtUtc { get; set; }
}

public class ReceiveBatchRequest
{
    public Guid MedicineId { get; set; }
    public Guid? SupplierId { get; set; }
    public string? InvoiceReference { get; set; }
    public string BatchNumber { get; set; }
    public DateOnly ExpiryDate { get; set; }
    public int Quantity { get; set; }
    public decimal Rate { get; set; }
    public string? Category { get; set; }
    public string? Supplier { get; set; }
}

public class StockQuery
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public string? Search { get; set; }
    public string? Status { get; set; }
    public Guid? MedicineId { get; set; }
    public string? SortBy { get; set; }
}

public class StockBatchDto : MedicineBatchDto
{
    public string MedicineCode { get; set; }
    public string? GenericName { get; set; }
    public string? Manufacturer { get; set; }
    public string? MajorCategoryName { get; set; }
    public string? MinorCategoryName { get; set; }
    public string StorageLabel { get; set; } = "";
    public string Status { get; set; }
    public string? InvoiceReference { get; set; }
}

public class StockPageDto
{
    public List<StockBatchDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int TotalAll { get; set; }
    public Dictionary<string, int> StatusCounts { get; set; } = new();
    public int Page { get; set; }
    public int PageSize { get; set; }
}

public class SaleLineRequest
{
    public Guid BatchId { get; set; }
    public int Quantity { get; set; }
}

public class CreatePharmacySaleRequest
{
    public Guid? PatientId { get; set; }
    public string? CustomerName { get; set; }
    public string? CustomerPhone { get; set; }
    public string? PrescriptionReference { get; set; }
    public List<SaleLineRequest> Lines { get; set; } = new();
    public decimal DiscountAmount { get; set; }
    public string? DiscountReason { get; set; }
    public string PaymentMode { get; set; }
    public string? PaymentReference { get; set; }
    public string SaleType { get; set; } = "Walk-in";
    public Guid? AdmissionId { get; set; }
    /// <summary>The doctor's prescription this sale dispenses.</summary>
    public Guid? PrescriptionId { get; set; }
}

public class PharmacySaleLineDto
{
    public Guid Id { get; set; }
    public Guid BatchId { get; set; }
    public Guid MedicineId { get; set; }
    public string MedicineName { get; set; }
    public string Form { get; set; }
    public string Unit { get; set; }
    public string BatchNumber { get; set; }
    public DateOnly ExpiryDate { get; set; }
    public decimal Rate { get; set; }
    public int Quantity { get; set; }
    public int ReturnedQuantity { get; set; }
}

public class PharmacyReturnDto
{
    public Guid Id { get; set; }
    public Guid SaleLineId { get; set; }
    public string Name { get; set; }
    public int Quantity { get; set; }
    public string Reason { get; set; }
    public DateTime ReturnedAtUtc { get; set; }
}

public class PharmacySaleDto
{
    public Guid Id { get; set; }
    public string SaleNumber { get; set; }
    public Guid? PatientId { get; set; }
    public string PatientName { get; set; }
    public string? CustomerPhone { get; set; }
    public string PrescriptionReference { get; set; }
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public string? DiscountReason { get; set; }
    public decimal Total { get; set; }
    public DateTime SoldAtUtc { get; set; }
    public string PaymentMode { get; set; }
    public string PaymentReference { get; set; }
    public string SaleType { get; set; }
    public Guid? AdmissionId { get; set; }
    public string? AdmissionNumber { get; set; }
    public List<PharmacySaleLineDto> Lines { get; set; } = new();
    public List<PharmacyReturnDto> Returns { get; set; } = new();
}

public class SalesQuery
{
    public string? Search { get; set; }
    public string? SaleType { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

public class SalesPageDto
{
    public List<PharmacySaleDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}

public class PharmacyDashboardDto
{
    public int SaleCount { get; set; }
    public decimal Revenue { get; set; }
    public decimal Discounts { get; set; }
    public int ItemsSold { get; set; }
    public int ReturnCount { get; set; }
    public decimal AverageBill { get; set; }
    public List<PharmacySaleTypeTotalDto> ByType { get; set; } = new();
    public Dictionary<string, int> ByPayment { get; set; } = new();
}

public class PharmacySaleTypeTotalDto
{
    public string SaleType { get; set; }
    public int Count { get; set; }
    public decimal Revenue { get; set; }
}

public class PharmacyReturnRequest
{
    public Guid SaleLineId { get; set; }
    public int Quantity { get; set; }
    public string Reason { get; set; }
}
