using System;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class DoctorWeeklySchedule : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public Guid DoctorId { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public int MaxTokens { get; set; }
    public string? RoomNumber { get; set; }
    public bool IsActive { get; set; }

    public Doctor Doctor { get; set; } = null!;
}
