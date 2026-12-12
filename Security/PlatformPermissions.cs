using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace HMS.Application.Security;

public static class PlatformPermissions
{
    public const string DashboardView = "platform.dashboard.view";
    public const string HospitalsView = "platform.hospitals.view";
    public const string HospitalsManage = "platform.hospitals.manage";
    public const string HospitalsSuspend = "platform.hospitals.suspend";
    public const string PlansView = "platform.plans.view";
    public const string PlansManage = "platform.plans.manage";
    public const string SubscriptionsView = "platform.subscriptions.view";
    public const string SubscriptionsManage = "platform.subscriptions.manage";
    public const string AuditsView = "platform.audits.view";
    public const string FinanceView = "platform.finance.view";
    public const string AdminsManage = "platform.admins.manage";
    public const string SettingsManage = "platform.settings.manage";

    public const string OwnerRole = "Platform Owner";

    public static readonly IReadOnlyList<string> All = new[]
    {
        DashboardView, HospitalsView, HospitalsManage, HospitalsSuspend, PlansView, PlansManage,
        SubscriptionsView, SubscriptionsManage, AuditsView, FinanceView, AdminsManage, SettingsManage
    };

    public static readonly IReadOnlyList<string> Roles = new[]
    {
        OwnerRole, "Super Admin", "Subscription Manager", "Finance Viewer", "Read-Only Auditor"
    };

    private static readonly HashSet<string> AllSet = new(All, StringComparer.Ordinal);

    public static bool IsKnownPermission(string? code) => code != null && AllSet.Contains(code);

    public static bool IsKnownRole(string? role) => role != null && Roles.Contains(role, StringComparer.Ordinal);

    public static List<string> DefaultsForRole(string? role)
    {
        if (!IsKnownRole(role)) return new List<string>();
        var perms = new List<string> { DashboardView, HospitalsView, PlansView, SubscriptionsView, AuditsView };
        if (role is OwnerRole or "Super Admin")
            perms.AddRange(new[] { HospitalsManage, HospitalsSuspend, PlansManage, SubscriptionsManage, FinanceView, SettingsManage });
        if (role == OwnerRole) perms.Add(AdminsManage);
        if (role == "Subscription Manager")
            perms.AddRange(new[] { HospitalsManage, PlansManage, SubscriptionsManage });
        if (role == "Finance Viewer") perms.Add(FinanceView);
        return perms;
    }

    public static HashSet<string> ParseStored(string? json)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(json)) return result;
        try
        {
            var list = JsonSerializer.Deserialize<List<string?>>(json);
            if (list == null) return result;
            foreach (var code in list)
                if (IsKnownPermission(code)) result.Add(code!);
        }
        catch (JsonException) { result.Clear(); }
        catch (NotSupportedException) { result.Clear(); }
        return result;
    }
}
