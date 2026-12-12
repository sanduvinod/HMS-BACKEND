using System;
using System.Collections.Generic;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class Room : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string RoomNumber { get; set; }
    public string FloorNumber { get; set; }
    public string RoomType { get; set; }
    public bool IsAc { get; set; }
    public string PricingTier { get; set; }
    public decimal DailyRate { get; set; }
    public Guid? AssignedDoctorId { get; set; }
    public int TotalBeds { get; set; }
    public bool IsActive { get; set; }

    public Hospital Hospital { get; set; } = null!;
    public Doctor? AssignedDoctor { get; set; }
    public ICollection<Bed> Beds { get; set; } = new List<Bed>();
}
