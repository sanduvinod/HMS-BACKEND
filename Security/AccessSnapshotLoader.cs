using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HMS.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;

namespace HMS.Application.Security;

public sealed record AccessLoadResult(AccessSnapshot? Snapshot, string? FailureReason)
{
    public bool Succeeded => Snapshot != null;
}

public interface IAccessSnapshotLoader
{
    Task<AccessLoadResult> LoadAsync(Guid userId, string? securityStamp, string? tokenHospitalId, CancellationToken cancellationToken = default);
}

public sealed class AccessSnapshotCache
{
    public sealed record Entry(IReadOnlyList<string> RoleNames, IReadOnlySet<string> Permissions, string? Department, IReadOnlyList<NavigationMenuSnapshot> NavigationMenu, IReadOnlyList<string> ReleasedModules);

    private readonly IMemoryCache _cache = new MemoryCache(new MemoryCacheOptions());
    private readonly ConcurrentDictionary<Guid, long> _hospitalGeneration = new();
    private long _globalGeneration;

    public AccessSnapshotCache(IConfiguration configuration)
    {
        var seconds = Math.Clamp(configuration.GetValue("Access:SnapshotCacheSeconds", 60), 0, 3600);
        Ttl = TimeSpan.FromSeconds(seconds);
    }

    public TimeSpan Ttl { get; }
    public bool Enabled => Ttl > TimeSpan.Zero;

    public void Invalidate(Guid? hospitalId)
    {
        if (hospitalId is { } id) _hospitalGeneration.AddOrUpdate(id, 1, (_, v) => v + 1);
        else Interlocked.Increment(ref _globalGeneration);
    }

    public string KeyFor(Guid userId, Guid hospitalId) =>
        $"{userId:N}:{hospitalId:N}:{Interlocked.Read(ref _globalGeneration)}:{_hospitalGeneration.GetValueOrDefault(hospitalId)}";

    public bool TryGet(string key, out Entry? entry) => _cache.TryGetValue(key, out entry);
    public void Set(string key, Entry entry) => _cache.Set(key, entry, Ttl);
}

public sealed class AccessSnapshotLoader : IAccessSnapshotLoader
{
    private readonly IAppDbContext _db;
    private readonly TimeProvider _clock;
    private readonly AccessSnapshotCache _cache;

    public AccessSnapshotLoader(IAppDbContext db, TimeProvider clock, AccessSnapshotCache cache)
    {
        _db = db;
        _clock = clock;
        _cache = cache;
    }

    public async Task<AccessLoadResult> LoadAsync(Guid userId, string? securityStamp, string? tokenHospitalId, CancellationToken cancellationToken = default)
    {
        var user = await _db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new
            {
                u.Id, u.Username, u.Email, u.IsActive, u.IsDeleted, u.SecurityStamp,
                u.IsPlatformAdmin, u.MustChangePassword, u.HospitalId,
                HospitalName = u.Hospital != null ? u.Hospital.Name : null,
                HospitalCode = u.Hospital != null ? u.Hospital.Code : null,
                HospitalActive = u.Hospital != null && u.Hospital.IsActive && !u.Hospital.IsDeleted
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (user == null || user.IsDeleted || !user.IsActive)
            return new(null, "Account is not active.");
        if (string.IsNullOrEmpty(securityStamp) || !string.Equals(securityStamp, user.SecurityStamp, StringComparison.Ordinal))
            return new(null, "Session has been revoked.");
        if (!string.Equals(tokenHospitalId ?? string.Empty, user.HospitalId?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase))
            return new(null, "Session hospital no longer matches the account.");

        if (user.IsPlatformAdmin)
        {
            var adminUser = await _db.Users.IgnoreQueryFilters().AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new { u.PlatformRole, u.PlatformPermissionsJson })
                .FirstOrDefaultAsync(cancellationToken);

            if (adminUser == null || !await PlatformRoleDirectory.ExistsAsync(_db, adminUser.PlatformRole, cancellationToken))
                return new(null, "Platform role is not recognised.");

            var platformRole = adminUser.PlatformRole!;
            var platformPermissions = PlatformPermissions.ParseStored(adminUser.PlatformPermissionsJson);

            var platformMenu = await _db.NavigationMenuItems.AsNoTracking()
                .Where(m => m.IsActive && m.IsPlatformAdmin)
                .OrderBy(m => m.SortOrder).ThenBy(m => m.Label)
                .ToListAsync(cancellationToken);

            var allowedPlatformMenu = platformMenu
                .Where(m => m.RequiredPermissions.Length == 0 || m.RequiredPermissions.Any(platformPermissions.Contains))
                .Select(m => new NavigationMenuSnapshot(m.Id, m.Key, m.Path, m.Label, m.Section, m.Icon, m.SortOrder, m.ShowInSidebar, m.RequiredPermissions))
                .ToList();

            return new(new AccessSnapshot
            {
                UserId = user.Id, Username = user.Username, Email = user.Email,
                HospitalId = null,
                HospitalName = null,
                HospitalCode = null,
                IsPlatformAdmin = true, MustChangePassword = user.MustChangePassword,
                Permissions = platformPermissions,
                RoleNames = new[] { platformRole },
                NavigationMenu = allowedPlatformMenu
            }, null);
        }

        if (user.HospitalId == null)
            return new(null, "Account has no hospital.");
        if (!user.HospitalActive)
            return new(null, "Hospital account is suspended.");

        var hospitalId = user.HospitalId.Value;

        var subscription = await _db.HospitalSubscriptions.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.HospitalId == hospitalId && !s.IsDeleted)
            .OrderByDescending(s => s.EndDate)
            .FirstOrDefaultAsync(cancellationToken);

        var now = _clock.GetUtcNow().UtcDateTime;
        var subscriptionSnapshot = subscription == null
            ? new SubscriptionSnapshot(null, "None", null, null, null, true)
            : new SubscriptionSnapshot(subscription.PlanName, subscription.Status, subscription.StartDate,
                subscription.EndDate, subscription.GracePeriodEndDate, SubscriptionRules.IsExpired(subscription, now));

        var cacheKey = _cache.Enabled ? _cache.KeyFor(userId, hospitalId) : null;
        if (cacheKey == null || !_cache.TryGet(cacheKey, out var access) || access == null)
        {
            access = await LoadHospitalAccessAsync(userId, hospitalId, cancellationToken);
            if (cacheKey != null) _cache.Set(cacheKey, access);
        }
        var permissions = access.Permissions;
        var navigationMenu = access.NavigationMenu;
        var department = access.Department;
        var roleNames = access.RoleNames;
        var releasedModules = access.ReleasedModules;

        return new(new AccessSnapshot
        {
            UserId = user.Id, Username = user.Username, Email = user.Email,
            IsPlatformAdmin = false, MustChangePassword = user.MustChangePassword,
            HospitalId = hospitalId, HospitalName = user.HospitalName, HospitalCode = user.HospitalCode,
            Subscription = subscriptionSnapshot,
            Department = department,
            Permissions = permissions,
            RoleNames = roleNames,
            NavigationMenu = navigationMenu,
            ReleasedModules = releasedModules
        }, null);
    }

    private async Task<AccessSnapshotCache.Entry> LoadHospitalAccessAsync(Guid userId, Guid hospitalId, CancellationToken cancellationToken)
    {
        var roles = await _db.UserRoles.IgnoreQueryFilters().AsNoTracking()
            .Where(ur => ur.UserId == userId && ur.HospitalId == hospitalId
                         && ur.Role.HospitalId == hospitalId && ur.Role.IsActive && !ur.Role.IsDeleted)
            .Select(ur => new
            {
                ur.RoleId,
                ur.Role.Name,
                Codes = ur.Role.Permissions
                    .Where(rp => rp.HospitalId == hospitalId && rp.Permission.IsActive)
                    .Select(rp => rp.Permission.Code)
                    .ToList()
            })
            .ToListAsync(cancellationToken);

        var department = await _db.Employees.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.HospitalId == hospitalId && e.UserId == userId && !e.IsDeleted && e.IsActive)
            .Select(e => e.Department)
            .FirstOrDefaultAsync(cancellationToken);

        var released = await _db.HospitalModules.AsNoTracking()
            .Where(m => m.HospitalId == hospitalId && m.IsEnabled).Select(m => m.ModuleKey).ToListAsync(cancellationToken);
        var releasedSet = released.ToHashSet(StringComparer.Ordinal);
        var activeGroups = ModuleCatalog.ActiveGroups(released);

        var permissions = new HashSet<string>(
            roles.SelectMany(r => r.Codes).Where(PermissionCatalog.Contains)
                .Where(code => ModuleCatalog.PermissionAllowed(code, PermissionCatalog.GroupOfCode(code), activeGroups)),
            StringComparer.Ordinal);

        var allMenuItems = await _db.NavigationMenuItems.AsNoTracking()
            .Where(m => m.IsActive && !m.IsPlatformAdmin)
            .OrderBy(m => m.SortOrder).ThenBy(m => m.Label)
            .ToListAsync(cancellationToken);

        var navigationMenu = allMenuItems
            .Where(item => ModuleCatalog.NavAllowed(item.Key, releasedSet))
            .Where(item => item.RequiredPermissions.Length == 0 || item.RequiredPermissions.Any(permissions.Contains))
            .Select(item => new NavigationMenuSnapshot(
                item.Id, item.Key, item.Path, item.Label, item.Section, item.Icon, item.SortOrder, item.ShowInSidebar, item.RequiredPermissions))
            .ToList();

        return new AccessSnapshotCache.Entry(roles.Select(r => r.Name).OrderBy(n => n).ToList(), permissions, department, navigationMenu,
            ModuleCatalog.Keys.Where(releasedSet.Contains).ToList());
    }
}
