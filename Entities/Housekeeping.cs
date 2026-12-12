using System;
using System.Collections.Generic;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class HousekeepingTask : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string TaskNumber { get; set; }
    public string Area { get; set; }
    public string Kind { get; set; }
    public string Priority { get; set; }
    public Guid? AssigneeEmployeeId { get; set; }
    public string AssigneeName { get; set; }
    public string Status { get; set; }
    public List<bool> Checks { get; set; } = new();
    public string? BeforePhotoKey { get; set; }
    public string? BeforePhotoName { get; set; }
    public string? AfterPhotoKey { get; set; }
    public string? AfterPhotoName { get; set; }
    public Guid? BedId { get; set; }
    public int? CleaningCycle { get; set; }
    public string? History { get; set; }
    public Guid? ReviewedByUserId { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
}
