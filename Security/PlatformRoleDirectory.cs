using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HMS.Application.Common.Interfaces;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HMS.Application.Security;

public static class PlatformRoleDirectory
{
    public static readonly IReadOnlyDictionary<string, string> BuiltInDescriptions = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Platform Owner"] = "Full platform control including platform administrator management",
        ["Super Admin"] = "Comprehensive platform management for hospitals, plans, and subscriptions",
        ["Subscription Manager"] = "Manages subscription plans, renewals, and offline payment receipts",
        ["Finance Viewer"] = "Read-only access to revenue metrics and payment transaction history",
        ["Read-Only Auditor"] = "Read-only access to hospitals, plans, subscriptions, and platform audit logs",
    };

    public static async Task EnsureBuiltInsAsync(IAppDbContext db, CancellationToken ct = default)
    {
        var have = await db.PlatformRoles.Select(r => r.NormalizedName).ToListAsync(ct);
        var missing = PlatformPermissions.Roles.Where(r => !have.Contains(r.ToUpperInvariant())).ToList();
        if (missing.Count == 0) return;
        foreach (var name in missing)
            db.PlatformRoles.Add(new PlatformRole
            {
                Name = name, NormalizedName = name.ToUpperInvariant(), Description = BuiltInDescriptions.GetValueOrDefault(name),
                PermissionCodes = PlatformPermissions.DefaultsForRole(name).ToArray(), IsSystem = true, IsActive = true, UpdatedBy = "system",
            });
        await db.SaveChangesAsync(ct);
    }

    public static async Task<bool> ExistsAsync(IAppDbContext db, string? role, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(role)) return false;
        if (PlatformPermissions.IsKnownRole(role)) return true;
        return await db.PlatformRoles.AsNoTracking().AnyAsync(r => r.Name == role && r.IsActive, ct);
    }

    public static async Task<List<string>> DefaultsAsync(IAppDbContext db, string? role, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(role)) return new List<string>();
        var row = await db.PlatformRoles.AsNoTracking().Where(r => r.Name == role && r.IsActive).Select(r => r.PermissionCodes).FirstOrDefaultAsync(ct);
        return row != null ? row.Where(PlatformPermissions.IsKnownPermission).ToList() : PlatformPermissions.DefaultsForRole(role);
    }
}
