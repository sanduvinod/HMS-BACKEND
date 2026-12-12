using System;
using System.Collections.Generic;

namespace HMS.Application.DTOs;

public class DepartmentItemDto
{
    public string Name { get; set; }
    public List<string> Modules { get; set; } = new();
}

public class JobRoleItemDto
{
    public string Name { get; set; }
    public string? Department { get; set; }
    public string? Module { get; set; }
}

public class ReferralDoctorDto
{
    public Guid Id { get; set; }
    public string Name { get; set; }
    public string Phone { get; set; }
    public string Kind { get; set; }
    public decimal Value { get; set; }
    public string Notes { get; set; }
    public bool IsActive { get; set; } = true;
    public decimal? OpConsultationSharePercentage { get; set; }
    public decimal? OpConsultationAmount { get; set; }
    public decimal? OpHospitalSharePercentage { get; set; }
    public decimal? OpHospitalAmount { get; set; }
    public decimal? IpConsultationSharePercentage { get; set; }
    public decimal? IpConsultationAmount { get; set; }
    public decimal? IpHospitalSharePercentage { get; set; }
    public decimal? IpHospitalAmount { get; set; }
    public decimal? OpServicesSharePercentage { get; set; }
    public decimal? IpServicesSharePercentage { get; set; }
    public decimal? OpRadiologySharePercentage { get; set; }
    public decimal? IpRadiologySharePercentage { get; set; }
    public decimal? OpLaboratorySharePercentage { get; set; }
    public decimal? IpLaboratorySharePercentage { get; set; }
    public decimal? OpPharmacySharePercentage { get; set; }
    public decimal? IpPharmacySharePercentage { get; set; }
    public string? AadhaarNumber { get; set; }
    public string? PanNumber { get; set; }
    public string? BankName { get; set; }
    public string? BankAccountNumber { get; set; }
    public string? BankIfsc { get; set; }
    public string[] CertificateFileKeys { get; set; } = Array.Empty<string>();
    public string[] BankDetailFileKeys { get; set; } = Array.Empty<string>();
}

public class HospitalListsDto
{
    public List<DepartmentItemDto> Departments { get; set; } = new();
    public List<JobRoleItemDto> JobRoles { get; set; } = new();
    public List<string> Categories { get; set; } = new();
    public List<ReferralDoctorDto> Referrals { get; set; } = new();
    public List<string> Modules { get; set; } = new();
}

public class AddListItemRequest
{
    public string Name { get; set; }
    public string? Department { get; set; }
    public string? Module { get; set; }
}

public class SetDepartmentModulesRequest
{
    public List<string> Modules { get; set; } = new();
}

public class SaveReferralDoctorRequest
{
    public string Name { get; set; }
    public string? Phone { get; set; }
    public string Kind { get; set; }
    public decimal Value { get; set; }
    public string? Notes { get; set; }
    public bool? IsActive { get; set; }
    public decimal? OpConsultationSharePercentage { get; set; }
    public decimal? OpConsultationAmount { get; set; }
    public decimal? OpHospitalSharePercentage { get; set; }
    public decimal? OpHospitalAmount { get; set; }
    public decimal? IpConsultationSharePercentage { get; set; }
    public decimal? IpConsultationAmount { get; set; }
    public decimal? IpHospitalSharePercentage { get; set; }
    public decimal? IpHospitalAmount { get; set; }
    public decimal? OpServicesSharePercentage { get; set; }
    public decimal? IpServicesSharePercentage { get; set; }
    public decimal? OpRadiologySharePercentage { get; set; }
    public decimal? IpRadiologySharePercentage { get; set; }
    public decimal? OpLaboratorySharePercentage { get; set; }
    public decimal? IpLaboratorySharePercentage { get; set; }
    public decimal? OpPharmacySharePercentage { get; set; }
    public decimal? IpPharmacySharePercentage { get; set; }
    public string? AadhaarNumber { get; set; }
    public string? PanNumber { get; set; }
    public string? BankName { get; set; }
    public string? BankAccountNumber { get; set; }
    public string? BankIfsc { get; set; }
    public string[]? CertificateFileKeys { get; set; }
    public string[]? BankDetailFileKeys { get; set; }
}

public class HospitalProfileDto
{
    public Guid Id { get; set; }
    public string Code { get; set; }
    public string Name { get; set; }
    public string? LegalName { get; set; }
    public string? RegistrationNumber { get; set; }
    public string? Gstin { get; set; }
    public string ContactEmail { get; set; }
    public string ContactPhone { get; set; }
    public string? EmergencyHelpline { get; set; }
    public string AddressLine1 { get; set; }
    public string? AddressLine2 { get; set; }
    public string City { get; set; }
    public string State { get; set; }
    public string PostalCode { get; set; }
    public string? LogoUrl { get; set; }
}

public class UpdateHospitalProfileRequest
{
    public string Name { get; set; }
    public string? LegalName { get; set; }
    public string? RegistrationNumber { get; set; }
    public string? Gstin { get; set; }
    public string ContactEmail { get; set; }
    public string ContactPhone { get; set; }
    public string? EmergencyHelpline { get; set; }
    public string AddressLine1 { get; set; }
    public string? AddressLine2 { get; set; }
    public string City { get; set; }
    public string State { get; set; }
    public string PostalCode { get; set; }
    public string? LogoUrl { get; set; }
}

public class SettingsPageQuery
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public string? Search { get; set; }
    public string? Department { get; set; }
    public string? Kind { get; set; }
    public string? Status { get; set; }
    public string? SortBy { get; set; }
    public string? SortOrder { get; set; }
}

public class RoleRowDto
{
    public Guid Id { get; set; }
    public string Name { get; set; }
    public string? Description { get; set; }
    public string? Department { get; set; }
    public string? Module { get; set; }
    public bool IsActive { get; set; }
    public bool IsSystem { get; set; }
    public uint Version { get; set; }
    public int UserCount { get; set; }
    public int PermissionCount { get; set; }
    public List<string> Permissions { get; set; } = new();
}

public class RolePageDto
{
    public List<RoleRowDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int TotalAll { get; set; }
    public int ActiveCount { get; set; }
    public int InactiveCount { get; set; }
    public int DepartmentCount { get; set; }
    public int UsersAssigned { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}

public class ReferralPageDto
{
    public List<ReferralDoctorDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int TotalAll { get; set; }
    public int ActiveCount { get; set; }
    public int InactiveCount { get; set; }
    public int PercentageCount { get; set; }
    public int AmountCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}

public class DiscountAuthorityPageDto
{
    public List<DiscountAuthorityDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int TotalAll { get; set; }
    public int ActiveCount { get; set; }
    public int InactiveCount { get; set; }
    public decimal HighestPercentage { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}
