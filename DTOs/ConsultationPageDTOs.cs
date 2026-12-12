using System;
using System.Collections.Generic;

namespace HMS.Application.DTOs;

/// <summary>Search, filters, date range, sorting and paging for the doctor workspace records list.</summary>
public class ConsultationQuery
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public string? Search { get; set; }
    /// <summary>Consultation or Discharge summary.</summary>
    public string? Kind { get; set; }
    /// <summary>Draft or Finalized.</summary>
    public string? Status { get; set; }
    public Guid? DoctorId { get; set; }
    public Guid? PatientId { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    /// <summary>patient, kind, doctor, status or date (default).</summary>
    public string? SortBy { get; set; }
    public string? SortOrder { get; set; }
}

public class ConsultationPageDto
{
    public List<ConsultationDto> Items { get; set; } = new();
    /// <summary>Rows matching the search and every filter.</summary>
    public int TotalCount { get; set; }
    /// <summary>Every record of the hospital, whatever the filters.</summary>
    public int TotalAll { get; set; }
    /// <summary>Records inside the chosen period (not narrowed by search or the other filters).</summary>
    public int PeriodCount { get; set; }
    /// <summary>Draft / Finalized counts for the period.</summary>
    public Dictionary<string, int> StatusCounts { get; set; } = new();
    /// <summary>Consultation / Discharge summary counts for the period.</summary>
    public Dictionary<string, int> KindCounts { get; set; } = new();
    public int Page { get; set; }
    public int PageSize { get; set; }
}
