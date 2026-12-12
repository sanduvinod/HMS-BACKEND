using System;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class Floor : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public bool ServesOutpatients { get; set; }
}

public class FloorDuty : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public Guid FloorId { get; set; }
    public string FloorName { get; set; } = string.Empty;
    public Guid NurseEmployeeId { get; set; }
    public string NurseName { get; set; } = string.Empty;
    public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;
    public string? StartedByName { get; set; }
    public string? ReceivedNotes { get; set; }
    public DateTime? EndedAtUtc { get; set; }
    public string? EndedByName { get; set; }
    public string? HandoverNotes { get; set; }
    public string? PendingTasks { get; set; }
    public Guid? HandedOverToDutyId { get; set; }
    public string? HandedOverToName { get; set; }
}
