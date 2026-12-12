using System;

namespace HMS.Domain.Entities;

public class PlatformSetting
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string PlatformName { get; set; }
    public string OrganizationName { get; set; }
    public string SupportEmail { get; set; }
    public string SupportPhone { get; set; }
    public string LogoKey { get; set; }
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
    public DateTime UpdatedAtUtc { get; set; }
}
