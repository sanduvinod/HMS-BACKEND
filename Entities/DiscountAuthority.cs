using System;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class DiscountAuthority : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string Name { get; set; }
    public string? Email { get; set; }
    public decimal Percentage { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}
