using System;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class NursingEntry : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public Guid AdmissionId { get; set; }
    public Guid NurseEmployeeId { get; set; }
    public string NurseName { get; set; }
    public Guid? RecordedByUserId { get; set; }
    public string Kind { get; set; }
    public string Text { get; set; }
    public DateTime RecordedAtUtc { get; set; } = DateTime.UtcNow;
}

public class CareTask : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public Guid AdmissionId { get; set; }
    public string Name { get; set; }
    public Guid AssigneeEmployeeId { get; set; }
    public string AssigneeName { get; set; }
    public string Priority { get; set; }
    public DateTime? DueAtUtc { get; set; }
    public bool Done { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public Guid? CompletedByUserId { get; set; }
}

public class NurseAssignment : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public Guid AdmissionId { get; set; }
    public Guid NurseEmployeeId { get; set; }
    public string NurseName { get; set; }
}

public class Indent : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string IndentNumber { get; set; }
    public Guid AdmissionId { get; set; }
    public string NurseName { get; set; }
    public Guid? RequestedByUserId { get; set; }
    public string Department { get; set; }
    public string Item { get; set; }
    public int Quantity { get; set; }
    public string Priority { get; set; }
    public string Reference { get; set; }
    public string? Note { get; set; }
    public string Status { get; set; }
    public string? History { get; set; }
}
