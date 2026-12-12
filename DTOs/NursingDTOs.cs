using System;
using System.Collections.Generic;

namespace HMS.Application.DTOs;

public class NursingEntryDto
{
    public Guid Id { get; set; }
    public Guid AdmissionId { get; set; }
    public Guid NurseEmployeeId { get; set; }
    public string NurseName { get; set; }
    public string Kind { get; set; }
    public string Text { get; set; }
    public DateTime RecordedAtUtc { get; set; }
}

public class CreateNursingEntryRequest
{
    public Guid AdmissionId { get; set; }
    public Guid NurseEmployeeId { get; set; }
    public string Kind { get; set; }
    public string Text { get; set; }
}

public class CareTaskDto
{
    public Guid Id { get; set; }
    public Guid AdmissionId { get; set; }
    public string Name { get; set; }
    public Guid AssigneeEmployeeId { get; set; }
    public string AssigneeName { get; set; }
    public string Priority { get; set; }
    public DateTime? DueAtUtc { get; set; }
    public bool Done { get; set; }
}

public class CreateCareTaskRequest
{
    public Guid AdmissionId { get; set; }
    public string Name { get; set; }
    public Guid AssigneeEmployeeId { get; set; }
    public string Priority { get; set; }
    public DateTime? DueAtUtc { get; set; }
}

public class CompleteCareTaskRequest
{
    public Guid NurseEmployeeId { get; set; }
}

public class NurseAssignmentDto
{
    public Guid AdmissionId { get; set; }
    public Guid NurseEmployeeId { get; set; }
    public string NurseName { get; set; }
}

public class AssignNurseRequest
{
    public Guid NurseEmployeeId { get; set; }
}

public class IndentDto
{
    public Guid Id { get; set; }
    public string IndentNumber { get; set; }
    public Guid AdmissionId { get; set; }
    public string PatientName { get; set; }
    public string BedNumber { get; set; }
    public string NurseName { get; set; }
    public string Department { get; set; }
    public string Item { get; set; }
    public int Quantity { get; set; }
    public string Priority { get; set; }
    public string Reference { get; set; }
    public string? Note { get; set; }
    public string Status { get; set; }
    public List<string> History { get; set; } = new();
}

public class CreateIndentRequest
{
    public Guid AdmissionId { get; set; }
    public string NurseName { get; set; }
    public string Department { get; set; }
    public string Item { get; set; }
    public int Quantity { get; set; }
    public string Priority { get; set; }
    public string Reference { get; set; }
    public string? Note { get; set; }
}

public class IndentTransitionRequest
{
    public string Status { get; set; }
    public string? Note { get; set; }
}

public class NursingEntryQuery
{
    public Guid? AdmissionId { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}

public class NursingEntryPageDto
{
    public List<NursingEntryDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}

public class CareTaskQuery
{
    public Guid? AdmissionId { get; set; }
    public bool? Done { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}

public class CareTaskPageDto
{
    public List<CareTaskDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int OpenCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}
