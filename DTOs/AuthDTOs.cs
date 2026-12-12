using System;
using System.Collections.Generic;

namespace HMS.Application.DTOs;

public class LoginRequest
{
    public string Username { get; set; }
    public string Password { get; set; }
}

public class ChangePasswordRequest
{
    public string CurrentPassword { get; set; }
    public string NewPassword { get; set; }
}

public class HospitalSummaryDto
{
    public Guid Id { get; set; }
    public string? Code { get; set; }
    public string? Name { get; set; }
}

public class SubscriptionStatusDto
{
    public string? PlanName { get; set; }
    public string Status { get; set; }
    public DateTime? StartDateUtc { get; set; }
    public DateTime? EndDateUtc { get; set; }
    public DateTime? GracePeriodEndUtc { get; set; }
    public bool IsExpired { get; set; }
}

public class AccessProfileDto
{
    public Guid UserId { get; set; }
    public string Username { get; set; }
    public string Email { get; set; }
    public bool IsPlatformAdmin { get; set; }
    public bool MustChangePassword { get; set; }
    public HospitalSummaryDto? Hospital { get; set; }
    public SubscriptionStatusDto? Subscription { get; set; }
    public string? Department { get; set; }
    public List<string> Roles { get; set; } = new();
    public List<string> Permissions { get; set; } = new();
    public List<NavigationMenuItemDto> NavigationMenu { get; set; } = new();
    public List<string> ReleasedModules { get; set; } = new();
}

public class NavigationMenuItemDto
{
    public Guid Id { get; set; }
    public string Key { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string Section { get; set; } = string.Empty;
    public string Icon { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool ShowInSidebar { get; set; }
    public List<string> RequiredPermissions { get; set; } = new();
}

public class ForgotPasswordRequest
{
    public string Identifier { get; set; }
}

public class ForgotPasswordResponse
{
    public bool Success { get; set; }
    public string Message { get; set; }
    public string? TemporaryPassword { get; set; }
}

public class ResetPasswordRequest
{
    public string Identifier { get; set; }
    public string ResetToken { get; set; }
    public string NewPassword { get; set; }
    public string ConfirmPassword { get; set; }
}

public class ResetPasswordResponse
{
    public bool Success { get; set; }
    public string Message { get; set; }
}

public class RefreshResponse
{
    public string Token { get; set; }
}

public class LoginResponse
{
    public string Token { get; set; }
    public AccessProfileDto Profile { get; set; } = new();
}

public class PlatformBrandingDto
{
    public string PlatformName { get; set; } = string.Empty;
    public string OrganizationName { get; set; } = string.Empty;
    public string SupportEmail { get; set; } = string.Empty;
    public string SupportPhone { get; set; } = string.Empty;
    public string LogoUrl { get; set; } = string.Empty;
}
