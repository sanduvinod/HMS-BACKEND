using System;
using System.Collections.Generic;

namespace HMS.Application.DTOs;

public class CreatePatientRequest
{
    public string? Uhid { get; set; }
    /// <summary>Mr., Mrs., Ms. or Master.</summary>
    public string Title { get; set; }
    /// <summary>Male, Female, Other or Not specified. Left empty, it follows the title (Mr./Master = Male, Mrs./Ms. = Female).</summary>
    public string? Gender { get; set; }
    public string FullName { get; set; }
    public DateOnly? Dob { get; set; }
    public int? Age { get; set; }
    public string? BloodGroup { get; set; }
    public string Phone { get; set; }
    public string? AlternatePhone { get; set; }
    public string? Email { get; set; }
    public string? NationalId { get; set; }
    public string? Occupation { get; set; }
    public Guid? RegistrationId { get; set; }
    public string? RegistrationName { get; set; }
    public string? RegistrationPhone { get; set; }
    public string? AddressLine1 { get; set; }
    public string? City { get; set; }
    public string? PostalCode { get; set; }
    public string? EmergencyContactName { get; set; }
    public string? EmergencyContactPhone { get; set; }
}

public class PatientDto
{
    public Guid Id { get; set; }
    public Guid HospitalId { get; set; }
    public string Uhid { get; set; }
    public string Title { get; set; }
    public string Gender { get; set; }
    public string FullName { get; set; }
    public DateOnly? Dob { get; set; }
    public int? Age { get; set; }
    public string? BloodGroup { get; set; }
    public string Phone { get; set; }
    public string? AlternatePhone { get; set; }
    public string? Email { get; set; }
    public string? NationalId { get; set; }
    public string? Occupation { get; set; }
    public Guid? RegistrationId { get; set; }
    public string? RegistrationName { get; set; }
    public string? RegistrationPhone { get; set; }
    public string? AddressLine1 { get; set; }
    public string? City { get; set; }
    public string? PostalCode { get; set; }
    public string? EmergencyContactName { get; set; }
    public string? EmergencyContactPhone { get; set; }
    public DateOnly RegisteredDate { get; set; }
    public bool IsActive { get; set; }
}

public class UpdatePatientRequest
{
    public string? FullName { get; set; }
    public DateOnly? Dob { get; set; }
    public int? Age { get; set; }
    public bool ClearDob { get; set; }
    public string? Title { get; set; }
    public string? Gender { get; set; }
    public string? Phone { get; set; }
    public string? AlternatePhone { get; set; }
    public string? BloodGroup { get; set; }
    public string? NationalId { get; set; }
    public string? Occupation { get; set; }
    public Guid? RegistrationId { get; set; }
    public string? RegistrationName { get; set; }
    public string? RegistrationPhone { get; set; }
    public string? Email { get; set; }
    public string? AddressLine1 { get; set; }
    public string? City { get; set; }
    public string? PostalCode { get; set; }
    public string? EmergencyContactName { get; set; }
    public string? EmergencyContactPhone { get; set; }
}

public class PatientListQuery
{
    public string? Search { get; set; }
    public string? Gender { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public string? SortBy { get; set; }
    public string? SortOrder { get; set; }
}

public class PatientPageDto
{
    public List<PatientDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int TotalAll { get; set; }
    public int PeriodCount { get; set; }
    public Dictionary<string, int> GenderCounts { get; set; } = new();
    public int Page { get; set; }
    public int PageSize { get; set; }
}
