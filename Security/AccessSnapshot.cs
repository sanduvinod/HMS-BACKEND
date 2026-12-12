using System;
using System.Collections.Generic;
using HMS.Domain.Entities;

namespace HMS.Application.Security;

public sealed record SubscriptionSnapshot(
    string? PlanName,
    string Status,
    DateTime? StartDateUtc,
    DateTime? EndDateUtc,
    DateTime? GracePeriodEndUtc,
    bool IsExpired);

public sealed record NavigationMenuSnapshot(
    Guid Id,
    string Key,
    string Path,
    string Label,
    string Section,
    string Icon,
    int SortOrder,
    bool ShowInSidebar,
    IReadOnlyList<string> RequiredPermissions);

public sealed class AccessSnapshot
{
    public required Guid UserId { get; init; }
    public required string Username { get; init; }
    public required string Email { get; init; }
    public required bool IsPlatformAdmin { get; init; }
    public required bool MustChangePassword { get; init; }
    public Guid? HospitalId { get; init; }
    public string? HospitalName { get; init; }
    public string? HospitalCode { get; init; }
    public SubscriptionSnapshot? Subscription { get; init; }
    public string? Department { get; init; }
    public required IReadOnlySet<string> Permissions { get; init; }
    public required IReadOnlyList<string> RoleNames { get; init; }
    public IReadOnlyList<NavigationMenuSnapshot> NavigationMenu { get; init; } = Array.Empty<NavigationMenuSnapshot>();
    public IReadOnlyList<string> ReleasedModules { get; init; } = Array.Empty<string>();

    public bool Has(string permission) => !IsPlatformAdmin && HospitalId.HasValue && Permissions.Contains(permission);

    public bool HasPlatform(string permission) => IsPlatformAdmin && !HospitalId.HasValue && Permissions.Contains(permission);

    public bool SubscriptionExpired => !IsPlatformAdmin && (Subscription == null || Subscription.IsExpired);
}

public static class SubscriptionRules
{
    public const string ExpiredCode = "HOSPITAL_SUBSCRIPTION_EXPIRED";
    public const string ExpiredMessage = "Hospital subscription has expired.";

    public static bool IsExpired(HospitalSubscription? subscription, DateTime nowUtc)
    {
        if (subscription == null || subscription.IsDeleted) return true;
        if (subscription.Status is not ("Active" or "GracePeriod")) return true;
        var effectiveEnd = subscription.GracePeriodEndDate ?? subscription.EndDate;
        return nowUtc > effectiveEnd;
    }
}

public sealed class RequestAccess
{
    public AccessSnapshot? Current { get; set; }
}
