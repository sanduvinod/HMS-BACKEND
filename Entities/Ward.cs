using System;
using System.Collections.Generic;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class Ward : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string WardCode { get; set; }
    public string Name { get; set; }
    public string Floor { get; set; }
    public string GenderType { get; set; }
    public bool IsActive { get; set; }

    public Hospital Hospital { get; set; } = null!;
    public ICollection<Bed> Beds { get; set; } = new List<Bed>();
}
