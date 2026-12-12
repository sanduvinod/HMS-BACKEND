using System;

namespace HMS.Application.DTOs;

public class CreateHospitalRequest
{
    public string? Code { get; set; }
    public string Name { get; set; }
    public string? LegalName { get; set; }
    public string? RegistrationNumber { get; set; }
    public string Gstin { get; set; } = string.Empty;
    public string PanNumber { get; set; } = string.Empty;
    public string IncorporationNumber { get; set; } = string.Empty;
    public string DmHoDocumentUrl { get; set; } = string.Empty;
    public string GstDocumentUrl { get; set; } = string.Empty;
    public string PanDocumentUrl { get; set; } = string.Empty;
    public string IncorporationDocumentUrl { get; set; } = string.Empty;
    public string ContactEmail { get; set; }
    public string ContactPhone { get; set; }
    public string? EmergencyHelpline { get; set; }
    public string AddressLine1 { get; set; }
    public string? AddressLine2 { get; set; }
    public string City { get; set; }
    public string State { get; set; }
    public string PostalCode { get; set; }
    public string? LogoUrl { get; set; }
    public string? AdminUsername { get; set; }
    public string? AdminEmail { get; set; }
    public Guid? PlanId { get; set; }
    public DateTime? SubscriptionStartDate { get; set; }
    public DateTime? SubscriptionEndDate { get; set; }
}

public class HospitalDto
{
    public Guid Id { get; set; }
    public string Code { get; set; }
    public string Name { get; set; }
    public string ContactEmail { get; set; }
    public string ContactPhone { get; set; }
    public string City { get; set; }
    public string State { get; set; }
    public string? LogoUrl { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public string? SubscriptionPlanName { get; set; }
    public string? SubscriptionStatus { get; set; }
    public DateTime? SubscriptionStartDate { get; set; }
    public DateTime? SubscriptionEndDate { get; set; }
    public int? SubscriptionDaysRemaining { get; set; }
}

public class HospitalDetailDto : HospitalDto
{
    public string? LegalName { get; set; }
    public string? RegistrationNumber { get; set; }
    public string Gstin { get; set; } = string.Empty;
    public string PanNumber { get; set; } = string.Empty;
    public string IncorporationNumber { get; set; } = string.Empty;
    public string DmHoDocumentUrl { get; set; } = string.Empty;
    public string GstDocumentUrl { get; set; } = string.Empty;
    public string PanDocumentUrl { get; set; } = string.Empty;
    public string IncorporationDocumentUrl { get; set; } = string.Empty;
    public string? EmergencyHelpline { get; set; }
    public string AddressLine1 { get; set; }
    public string? AddressLine2 { get; set; }
    public string PostalCode { get; set; }
    public string? AdminUsername { get; set; }
    public string? AdminEmail { get; set; }
    public string? GeneratedTemporaryPassword { get; set; }
}

public class UpdateHospitalRequest
{
    public string Name { get; set; }
    public string? LegalName { get; set; }
    public string? RegistrationNumber { get; set; }
    public string Gstin { get; set; } = string.Empty;
    public string PanNumber { get; set; } = string.Empty;
    public string IncorporationNumber { get; set; } = string.Empty;
    public string DmHoDocumentUrl { get; set; } = string.Empty;
    public string GstDocumentUrl { get; set; } = string.Empty;
    public string PanDocumentUrl { get; set; } = string.Empty;
    public string IncorporationDocumentUrl { get; set; } = string.Empty;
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

public class PlatformAuditDto
{
    public Guid Id { get; set; }
    public string Action { get; set; }
    public string? EntityType { get; set; }
    public string? EntityId { get; set; }
    public Guid? HospitalId { get; set; }
    public string? HospitalName { get; set; }
    public string? ActorUsername { get; set; }
    public string? IpAddress { get; set; }
    public string? DetailsJson { get; set; }
    public DateTime OccurredAtUtc { get; set; }
}

public class PlatformSettingsDto
{
    public string PlatformName { get; set; }
    public string LogoKey { get; set; } = string.Empty;
    public string OrganizationName { get; set; }
    public string SupportEmail { get; set; }
    public string SupportPhone { get; set; }
    public string PlatformCurrency { get; set; }
    public int DefaultGracePeriodDays { get; set; }
    public int SessionTimeoutMinutes { get; set; }
    public bool EnforceMfaForAdmins { get; set; }
    public bool MaintenanceMode { get; set; }
    public bool AllowHospitalSelfRegistration { get; set; }
    public bool EnableEmailNotifications { get; set; }
    public string SmtpHost { get; set; }
    public int SmtpPort { get; set; }
    public string SmtpSenderEmail { get; set; }
}

public class RevenueTrendPointDto
{
    public string DateLabel { get; set; }
    public DateTime DateUtc { get; set; }
    public decimal Amount { get; set; }
}

public class HospitalsStatusDistributionDto
{
    public int ActiveCount { get; set; }
    public decimal ActivePercent { get; set; }
    public int InactiveCount { get; set; }
    public decimal InactivePercent { get; set; }
    public int ExpiringSoonCount { get; set; }
    public decimal ExpiringSoonPercent { get; set; }
}

public class LocationCountDto
{
    public string State { get; set; }
    public int Count { get; set; }
    public decimal Percent { get; set; }
}

public class UpcomingExpiryDto
{
    public Guid HospitalId { get; set; }
    public string HospitalName { get; set; }
    public string HospitalCode { get; set; }
    public string PlanName { get; set; }
    public DateTime ExpiryDateUtc { get; set; }
    public int DaysRemaining { get; set; }
    public string Status { get; set; }
}

public class SubscriptionMonthlyTrendDto
{
    public string MonthLabel { get; set; }
    public int NewCount { get; set; }
    public int RenewalCount { get; set; }
    public int ExtensionCount { get; set; }
}

public class HospitalRevenueDto
{
    public Guid HospitalId { get; set; }
    public string HospitalName { get; set; }
    public string HospitalCode { get; set; }
    public decimal TotalPaid { get; set; }
    public DateTime? LastPaymentDate { get; set; }
}

public class HospitalTenureAnalyticsDto
{
    public HospitalDto? FirstHospital { get; set; }
    public HospitalDto? LongestServingHospital { get; set; }
    public HospitalDto? MostRecentlyOnboardedHospital { get; set; }
}

public class PlatformAdminDto
{
    public Guid Id { get; set; }
    public string Username { get; set; }
    public string? FullName { get; set; }
    public string Email { get; set; }
    public string? Phone { get; set; }
    public string PlatformRole { get; set; }
    public List<string> Permissions { get; set; } = new();
    public bool IsActive { get; set; }
    public bool MustChangePassword { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? LastLoginAtUtc { get; set; }
}

public class CreatePlatformAdminRequest
{
    public string Username { get; set; }
    public string? FullName { get; set; }
    public string Email { get; set; }
    public string? Phone { get; set; }
    public string PlatformRole { get; set; }
    public List<string>? Permissions { get; set; }
}

public class UpdatePlatformAdminRequest
{
    public string? FullName { get; set; }
    public string Email { get; set; }
    public string? Phone { get; set; }
    public string PlatformRole { get; set; }
    public List<string>? Permissions { get; set; }
}

public class PlatformRoleDefinitionDto
{
    public string RoleName { get; set; }
    public string Description { get; set; }
    public List<string> DefaultPermissions { get; set; } = new();
}

public class SuperAdminDashboardStatsDto
{
    public int TotalHospitals { get; set; }
    public int ActiveHospitals { get; set; }
    public int SuspendedHospitals { get; set; }
    public int NewlyOnboardedInPeriod { get; set; }
    public int NewlyOnboardedThisMonth { get; set; }
    public int ActiveSubscriptions { get; set; }
    public int SubscriptionsExpiringSoon { get; set; }
    public int ExpiringIn7Days { get; set; }
    public int ExpiringIn15Days { get; set; }
    public int ExpiredSubscriptions { get; set; }
    public int TotalSubscriptionPlans { get; set; }
    public int ActivePlansCount { get; set; }
    public int InactivePlansCount { get; set; }
    public decimal MonthlyRevenue { get; set; }
    public decimal TotalCollectedRevenue { get; set; }
    public decimal RevenueToday { get; set; }
    public decimal PeriodRevenue { get; set; }
    public decimal RenewalRevenue { get; set; }
    public decimal NewSubscriptionRevenue { get; set; }
    public decimal RevenueGrowthPercent { get; set; }

    public List<RevenueTrendPointDto> RevenueTrend { get; set; } = new();
    public HospitalsStatusDistributionDto HospitalsByStatus { get; set; } = new();
    public List<LocationCountDto> HospitalsByLocation { get; set; } = new();
    public List<UpcomingExpiryDto> UpcomingExpiries { get; set; } = new();
    public List<SubscriptionMonthlyTrendDto> SubscriptionMonthlyTrends { get; set; } = new();
    public List<HospitalRevenueDto> HighestRevenueHospitals { get; set; } = new();
    public HospitalTenureAnalyticsDto TenureAnalytics { get; set; } = new();

    public System.Collections.Generic.List<HospitalDto> RecentHospitals { get; set; } = new();
    public System.Collections.Generic.List<HospitalSubscriptionHistoryDto> RecentRenewals { get; set; } = new();
    public System.Collections.Generic.List<PlatformAuditDto> RecentPlatformAudits { get; set; } = new();
}

public class ReissueCredentialsResponse
{
    public bool Success { get; set; }
    public string Message { get; set; }
    public string AdminUsername { get; set; }
    public string? GeneratedTemporaryPassword { get; set; }
    public bool EmailDispatched { get; set; }
}
