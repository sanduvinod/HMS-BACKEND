using System;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class Patient : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string Uhid { get; set; }
    public string FullName { get; set; }
    public DateOnly? Dob { get; set; }
    public int? AgeYears { get; set; }
    public string Gender { get; set; }
    public string? BloodGroup { get; set; }
    public string Phone { get; set; }
    public string? AlternatePhone { get; set; }
    public string? Email { get; set; }
    public string? NationalId { get; set; }
    public string? Occupation { get; set; }
    public string? ReferredBy { get; set; }
    /// <summary>The referral doctor registration picked at patient creation (copied name and phone, so later edits to the doctor do not rewrite history).</summary>
    public string? RegistrationName { get; set; }
    public string? RegistrationPhone { get; set; }
    public string? AddressLine1 { get; set; }
    public string? City { get; set; }
    public string? PostalCode { get; set; }
    public string? EmergencyContactName { get; set; }
    public string? EmergencyContactPhone { get; set; }
    public DateOnly RegisteredDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public bool IsActive { get; set; }

    public Hospital Hospital { get; set; } = null!;
}
