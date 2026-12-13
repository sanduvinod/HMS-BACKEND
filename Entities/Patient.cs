using System;
using System.Linq;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class Patient : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string Uhid { get; set; }
    /// <summary>Mr., Mrs., Ms. or Master (empty on older records). Picking one pre-fills <see cref="Gender"/>, which is stored separately and can still be changed.</summary>
    public string Title { get; set; } = "";
    public string FullName { get; set; }
    public DateOnly? Dob { get; set; }
    public int? AgeYears { get; set; }
    public string? BloodGroup { get; set; }
    public string Phone { get; set; }
    public string? AlternatePhone { get; set; }
    public string? Email { get; set; }
    public string? NationalId { get; set; }
    public string? Occupation { get; set; }
    /// <summary>The referral doctor registration picked at patient creation (copied name and phone, so later edits to the doctor do not rewrite history).</summary>
    /// <summary>The registered referral doctor this patient came through; shares are credited to that registration.</summary>
    public Guid? ReferralDoctorId { get; set; }
    public string? RegistrationName { get; set; }
    public string? RegistrationPhone { get; set; }
    public string? AddressLine1 { get; set; }
    public string? City { get; set; }
    public string? PostalCode { get; set; }
    public string? EmergencyContactName { get; set; }
    public string? EmergencyContactPhone { get; set; }
    public DateOnly RegisteredDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public bool IsActive { get; set; }

    /// <summary>Male, Female, Other or Not specified. Starts from the title's gender but is the patient's own value and can be changed.</summary>
    public string Gender { get; set; } = "Other";

    public Hospital Hospital { get; set; } = null!;
}

/// <summary>The titles a patient can have and the gender each one implies.</summary>
public static class PatientTitles
{
    public static readonly string[] All = { "Mr.", "Mrs.", "Ms.", "Master" };
    public static readonly string[] Male = { "Mr.", "Master" };
    public static readonly string[] Female = { "Mrs.", "Ms." };

    /// <summary>Returns the title from the list in its canonical spelling, or null when it is not one of them.</summary>
    public static string? Normalise(string? title)
    {
        var t = (title ?? "").Trim().TrimEnd('.').ToLowerInvariant();
        return All.FirstOrDefault(a => a.TrimEnd('.').ToLowerInvariant() == t);
    }

    /// <summary>The gender a title pre-fills: Male for Mr./Master, Female for Mrs./Ms., otherwise Other.</summary>
    public static string GenderOf(string? title) => Male.Contains(title) ? "Male" : Female.Contains(title) ? "Female" : "Other";

    public static readonly string[] Genders = { "Male", "Female", "Other", "Not specified" };
    /// <summary>Returns the gender in its canonical spelling, or null when it is not one of the allowed values.</summary>
    public static string? NormaliseGender(string? gender) => Genders.FirstOrDefault(g => string.Equals(g, (gender ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
}
