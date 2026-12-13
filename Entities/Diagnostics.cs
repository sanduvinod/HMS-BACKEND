using System;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class DiagnosticCatalogTest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? HospitalId { get; set; }
    public Guid? BaseTestId { get; set; }
    public string Department { get; set; } = "Laboratory";
    public string? Category { get; set; }
    public string Name { get; set; } = string.Empty;
    public string NameKey { get; set; } = string.Empty;
    public string? Method { get; set; }
    public string? Sample { get; set; }
    public string? Schedule { get; set; }
    public string? ReportingTime { get; set; }
    public string ParametersJson { get; set; } = "[]";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>An outside laboratory or imaging centre the hospital sends tests to, registered once and picked again later.</summary>
public class ExternalProvider : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string Department { get; set; } = "Laboratory";
    public string Name { get; set; } = string.Empty;
    public string NameKey { get; set; } = string.Empty;
    public string? ContactPerson { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public bool IsActive { get; set; } = true;

    public Hospital Hospital { get; set; } = null!;
}

public class DiagnosticOrder : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public string Department { get; set; } = "Laboratory";
    public Guid PatientId { get; set; }
    public string PatientName { get; set; } = string.Empty;
    public string TestName { get; set; } = string.Empty;
    public Guid? CatalogTestId { get; set; }
    public string Source { get; set; } = string.Empty;
    public Guid? InvoiceId { get; set; }
    public Guid? AdmissionId { get; set; }
    public string? DoctorName { get; set; }
    /// <summary>Set when a doctor ordered this from the doctor workspace.</summary>
    public Guid? DoctorId { get; set; }
    public Guid? ConsultationId { get; set; }
    public Guid? OrderBatchId { get; set; }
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
    public string ResultsJson { get; set; } = "[]";
    public string? Findings { get; set; }
    public string? Impression { get; set; }
    public string? ReleasedBy { get; set; }
    public DateTime? ReleasedAtUtc { get; set; }
    public string? VerifiedBy { get; set; }
    public string? VerifiedByTitle { get; set; }
    public string? History { get; set; }
    /// <summary>Set once, by the bulk Invoice action, when the completed report has been generated for printing. Null = not issued.</summary>
    public DateTime? ReportIssuedAtUtc { get; set; }
    public string? ReportIssuedBy { get; set; }

    public Hospital Hospital { get; set; } = null!;
}
