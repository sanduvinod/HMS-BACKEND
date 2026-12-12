using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HMS.Application.Common;
using HMS.Application.Common.Interfaces;
using HMS.Application.Security;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HMS.Application.Services;

public sealed class CreationPermissionDto
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}

public sealed class CreationScreenDto
{
    public string Key { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public List<string> RequiredPermissions { get; set; } = new();
}

public sealed class CreationModuleDto
{
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Section { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public List<CreationScreenDto> Screens { get; set; } = new();
    public List<CreationPermissionDto> Permissions { get; set; } = new();
}

public sealed class CreationsCatalogDto
{
    public List<CreationModuleDto> Modules { get; set; } = new();
    public List<CreationPermissionDto> PlatformPermissions { get; set; } = new();
}

public sealed class CreationRoleDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public List<string> Responsibilities { get; set; } = new();
    public List<string> Permissions { get; set; } = new();
    public bool IsActive { get; set; }
    public bool IsSystem { get; set; }
    public int InUse { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public string UpdatedBy { get; set; } = string.Empty;
}

public sealed class SaveCreationRoleRequest
{
    public string? Name { get; set; }
    public string? Description { get; set; }
    public List<string>? Responsibilities { get; set; }
    public List<string>? Permissions { get; set; }
    public bool? IsActive { get; set; }
}

public sealed class ApplyTemplateRequest
{
    public List<Guid> HospitalIds { get; set; } = new();
}

public sealed class ApplyTemplateResultDto
{
    public Guid HospitalId { get; set; }
    public string HospitalName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int Granted { get; set; }
    public int NotReleased { get; set; }
}

public sealed class CreationsService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _user;
    private readonly IAuditLog _audit;
    private readonly IAccessChangeNotifier _changed;

    public CreationsService(IAppDbContext db, ICurrentUserService user, IAuditLog audit, IAccessChangeNotifier changed)
    {
        _db = db; _user = user; _audit = audit; _changed = changed;
    }

    private string Actor => _user.Username ?? "platform";

    public async Task<CreationsCatalogDto> CatalogAsync(CancellationToken ct = default)
    {
        var permissions = await _db.Permissions.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.Name).ToListAsync(ct);
        var screens = await _db.NavigationMenuItems.AsNoTracking().Where(m => m.IsActive && !m.IsPlatformAdmin).OrderBy(m => m.SortOrder).ToListAsync(ct);

        static CreationPermissionDto Map(Permission p) => new() { Code = p.Code, Name = p.Name, Description = p.Description ?? string.Empty };

        var catalog = new CreationsCatalogDto();
        var claimed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var m in ModuleCatalog.All)
        {
            var mine = permissions.Where(p => ModuleCatalog.GroupOf(p.Code, p.Module) is { } g && m.PermissionGroups.Contains(g)).ToList();
            foreach (var p in mine) claimed.Add(p.Code);
            catalog.Modules.Add(new CreationModuleDto
            {
                Key = m.Key, Name = m.Name, Section = m.Section, Description = m.Description,
                Screens = screens.Where(s => m.NavKeys.Contains(s.Key)).Select(s => new CreationScreenDto { Key = s.Key, Label = s.Label, Path = s.Path, RequiredPermissions = s.RequiredPermissions.ToList() }).ToList(),
                Permissions = mine.Select(Map).ToList(),
            });
        }
        var core = permissions.Where(p => !claimed.Contains(p.Code)).ToList();
        if (core.Count > 0)
            catalog.Modules.Insert(0, new CreationModuleDto
            {
                Key = "core", Name = "Core (always available)", Section = "Core", Description = "Dashboard, administration, settings and notifications. Not released per hospital.",
                Screens = screens.Where(s => !ModuleCatalog.All.Any(m => m.NavKeys.Contains(s.Key))).Select(s => new CreationScreenDto { Key = s.Key, Label = s.Label, Path = s.Path, RequiredPermissions = s.RequiredPermissions.ToList() }).ToList(),
                Permissions = core.Select(Map).ToList(),
            });

        catalog.PlatformPermissions = PlatformPermissions.All.Select(c => new CreationPermissionDto { Code = c, Name = PlatformLabel(c), Description = c }).ToList();
        return catalog;
    }

    private static string PlatformLabel(string code)
    {
        var parts = code.Split('.');
        string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
        return parts.Length >= 3 ? $"{Cap(parts[1])} · {parts[2]}" : code;
    }

    private static (string Name, string Normalized) ValidateName(string? name)
    {
        var trimmed = (name ?? string.Empty).Trim();
        if (trimmed.Length < 2 || trimmed.Length > 100) throw AppException.Invalid("Role name must be 2 to 100 characters.");
        return (trimmed, trimmed.ToUpperInvariant());
    }

    private static string[] ValidateResponsibilities(IEnumerable<string>? items)
    {
        var list = (items ?? Enumerable.Empty<string>()).Select(s => (s ?? string.Empty).Trim()).Where(s => s.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (list.Count > 30) throw AppException.Invalid("A role can list at most 30 responsibilities.");
        if (list.Any(s => s.Length > 200)) throw AppException.Invalid("Each responsibility can be at most 200 characters.");
        return list.ToArray();
    }

    private static string[] ValidateCodes(IEnumerable<string>? codes, Func<string, bool> known, string kind)
    {
        var list = (codes ?? Enumerable.Empty<string>()).Select(c => (c ?? string.Empty).Trim()).Where(c => c.Length > 0).Distinct(StringComparer.Ordinal).OrderBy(c => c, StringComparer.Ordinal).ToList();
        var unknown = list.Where(c => !known(c)).ToList();
        if (unknown.Count > 0) throw AppException.Invalid($"Unknown {kind} permission(s): {string.Join(", ", unknown)}.");
        return list.ToArray();
    }

    private static CreationRoleDto Map(RoleTemplate t) => new()
    {
        Id = t.Id, Name = t.Name, Description = t.Description, Responsibilities = t.Responsibilities.ToList(), Permissions = t.PermissionCodes.ToList(),
        IsActive = t.IsActive, UpdatedAtUtc = t.UpdatedAtUtc, UpdatedBy = t.UpdatedBy,
    };

    private static CreationRoleDto Map(PlatformRole r, int inUse) => new()
    {
        Id = r.Id, Name = r.Name, Description = r.Description, Responsibilities = r.Responsibilities.ToList(), Permissions = r.PermissionCodes.ToList(),
        IsActive = r.IsActive, IsSystem = r.IsSystem, InUse = inUse, UpdatedAtUtc = r.UpdatedAtUtc, UpdatedBy = r.UpdatedBy,
    };

    public async Task<List<CreationRoleDto>> ListTemplatesAsync(CancellationToken ct = default) =>
        (await _db.RoleTemplates.AsNoTracking().OrderBy(t => t.Name).ToListAsync(ct)).Select(Map).ToList();

    public async Task<CreationRoleDto> CreateTemplateAsync(SaveCreationRoleRequest request, CancellationToken ct = default)
    {
        var (name, normalized) = ValidateName(request.Name);
        var codes = ValidateCodes(request.Permissions, PermissionCatalog.Contains, "hospital");
        if (await _db.RoleTemplates.AnyAsync(t => t.NormalizedName == normalized, ct))
            throw AppException.Conflict("ROLE_NAME_TAKEN", "A role template with this name already exists.");
        var row = new RoleTemplate
        {
            Name = name, NormalizedName = normalized, Description = request.Description?.Trim(), Responsibilities = ValidateResponsibilities(request.Responsibilities),
            PermissionCodes = codes, IsActive = request.IsActive ?? true, UpdatedBy = Actor,
        };
        _db.RoleTemplates.Add(row);
        _audit.Record("roletemplate.created", nameof(RoleTemplate), row.Id.ToString(), new { row.Name, Permissions = codes });
        await _db.SaveChangesAsync(ct);
        return Map(row);
    }

    public async Task<CreationRoleDto> UpdateTemplateAsync(Guid id, SaveCreationRoleRequest request, CancellationToken ct = default)
    {
        var row = await _db.RoleTemplates.FirstOrDefaultAsync(t => t.Id == id, ct) ?? throw AppException.NotFound("Role template not found.");
        var (name, normalized) = ValidateName(request.Name ?? row.Name);
        if (await _db.RoleTemplates.AnyAsync(t => t.NormalizedName == normalized && t.Id != id, ct))
            throw AppException.Conflict("ROLE_NAME_TAKEN", "A role template with this name already exists.");
        row.Name = name; row.NormalizedName = normalized;
        if (request.Description != null) row.Description = request.Description.Trim();
        if (request.Responsibilities != null) row.Responsibilities = ValidateResponsibilities(request.Responsibilities);
        if (request.Permissions != null) row.PermissionCodes = ValidateCodes(request.Permissions, PermissionCatalog.Contains, "hospital");
        if (request.IsActive.HasValue) row.IsActive = request.IsActive.Value;
        row.UpdatedAtUtc = DateTime.UtcNow; row.UpdatedBy = Actor;
        _audit.Record("roletemplate.updated", nameof(RoleTemplate), row.Id.ToString(), new { row.Name, row.IsActive, Permissions = row.PermissionCodes });
        await _db.SaveChangesAsync(ct);
        return Map(row);
    }

    public async Task DeleteTemplateAsync(Guid id, CancellationToken ct = default)
    {
        var row = await _db.RoleTemplates.FirstOrDefaultAsync(t => t.Id == id, ct) ?? throw AppException.NotFound("Role template not found.");
        _db.RoleTemplates.Remove(row);
        _audit.Record("roletemplate.deleted", nameof(RoleTemplate), row.Id.ToString(), new { row.Name });
        await _db.SaveChangesAsync(ct);
    }

    public async Task<List<ApplyTemplateResultDto>> ApplyTemplateAsync(Guid id, ApplyTemplateRequest request, CancellationToken ct = default)
    {
        var template = await _db.RoleTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, ct) ?? throw AppException.NotFound("Role template not found.");
        if (!template.IsActive) throw AppException.Invalid("This role template is inactive.");
        var hospitalIds = (request.HospitalIds ?? new()).Distinct().ToList();
        if (hospitalIds.Count == 0) throw AppException.Invalid("Select at least one hospital.");

        var hospitals = await _db.Hospitals.IgnoreQueryFilters().AsNoTracking().Where(h => hospitalIds.Contains(h.Id) && !h.IsDeleted).Select(h => new { h.Id, h.Name }).ToListAsync(ct);
        if (hospitals.Count != hospitalIds.Count) throw AppException.NotFound("One or more hospitals were not found.");

        var permissions = await _db.Permissions.Where(p => p.IsActive && template.PermissionCodes.Contains(p.Code)).ToListAsync(ct);
        var released = await _db.HospitalModules.AsNoTracking().Where(m => hospitalIds.Contains(m.HospitalId) && m.IsEnabled).Select(m => new { m.HospitalId, m.ModuleKey }).ToListAsync(ct);
        var existing = await _db.Roles.IgnoreQueryFilters().AsNoTracking()
            .Where(r => hospitalIds.Contains(r.HospitalId) && !r.IsDeleted && r.NormalizedName == template.NormalizedName).Select(r => r.HospitalId).ToListAsync(ct);

        var results = new List<ApplyTemplateResultDto>();
        foreach (var h in hospitals.OrderBy(h => h.Name))
        {
            if (existing.Contains(h.Id)) { results.Add(new() { HospitalId = h.Id, HospitalName = h.Name, Status = "exists" }); continue; }
            var active = ModuleCatalog.ActiveGroups(released.Where(r => r.HospitalId == h.Id).Select(r => r.ModuleKey));
            var allowed = permissions.Where(p => ModuleCatalog.PermissionAllowed(p.Code, p.Module, active)).ToList();
            var role = new Role
            {
                HospitalId = h.Id, Name = template.Name, NormalizedName = template.NormalizedName,
                Description = template.Description, IsActive = true,
            };
            _db.Roles.Add(role);
            foreach (var p in allowed)
                _db.RolePermissions.Add(new RolePermission { HospitalId = h.Id, RoleId = role.Id, PermissionId = p.Id, GrantedByUserId = _user.UserId });
            _audit.Record("roletemplate.applied", nameof(Role), role.Id.ToString(), new { template = template.Name, granted = allowed.Count, notReleased = permissions.Count - allowed.Count }, h.Id);
            results.Add(new() { HospitalId = h.Id, HospitalName = h.Name, Status = "created", Granted = allowed.Count, NotReleased = template.PermissionCodes.Length - allowed.Count });
        }
        await _db.SaveChangesAsync(ct);
        foreach (var r in results.Where(r => r.Status == "created")) _changed.AccessChanged(r.HospitalId);
        return results;
    }

    public async Task<List<CreationRoleDto>> ListPlatformRolesAsync(CancellationToken ct = default)
    {
        await PlatformRoleDirectory.EnsureBuiltInsAsync(_db, ct);
        var rows = await _db.PlatformRoles.AsNoTracking().OrderByDescending(r => r.IsSystem).ThenBy(r => r.Name).ToListAsync(ct);
        var names = rows.Select(r => r.Name).ToList();
        var counts = await _db.Users.IgnoreQueryFilters().AsNoTracking().Where(u => u.IsPlatformAdmin && !u.IsDeleted && u.PlatformRole != null && names.Contains(u.PlatformRole))
            .GroupBy(u => u.PlatformRole!).Select(g => new { Role = g.Key, N = g.Count() }).ToListAsync(ct);
        return rows.Select(r => Map(r, counts.FirstOrDefault(c => c.Role == r.Name)?.N ?? 0)).ToList();
    }

    private async Task EnsureActorHoldsAsync(IEnumerable<string> codes, CancellationToken ct)
    {
        var actorId = _user.UserId;
        var json = actorId == null ? null : await _db.Users.IgnoreQueryFilters().AsNoTracking().Where(u => u.Id == actorId.Value && u.IsPlatformAdmin && u.IsActive && !u.IsDeleted).Select(u => u.PlatformPermissionsJson).FirstOrDefaultAsync(ct);
        var held = PlatformPermissions.ParseStored(json);
        var notHeld = codes.FirstOrDefault(c => !held.Contains(c));
        if (notHeld != null) throw AppException.Http(403, new { message = $"You cannot grant '{notHeld}' because you do not hold it." });
    }

    public async Task<CreationRoleDto> CreatePlatformRoleAsync(SaveCreationRoleRequest request, CancellationToken ct = default)
    {
        await PlatformRoleDirectory.EnsureBuiltInsAsync(_db, ct);
        var (name, normalized) = ValidateName(request.Name);
        var codes = ValidateCodes(request.Permissions, PlatformPermissions.IsKnownPermission, "platform");
        if (await _db.PlatformRoles.AnyAsync(r => r.NormalizedName == normalized, ct))
            throw AppException.Conflict("ROLE_NAME_TAKEN", "A platform role with this name already exists.");
        await EnsureActorHoldsAsync(codes, ct);
        var row = new PlatformRole
        {
            Name = name, NormalizedName = normalized, Description = request.Description?.Trim(), Responsibilities = ValidateResponsibilities(request.Responsibilities),
            PermissionCodes = codes, IsActive = request.IsActive ?? true, UpdatedBy = Actor,
        };
        _db.PlatformRoles.Add(row);
        _audit.Record("platformrole.created", nameof(PlatformRole), row.Id.ToString(), new { row.Name, Permissions = codes });
        await _db.SaveChangesAsync(ct);
        return Map(row, 0);
    }

    public async Task<CreationRoleDto> UpdatePlatformRoleAsync(Guid id, SaveCreationRoleRequest request, CancellationToken ct = default)
    {
        var row = await _db.PlatformRoles.FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw AppException.NotFound("Platform role not found.");
        var owner = row.Name == PlatformPermissions.OwnerRole;
        if (row.IsSystem)
        {
            if (request.Name != null && !string.Equals(request.Name.Trim(), row.Name, StringComparison.Ordinal))
                throw AppException.Invalid("A built-in role cannot be renamed.");
            if (request.IsActive == false) throw AppException.Invalid("A built-in role cannot be deactivated.");
            if (owner && request.Permissions != null && !request.Permissions.ToHashSet().SetEquals(row.PermissionCodes))
                throw AppException.Invalid("The Platform Owner always holds every platform permission.");
        }
        else
        {
            var (name, normalized) = ValidateName(request.Name ?? row.Name);
            if (await _db.PlatformRoles.AnyAsync(r => r.NormalizedName == normalized && r.Id != id, ct))
                throw AppException.Conflict("ROLE_NAME_TAKEN", "A platform role with this name already exists.");
            if (name != row.Name && await _db.Users.IgnoreQueryFilters().AnyAsync(u => u.IsPlatformAdmin && !u.IsDeleted && u.PlatformRole == row.Name, ct))
                throw AppException.Invalid("This role is assigned to administrators and cannot be renamed.");
            row.Name = name; row.NormalizedName = normalized;
            if (request.IsActive.HasValue) row.IsActive = request.IsActive.Value;
        }
        if (request.Description != null) row.Description = request.Description.Trim();
        if (request.Responsibilities != null) row.Responsibilities = ValidateResponsibilities(request.Responsibilities);
        if (request.Permissions != null && !owner)
        {
            var codes = ValidateCodes(request.Permissions, PlatformPermissions.IsKnownPermission, "platform");
            await EnsureActorHoldsAsync(codes.Except(row.PermissionCodes), ct);
            row.PermissionCodes = codes;
        }
        row.UpdatedAtUtc = DateTime.UtcNow; row.UpdatedBy = Actor;
        _audit.Record("platformrole.updated", nameof(PlatformRole), row.Id.ToString(), new { row.Name, row.IsActive, Permissions = row.PermissionCodes });
        await _db.SaveChangesAsync(ct);
        var inUse = await _db.Users.IgnoreQueryFilters().CountAsync(u => u.IsPlatformAdmin && !u.IsDeleted && u.PlatformRole == row.Name, ct);
        return Map(row, inUse);
    }

    public async Task DeletePlatformRoleAsync(Guid id, CancellationToken ct = default)
    {
        var row = await _db.PlatformRoles.FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw AppException.NotFound("Platform role not found.");
        if (row.IsSystem) throw AppException.Invalid("A built-in role cannot be deleted.");
        if (await _db.Users.IgnoreQueryFilters().AnyAsync(u => u.IsPlatformAdmin && !u.IsDeleted && u.PlatformRole == row.Name, ct))
            throw AppException.Invalid("This role is assigned to administrators. Move them to another role first.");
        _db.PlatformRoles.Remove(row);
        _audit.Record("platformrole.deleted", nameof(PlatformRole), row.Id.ToString(), new { row.Name });
        await _db.SaveChangesAsync(ct);
    }
}
