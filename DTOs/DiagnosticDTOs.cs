using System;
using System.Collections.Generic;

namespace HMS.Application.DTOs;

public class DiagnosticParamDto
{
    public string Name { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public string Type { get; set; } = "number";
    public decimal? Low { get; set; }
    public decimal? High { get; set; }
    public decimal? LowF { get; set; }
    public decimal? HighF { get; set; }
    public string? Normal { get; set; }
    public string? RangeText { get; set; }
    public string? Group { get; set; }
    public List<string>? Options { get; set; }
}

public class CatalogTestDto
{
    public Guid Id { get; set; }
    public string Department { get; set; } = "Laboratory";
    public string Name { get; set; } = string.Empty;
    public string? Category { get; set; }
    public string? Method { get; set; }
    public string? Sample { get; set; }
    public string? Schedule { get; set; }
    public string? ReportingTime { get; set; }
    public List<DiagnosticParamDto> Parameters { get; set; } = new();
    public bool IsActive { get; set; } = true;
    public string Source { get; set; } = "Default";
}

public class CatalogQuery
{
    public string? Department { get; set; }
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}

public class CatalogPageDto
{
    public List<CatalogTestDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int LabCount { get; set; }
    public int RadiologyCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}

public class DiagnosticResultLine
{
    public string Name { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Range { get; set; } = string.Empty;
    public string Flag { get; set; } = string.Empty;
    public string? Group { get; set; }
    public List<string>? Options { get; set; }
}

public class DiagnosticOrderDto
{
    public Guid Id { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public Guid PatientId { get; set; }
    public string PatientName { get; set; } = string.Empty;
    public string Uhid { get; set; } = string.Empty;
    public string? Gender { get; set; }
    public int? AgeYears { get; set; }
    public string? AgeText { get; set; }
    public string? Mobile { get; set; }
    public string TestName { get; set; } = string.Empty;
    public string? Category { get; set; }
    public string Source { get; set; } = string.Empty;
    public string? BillNumber { get; set; }
    public string? AdmissionNumber { get; set; }
    public string? Bed { get; set; }
    public string? Sponsor { get; set; }
    public string? DoctorName { get; set; }
    public string Priority { get; set; } = "Routine";
    public string Status { get; set; } = "Ordered";
    public string? BoxNumber { get; set; }
    public DateTime? SampleCollectedAtUtc { get; set; }
    public string? CollectedBy { get; set; }
    public string? ExternalLabName { get; set; }
    public DateTime? ExternalSentAtUtc { get; set; }
    public DateOnly? ExternalExpectedOn { get; set; }
    public string? ExternalNote { get; set; }
    public DateTime? ExternalReceivedAtUtc { get; set; }
    public string? Method { get; set; }
    public string? Sample { get; set; }
    public List<DiagnosticResultLine> Results { get; set; } = new();
    public bool FreeForm { get; set; }
    public string? Findings { get; set; }
    public string? Impression { get; set; }
    public string? PreparedBy { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public string? VerifiedBy { get; set; }
    public string? VerifiedByTitle { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public List<string> History { get; set; } = new();
    public bool PaymentPending { get; set; }
}

public class DiagnosticOrderQuery
{
    public string? Department { get; set; }
    public string? Status { get; set; }
    public string? Search { get; set; }
    public string? Priority { get; set; }
    public string? Tab { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

public class DiagnosticOrderPageDto
{
    public List<DiagnosticOrderDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public Dictionary<string, int> StatusCounts { get; set; } = new();
    public int UrgentOpen { get; set; }
    public int CompletedToday { get; set; }
    public int ExternalAwaited { get; set; }
    public int ExternalReceived { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}

public class SaveDiagnosticResultsRequest
{
    public List<DiagnosticResultLine>? Results { get; set; }
    public string? Findings { get; set; }
    public string? Impression { get; set; }
}

public class DiagnosticTransitionRequest
{
    public string To { get; set; } = string.Empty;
    public string? BoxNumber { get; set; }
    public string? ExternalLabName { get; set; }
    public DateOnly? ExternalExpectedOn { get; set; }
    public string? Note { get; set; }
    public string? Reason { get; set; }
    public SaveDiagnosticResultsRequest? Report { get; set; }
    public string? VerifiedBy { get; set; }
    public string? VerifiedByTitle { get; set; }
}
