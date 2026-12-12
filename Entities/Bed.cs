using System;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class Bed : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public Guid WardId { get; set; }
    public Guid? RoomId { get; set; }
    public string BedNumber { get; set; }
    public string? RoomNumber { get; set; }
    public decimal DailyRate { get; set; }
    public decimal CleaningCharge { get; set; }
    public string Status { get; set; }
    public Guid? CurrentPatientId { get; set; }
    public int CurrentCleaningCycle { get; set; }

    public Hospital Hospital { get; set; } = null!;
    public Ward Ward { get; set; } = null!;
    public Room? Room { get; set; }
    public Patient? CurrentPatient { get; set; }
}
