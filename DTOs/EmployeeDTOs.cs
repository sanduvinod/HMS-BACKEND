using System.Collections.Generic;
using System;

namespace HMS.Application.DTOs;

public class EmployeeProfileRequest
{
    public string FirstName { get; set; }
    public string LastName { get; set; }
    public string Gender { get; set; }
    public DateOnly? Dob { get; set; }
    public string Department { get; set; }
    public string Designation { get; set; }
    public DateOnly? JoiningDate { get; set; }
    public decimal Salary { get; set; }
    public string Phone { get; set; }
    public string? Email { get; set; }
    public string? NationalId { get; set; }
    public string? PanNumber { get; set; }
    public string? BankName { get; set; }
    public string? BankAccountNumber { get; set; }
    public string? BankIfsc { get; set; }
    public string[] LicenceFileKeys { get; set; } = Array.Empty<string>();
    /// <summary>Optional single bank document (passbook, cheque). Null keeps what is stored.</summary>
    public string[]? BankDetailFileKeys { get; set; }
    public TimeOnly? ShiftStart { get; set; }
    public TimeOnly? ShiftEnd { get; set; }
}

public class CreateEmployeeRequest : EmployeeProfileRequest
{
    public string? EmployeeCode { get; set; }
    public bool CreateLoginUser { get; set; }
    public List<Guid> RoleIds { get; set; } = new();
}

public class EmployeeDto
{
    public Guid Id { get; set; }
    public Guid HospitalId { get; set; }
    public string EmployeeCode { get; set; }
    public string FirstName { get; set; }
    public string LastName { get; set; }
    public string FullName => $"{FirstName} {LastName}".Trim();
    public string Gender { get; set; }
    public DateOnly? Dob { get; set; }
    public string Department { get; set; }
    public string Designation { get; set; }
    public DateOnly JoiningDate { get; set; }
    public decimal Salary { get; set; }
    public string Phone { get; set; }
    public string? Email { get; set; }
    public string? NationalId { get; set; }
    public string? PanNumber { get; set; }
    public string? BankName { get; set; }
    public string? BankAccountNumber { get; set; }
    public string? BankIfsc { get; set; }
    public string[] LicenceFileKeys { get; set; } = Array.Empty<string>();
    public string[] BankDetailFileKeys { get; set; } = Array.Empty<string>();
    public TimeOnly? ShiftStart { get; set; }
    public TimeOnly? ShiftEnd { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public Guid? UserId { get; set; }
    public string? SystemUsername { get; set; }
    public bool MustChangePassword { get; set; }
    public List<string> Roles { get; set; } = new();
    public string? GeneratedTemporaryPassword { get; set; }
    public bool CredentialsEmailed { get; set; }
}

public class UpdateEmployeeProfileRequest : EmployeeProfileRequest { }

public class EmployeeListQuery
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public string? Search { get; set; }
    public string? Status { get; set; }
    public string? Department { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public string? SortBy { get; set; }
    public string? SortOrder { get; set; }
}

public class EmployeePageDto
{
    public List<EmployeeDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int TotalAll { get; set; }
    public int PeriodCount { get; set; }
    public Dictionary<string, int> StatusCounts { get; set; } = new();
    public List<string> Departments { get; set; } = new();
    public int Page { get; set; }
    public int PageSize { get; set; }
}
