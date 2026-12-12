using System;
using System.Collections.Generic;

namespace HMS.Application.DTOs;

public class IndentQuery
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public string? Department { get; set; }
    public string? Search { get; set; }
    public string? Status { get; set; }
    public string? Priority { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public string? SortBy { get; set; }
    public string? SortOrder { get; set; }
}

public class IndentPageDto
{
    public List<IndentDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int TotalAll { get; set; }
    public int PeriodCount { get; set; }
    public Dictionary<string, int> StatusCounts { get; set; } = new();
    public int UrgentOpen { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}
