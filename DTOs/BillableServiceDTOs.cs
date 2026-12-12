using System;

namespace HMS.Application.DTOs;

public class BillableServiceDto
{
    public Guid Id { get; set; }
    public string Name { get; set; }
    public string Category { get; set; }
    public decimal Price { get; set; }
    public bool IsActive { get; set; }
    public string? AddedBy { get; set; }
    public DateTime AddedOnUtc { get; set; }
    public bool IsRegistrationFee { get; set; }
}

public class RegistrationFeeDueDto
{
    public bool Due { get; set; }
    public Guid? ServiceId { get; set; }
    public string? Name { get; set; }
    public decimal Price { get; set; }
}

public class SaveBillableServiceRequest
{
    public string Name { get; set; }
    public string Category { get; set; }
    public decimal Price { get; set; }
    public bool IsActive { get; set; }
}
