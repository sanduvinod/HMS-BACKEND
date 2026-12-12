using HMS.Infrastructure.Persistence;
using HMS.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace HMS.Tests;

public sealed class ArchitectureTests
{
    private static readonly HashSet<string> TenantRowsWithoutFilter = new(StringComparer.Ordinal)
    {
        "HospitalSubscription", "HospitalSubscriptionHistory", "Notification",
        "DiagnosticCatalogTest",
        "HospitalModule",
        "NotificationUnreadException", "NotificationCompactionState",
        "NotificationReadMark",
    };

    private static readonly HashSet<string> NonTenantTables = new(StringComparer.Ordinal)
    {
        "Hospital", "SubscriptionPlan", "Permission", "NavigationMenuItem", "NumberSequenceRow", "PlatformSetting",
        "OpInvoiceLine", "PrescriptionItem", "NotificationRead", "RoleTemplate", "PlatformRole",
    };

    private static AppDbContext NewContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql("Host=localhost;Database=model_only").Options, new NoUser());

    [Fact]
    public void Every_hospital_owned_table_has_a_tenant_filter_or_is_on_the_reviewed_list()
    {
        using var context = NewContext();
        var unfiltered = context.Model.GetEntityTypes()
            .Where(e => !e.IsOwned() && e.FindProperty("HospitalId") != null && e.GetQueryFilter() == null)
            .Select(e => e.ClrType.Name).OrderBy(n => n).ToList();

        Assert.True(TenantRowsWithoutFilter.SetEquals(unfiltered),
            $"Tables with HospitalId and no tenant filter changed.\nFound: {string.Join(", ", unfiltered)}\nExpected: {string.Join(", ", TenantRowsWithoutFilter.OrderBy(n => n))}");
    }

    [Fact]
    public void Every_table_without_hospital_id_is_a_known_platform_or_child_table()
    {
        using var context = NewContext();
        var noTenantColumn = context.Model.GetEntityTypes()
            .Where(e => !e.IsOwned() && e.FindProperty("HospitalId") == null)
            .Select(e => e.ClrType.Name).OrderBy(n => n).ToList();

        Assert.True(NonTenantTables.IsSupersetOf(noTenantColumn),
            $"New tables without HospitalId: {string.Join(", ", noTenantColumn.Except(NonTenantTables))}. Add a HospitalId and tenant filter, or review and list them.");
    }

    private static readonly Dictionary<string, int> IgnoreQueryFiltersAllowlist = new(StringComparer.Ordinal)
    {
        ["Security/AccessSnapshotLoader.cs"] = 5,
        ["Security/AuthService.cs"] = 8,
        ["Security/AccessAdministratorGuard.cs"] = 1,
        ["Services/HospitalModuleService.cs"] = 2,
        ["Services/CreationsService.cs"] = 7,
        ["Services/SuperAdminService.cs"] = 26,
        ["Services/SubscriptionExpiryNotifier.cs"] = 1,
        ["Services/NotificationCompactor.cs"] = 3,
        ["Infrastructure/Persistence/DbInitializer.cs"] = 10,
        ["Infrastructure/Persistence/AppDbContext.cs"] = 1,
        ["Services/RegistrationFee.cs"] = 3,
        ["Services/BedsService.cs"] = 1,
        ["Services/DoctorHistoryService.cs"] = 1,
        ["Services/EmployeeHistoryService.cs"] = 1,
        ["Services/OpInvoiceHistoryService.cs"] = 1,
        ["Services/PatientHistoryService.cs"] = 1,
        ["Services/SettingsService.cs"] = 1,
        ["Services/EmployeesService.cs"] = 2,
        ["Security/AccessAdministrationService.cs"] = 3,
    };

    [Fact]
    public void Tenant_filter_is_switched_off_only_in_reviewed_places()
    {
        var root = FindApiRoot();
        var found = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(root, file).Replace('\\', '/');
            if (relative.StartsWith("HMS.Tests/") || relative.StartsWith("bin/") || relative.StartsWith("obj/")
                || relative.StartsWith(".tools/") || relative.StartsWith("Infrastructure/Migrations/")) continue;
            var count = CountOccurrences(File.ReadAllText(file), ".IgnoreQueryFilters(");
            if (count > 0) found[relative] = count;
        }

        var added = found.Where(f => !IgnoreQueryFiltersAllowlist.TryGetValue(f.Key, out var n) || n != f.Value)
            .Select(f => $"{f.Key}: {f.Value} (reviewed: {(IgnoreQueryFiltersAllowlist.TryGetValue(f.Key, out var n) ? n : 0)})");
        var gone = IgnoreQueryFiltersAllowlist.Where(a => !found.ContainsKey(a.Key)).Select(a => $"{a.Key}: 0 (reviewed: {a.Value})");
        var problems = added.Concat(gone).ToList();
        Assert.True(problems.Count == 0, "IgnoreQueryFilters call sites changed. Review each for tenant leaks, then update the list:\n" + string.Join("\n", problems));
    }

    private static string FindApiRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "HMS.API.csproj"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Could not find HMS.API.csproj above the test output folder.");
    }

    private static int CountOccurrences(string text, string needle)
    {
        var count = 0;
        for (var i = text.IndexOf(needle, StringComparison.Ordinal); i >= 0; i = text.IndexOf(needle, i + needle.Length, StringComparison.Ordinal)) count++;
        return count;
    }
}
