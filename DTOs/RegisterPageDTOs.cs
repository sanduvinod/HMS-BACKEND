using System;
using System.Collections.Generic;

namespace HMS.Application.DTOs;

public class RegisterQuery
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public string? Module { get; set; }
    public string? Search { get; set; }
    public string? Status { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public string? SortBy { get; set; }
    public string? SortOrder { get; set; }
}

public class RegisterRowDto : RegisterRecordDto
{
    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string Info { get; set; } = "";
    public string? DueDate { get; set; }
}

public class RegisterPageDto
{
    public List<RegisterRowDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int TotalAll { get; set; }
    public int PeriodCount { get; set; }
    public Dictionary<string, int> StatusCounts { get; set; } = new();
    public int TodayCount { get; set; }
    public int DueSoon { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}
