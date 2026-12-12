using System;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class AdmissionBedStay : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public Guid AdmissionId { get; set; }
    public Guid BedId { get; set; }
    public Guid? RoomId { get; set; }
    public string BedNumber { get; set; } = string.Empty;
    public string? WardName { get; set; }
    public string? RoomLabel { get; set; }
    public decimal DailyRate { get; set; }
    public DateTime FromUtc { get; set; }
    public DateTime? ToUtc { get; set; }

    public Admission Admission { get; set; } = null!;
}
