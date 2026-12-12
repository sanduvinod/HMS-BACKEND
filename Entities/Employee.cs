using System;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class Employee : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public Guid? UserId { get; set; }
    public string EmployeeCode { get; set; }
    public string FirstName { get; set; }
    public string LastName { get; set; }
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
    public string[] CertificateFileKeys { get; set; } = Array.Empty<string>();
    public string[] BankDetailFileKeys { get; set; } = Array.Empty<string>();
    public TimeOnly? ShiftStart { get; set; }
    public TimeOnly? ShiftEnd { get; set; }
    public bool IsActive { get; set; }

    public Hospital Hospital { get; set; } = null!;
    public User? User { get; set; }
    public Doctor? DoctorProfile { get; set; }
}
