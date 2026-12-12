using System;
using System.Collections.Generic;

namespace HMS.Application.DTOs;

public class OperationsPageDto<T>
{
    public List<T> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}

public class OperationsPaymentDto
{
    public Guid Id { get; set; }
    public DateOnly PaymentDate { get; set; }
    public decimal Amount { get; set; }
    public string Mode { get; set; }
    public string Reference { get; set; }
}

public class RecordOperationsPaymentRequest
{
    public DateOnly PaymentDate { get; set; }
    public decimal Amount { get; set; }
    public string Mode { get; set; }
    public string? Reference { get; set; }
}

public class DoctorEarningDto
{
    public Guid Id { get; set; }
    public string EarningNumber { get; set; }
    public string SourceNumber { get; set; }
    public string SourceType { get; set; }
    public Guid DoctorId { get; set; }
    public string DoctorName { get; set; }
    public DateOnly EntitledOn { get; set; }
    public decimal Total { get; set; }
    public string Breakdown { get; set; }
    public List<OperationsPaymentDto> Payments { get; set; } = new();
}

public class CreateDoctorEarningRequest
{
    public string SourceNumber { get; set; }
    public Guid DoctorId { get; set; }
}

public class WorkTaskDto
{
    public Guid Id { get; set; }
    public string TaskNumber { get; set; }
    public string Title { get; set; }
    public Guid EmployeeId { get; set; }
    public string EmployeeName { get; set; }
    public string Floor { get; set; }
    public DateOnly DueDate { get; set; }
    public string Priority { get; set; }
    public string Status { get; set; }
    public string Note { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public List<string> History { get; set; } = new();
}

public class CreateWorkTaskRequest
{
    public string Title { get; set; }
    public Guid EmployeeId { get; set; }
    public string? Floor { get; set; }
    public DateOnly DueDate { get; set; }
    public string Priority { get; set; }
    public string? Note { get; set; }
}

public class WorkTaskStatusRequest
{
    public string Status { get; set; }
    public string? Note { get; set; }
}

public class WorkTaskScopeDto
{
    public bool CanManage { get; set; }
    public Guid? OwnEmployeeId { get; set; }
}

public class RegisterRecordDto
{
    public Guid Id { get; set; }
    public string RecordNumber { get; set; }
    public string Module { get; set; }
    public Dictionary<string, string> Fields { get; set; } = new();
    public string Status { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public List<string> History { get; set; } = new();
}

public class CreateRegisterRecordRequest
{
    public string Module { get; set; }
    public Dictionary<string, string?> Fields { get; set; } = new();
}

public class RegisterStatusRequest
{
    public string Status { get; set; }
    public string Note { get; set; }
}

public class EquipmentCheckDto
{
    public Guid Id { get; set; }
    public Guid RecordId { get; set; }
    public DateOnly CheckDate { get; set; }
    public bool Present { get; set; }
    public string Note { get; set; }
}
