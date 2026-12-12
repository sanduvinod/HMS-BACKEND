using System;

namespace HMS.Application.DTOs;

public class DiscountAuthorityDto
{
    public Guid Id { get; set; }
    public string Name { get; set; }
    public string? Email { get; set; }
    public decimal Percentage { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; }
}

public class SaveDiscountAuthorityRequest
{
    public string Name { get; set; }
    public string? Email { get; set; }
    public decimal Percentage { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}
