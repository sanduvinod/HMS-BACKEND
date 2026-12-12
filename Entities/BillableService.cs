using System;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class BillableService : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string Name { get; set; }
    public string Category { get; set; }
    public decimal Price { get; set; }
    public bool IsActive { get; set; }
    public bool IsRegistrationFee { get; set; }
}
