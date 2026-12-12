using System;
using System.Collections.Generic;

namespace HMS.Application.DTOs;

public class MembershipQuery
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public string? Search { get; set; }
    public string? Status { get; set; }
    public Guid? PlanId { get; set; }
    public Guid? PatientId { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public string? SortBy { get; set; }
    public string? SortOrder { get; set; }
}

public class MembershipPageDto
{
    public List<PatientMembershipDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int TotalAll { get; set; }
    public int PeriodCount { get; set; }
    public Dictionary<string, int> StatusCounts { get; set; } = new();
    public int ExpiringSoon { get; set; }
    public decimal Revenue { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}

public class MembershipPlanQuery
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public string? Search { get; set; }
    public string? Status { get; set; }
    public string? SortBy { get; set; }
    public string? SortOrder { get; set; }
}

public class MembershipPlanPageDto
{
    public List<MembershipPlanDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int TotalAll { get; set; }
    public int ActiveCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}
