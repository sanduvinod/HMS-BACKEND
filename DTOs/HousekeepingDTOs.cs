using System;
using System.Collections.Generic;

namespace HMS.Application.DTOs;

public class HousekeepingPhotoDto
{
    public string Name { get; set; }
    public string ContentType { get; set; }
}

public class HousekeepingTaskDto
{
    public Guid Id { get; set; }
    public string TaskNumber { get; set; }
    public string Area { get; set; }
    public string Kind { get; set; }
    public string Priority { get; set; }
    public Guid? AssigneeEmployeeId { get; set; }
    public string AssigneeName { get; set; }
    public string Status { get; set; }
    public List<string> Checklist { get; set; } = new();
    public List<bool> Checks { get; set; } = new();
    public HousekeepingPhotoDto? Before { get; set; }
    public HousekeepingPhotoDto? After { get; set; }
    public Guid? BedId { get; set; }
    public string? BedNumber { get; set; }
    public int? CleaningCycle { get; set; }
    public List<string> History { get; set; } = new();
    public DateTime CreatedAtUtc { get; set; }
}

public class HousekeepingTaskQuery
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public string? Search { get; set; }
    public string? Status { get; set; }
    public string? Priority { get; set; }
    public string? Kind { get; set; }
    public Guid? AssigneeId { get; set; }
    public string? SortBy { get; set; }
    public string? SortOrder { get; set; }
}

public class HousekeepingPageDto
{
    public List<HousekeepingTaskDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int TotalAll { get; set; }
    public Dictionary<string, int> StatusCounts { get; set; } = new();
    public int HighPending { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}

public class CreateHousekeepingTaskRequest
{
    public string Area { get; set; }
    public string Kind { get; set; }
    public string Priority { get; set; }
    public Guid? AssigneeEmployeeId { get; set; }
}

public class AssignHousekeepingTaskRequest
{
    public Guid? AssigneeEmployeeId { get; set; }
}

public class UpdateHousekeepingChecksRequest
{
    public List<bool> Checks { get; set; } = new();
}

public class ReviewHousekeepingTaskRequest
{
    public bool Approved { get; set; }
    public string Note { get; set; }
}

public sealed record HousekeepingPhotoContent(System.IO.Stream Content, string ContentType, string FileName);

public class HousekeepingStaffDto
{
    public Guid Id { get; set; }
    public string EmployeeCode { get; set; }
    public string Name { get; set; }
}
