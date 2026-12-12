using System;
using System.Collections.Generic;

namespace HMS.Application.DTOs;

public class DoctorAssignmentDto
{
    public Guid Id { get; set; }
    public Guid PatientId { get; set; }
    public string PatientName { get; set; } = "";
    public string PatientUhid { get; set; } = "";
    public Guid DoctorId { get; set; }
    public string DoctorName { get; set; } = "";
    public string Specialization { get; set; } = "";
    public string CareType { get; set; } = "";
    public string Source { get; set; } = "";
    public string? Reason { get; set; }
    public DateTime AssignedAtUtc { get; set; }
    public string AssignedBy { get; set; } = "";
    public DateTime? EndedAtUtc { get; set; }
    public string? EndedBy { get; set; }
    public string? EndReason { get; set; }
    public bool IsActive { get; set; }
}

public class DoctorAssignmentQuery
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public Guid? PatientId { get; set; }
    public Guid? DoctorId { get; set; }
    /// <summary>OP or IP.</summary>
    public string? CareType { get; set; }
    /// <summary>True (default) lists only current assignments; false lists the full history.</summary>
    public bool ActiveOnly { get; set; } = true;
}

public class DoctorAssignmentPageDto
{
    public List<DoctorAssignmentDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}

public class AssignDoctorRequest
{
    public Guid PatientId { get; set; }
    public Guid DoctorId { get; set; }
    /// <summary>OP or IP.</summary>
    public string CareType { get; set; } = "OP";
    public string? Reason { get; set; }
}

public class ReassignDoctorRequest
{
    public Guid PatientId { get; set; }
    public Guid ToDoctorId { get; set; }
    /// <summary>OP or IP.</summary>
    public string CareType { get; set; } = "OP";
    /// <summary>Doctor to take the patient from. Left out, every current doctor for that care type is replaced.</summary>
    public Guid? FromDoctorId { get; set; }
    public string? Reason { get; set; }
}

public class EndDoctorAssignmentRequest
{
    public string? Reason { get; set; }
}
