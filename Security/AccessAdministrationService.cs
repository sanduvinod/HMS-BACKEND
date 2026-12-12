using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HMS.Application.Common;
using HMS.Application.Common.Interfaces;
using HMS.Application.DTOs;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HMS.Application.Security;

public interface IAccessAdministrationService
{
    Task<IReadOnlyList<PermissionDto>> ListPermissionsAsync(CancellationToken ct = default);
    Task<List<RoleDto>> ListRolesAsync(CancellationToken ct = default);
    Task<RoleDto> GetRoleAsync(Guid roleId, CancellationToken ct = default);
    Task<RoleDto> CreateRoleAsync(SaveRoleRequest request, CancellationToken ct = default);
    Task<RoleDto> UpdateRoleAsync(Guid roleId, SaveRoleRequest request, CancellationToken ct = default);
    Task DeleteRoleAsync(Guid roleId, CancellationToken ct = default);
    Task<List<UserAccessDto>> ListUsersAsync(CancellationToken ct = default);
    Task<UserAccessDto> SetUserRolesAsync(Guid userId, SetUserRolesRequest request, CancellationToken ct = default);
    Task<List<AuditEventDto>> ListAuditAsync(int take, DateTime? beforeUtc, CancellationToken ct = default);
    Task<IssuedCredentialsDto> CreateLoginForEmployeeAsync(Guid employeeId, CreateLoginRequest request, CancellationToken ct = default);
    Task<IssuedCredentialsDto> ResetPasswordAsync(Guid userId, CancellationToken ct = default);
}

public sealed class AccessAdministrationService : IAccessAdministrationService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditLog _audit;
    private readonly AccessAdministratorGuard _guard;
    private readonly IAccessChangeNotifier _accessChanged;
    private readonly IPasswordService _passwords;
    private readonly IEmailService _email;

    public AccessAdministrationService(IAppDbContext db, ICurrentUserService currentUser, IAuditLog audit,
        AccessAdministratorGuard guard, IAccessChangeNotifier accessChanged, IPasswordService passwords, IEmailService email)
    {
        _passwords = passwords;
        _email = email;
        _db = db;
        _currentUser = currentUser;
        _audit = audit;
        _guard = guard;
        _accessChanged = accessChanged;
    }

    private Guid HospitalId => _currentUser.HospitalId
        ?? throw AppException.Forbidden("A hospital account is required.");

    private async Task<ISet<string>> ActiveGroupsAsync(Guid hospitalId, CancellationToken ct)
    {
        var released = await _db.HospitalModules.AsNoTracking()
            .Where(m => m.HospitalId == hospitalId && m.IsEnabled).Select(m => m.ModuleKey).ToListAsync(ct);
        return ModuleCatalog.ActiveGroups(released);
    }

    public async Task<IReadOnlyList<PermissionDto>> ListPermissionsAsync(CancellationToken ct = default)
    {
        var active = await ActiveGroupsAsync(HospitalId, ct);
        return PermissionCatalog.All.Where(p => ModuleCatalog.PermissionAllowed(p.Code, p.Module, active))
            .Select(p => new PermissionDto { Code = p.Code, Module = p.Module, Name = p.Name, Description = p.Description })
            .ToList();
    }

    private static bool Allowed(string code, ISet<string> active) => ModuleCatalog.PermissionAllowed(code, PermissionCatalog.GroupOfCode(code), active);

    private async Task EnsureReleasedAsync(Guid hospitalId, IEnumerable<string> codes, CancellationToken ct)
    {
        var active = await ActiveGroupsAsync(hospitalId, ct);
        var blocked = codes.Where(c => !Allowed(c, active)).ToList();
        if (blocked.Count > 0)
            throw AppException.Invalid($"Not available to this hospital yet: {string.Join(", ", blocked)}. Ask the platform administrator to release the module.");
    }

    private async Task<List<RoleDto>> HideUnreleasedAsync(Guid hospitalId, List<RoleDto> roles, CancellationToken ct)
    {
        var active = await ActiveGroupsAsync(hospitalId, ct);
        foreach (var r in roles) r.Permissions = r.Permissions.Where(c => Allowed(c, active)).ToList();
        return roles;
    }

    public async Task<List<RoleDto>> ListRolesAsync(CancellationToken ct = default)
    {
        var hospitalId = HospitalId;
        return await HideUnreleasedAsync(hospitalId, await RoleQuery(hospitalId).OrderBy(r => r.Name).ToListAsync(ct), ct);
    }

    public async Task<RoleDto> GetRoleAsync(Guid roleId, CancellationToken ct = default)
    {
        var hospitalId = HospitalId;
        var role = await RoleQuery(hospitalId).FirstOrDefaultAsync(r => r.Id == roleId, ct)
                   ?? throw AppException.NotFound("Role not found.");
        return (await HideUnreleasedAsync(hospitalId, new List<RoleDto> { role }, ct))[0];
    }

    private IQueryable<RoleDto> RoleQuery(Guid hospitalId) => _db.Roles
        .Where(r => r.HospitalId == hospitalId && !r.IsDeleted)
        .Select(r => new RoleDto
        {
            Id = r.Id,
            Name = r.Name,
            Description = r.Description,
            IsActive = r.IsActive,
            IsSystem = r.IsSystem,
            Version = r.RowVersion,
            UserCount = r.Users.Count(u => u.HospitalId == hospitalId),
            Permissions = r.Permissions.Where(p => p.Permission.IsActive).Select(p => p.Permission.Code).OrderBy(c => c).ToList()
        });

    public async Task<RoleDto> CreateRoleAsync(SaveRoleRequest request, CancellationToken ct = default)
    {
        var hospitalId = HospitalId;
        var (name, normalized) = ValidateName(request.Name);
        var codes = ValidateCodes(request.Permissions);
        await EnsureReleasedAsync(hospitalId, codes, ct);

        var roleId = await _guard.RunAsync(hospitalId, async () =>
        {
            await EnsureNameFreeAsync(hospitalId, normalized, null, ct);
            var role = new Role
            {
                Id = Guid.NewGuid(),
                HospitalId = hospitalId,
                Name = name,
                NormalizedName = normalized,
                Description = request.Description?.Trim(),
                IsActive = request.IsActive ?? true
            };
            _db.Roles.Add(role);
            await AddPermissionsAsync(role, codes, ct);
            _audit.Record("role.created", nameof(Role), role.Id.ToString(), new { role.Name, role.IsActive, Permissions = codes });
            return role.Id;
        }, ct);

        _accessChanged.AccessChanged(hospitalId);
        return await GetRoleAsync(roleId, ct);
    }

    public async Task<RoleDto> UpdateRoleAsync(Guid roleId, SaveRoleRequest request, CancellationToken ct = default)
    {
        var hospitalId = HospitalId;
        var (name, normalized) = ValidateName(request.Name);
        var codes = ValidateCodes(request.Permissions);
        await EnsureReleasedAsync(hospitalId, codes, ct);
        var activeGroups = await ActiveGroupsAsync(hospitalId, ct);

        await _guard.RunAsync(hospitalId, async () =>
        {
            var role = await _db.Roles.Include(r => r.Permissions).ThenInclude(p => p.Permission)
                .FirstOrDefaultAsync(r => r.Id == roleId && r.HospitalId == hospitalId && !r.IsDeleted, ct)
                ?? throw AppException.NotFound("Role not found.");
            if (request.Version.HasValue && request.Version.Value != role.RowVersion)
                throw AppException.Conflict("ROLE_CHANGED", "This role was changed by someone else. Reload and try again.");

            await EnsureNameFreeAsync(hospitalId, normalized, role.Id, ct);
            var before = new { role.Name, role.IsActive, Permissions = role.Permissions.Select(p => p.Permission.Code).OrderBy(c => c).ToList() };

            role.Name = name;
            role.NormalizedName = normalized;
            role.Description = request.Description?.Trim();
            role.IsActive = request.IsActive ?? role.IsActive;

            var wanted = new HashSet<string>(codes, StringComparer.Ordinal);
            foreach (var link in role.Permissions.Where(p => !wanted.Contains(p.Permission.Code) && Allowed(p.Permission.Code, activeGroups)).ToList())
                _db.RolePermissions.Remove(link);
            var existing = role.Permissions.Select(p => p.Permission.Code).ToHashSet(StringComparer.Ordinal);
            await AddPermissionsAsync(role, codes.Where(c => !existing.Contains(c)).ToList(), ct);

            _audit.Record("role.updated", nameof(Role), role.Id.ToString(), new { Before = before, After = new { role.Name, role.IsActive, Permissions = codes } });
            return role.Id;
        }, ct);

        _accessChanged.AccessChanged(hospitalId);
        return await GetRoleAsync(roleId, ct);
    }

    public async Task DeleteRoleAsync(Guid roleId, CancellationToken ct = default)
    {
        var hospitalId = HospitalId;
        await _guard.RunAsync(hospitalId, async () =>
        {
            var role = await _db.Roles.Include(r => r.Users)
                .FirstOrDefaultAsync(r => r.Id == roleId && r.HospitalId == hospitalId && !r.IsDeleted, ct)
                ?? throw AppException.NotFound("Role not found.");
            if (role.IsSystem)
                throw AppException.Conflict("SYSTEM_ROLE", "The hospital administrator role cannot be deleted. Edit it or deactivate it instead.");

            var removedUsers = role.Users.Select(u => u.UserId).ToList();
            _db.UserRoles.RemoveRange(role.Users);
            _db.Roles.Remove(role);
            _audit.Record("role.deleted", nameof(Role), role.Id.ToString(), new { role.Name, RemovedFromUsers = removedUsers });
            return role.Id;
        }, ct);
        _accessChanged.AccessChanged(hospitalId);
    }

    public async Task<List<UserAccessDto>> ListUsersAsync(CancellationToken ct = default)
    {
        var hospitalId = HospitalId;
        return await UserQuery(hospitalId).OrderBy(u => u.Username).ToListAsync(ct);
    }

    private IQueryable<UserAccessDto> UserQuery(Guid hospitalId) => _db.Users
        .Where(u => u.HospitalId == hospitalId && !u.IsDeleted && !u.IsPlatformAdmin)
        .Select(u => new UserAccessDto
        {
            UserId = u.Id,
            Username = u.Username,
            Email = u.Email,
            IsActive = u.IsActive,
            EmployeeCode = u.Employee != null ? u.Employee.EmployeeCode : null,
            EmployeeName = u.Employee != null ? u.Employee.FirstName + " " + u.Employee.LastName : null,
            Roles = u.Roles.Where(r => r.HospitalId == hospitalId && !r.Role.IsDeleted)
                .Select(r => new RoleRefDto { Id = r.RoleId, Name = r.Role.Name, IsActive = r.Role.IsActive })
                .OrderBy(r => r.Name).ToList()
        });

    public async Task<UserAccessDto> SetUserRolesAsync(Guid userId, SetUserRolesRequest request, CancellationToken ct = default)
    {
        var hospitalId = HospitalId;
        var wanted = (request.RoleIds ?? new List<Guid>()).Distinct().ToList();

        await _guard.RunAsync(hospitalId, async () =>
        {
            var user = await _db.Users.Include(u => u.Roles)
                .FirstOrDefaultAsync(u => u.Id == userId && u.HospitalId == hospitalId && !u.IsDeleted && !u.IsPlatformAdmin, ct)
                ?? throw AppException.NotFound("User not found.");

            var roles = await _db.Roles
                .Where(r => wanted.Contains(r.Id) && r.HospitalId == hospitalId && !r.IsDeleted)
                .Select(r => new { r.Id, r.Name, r.IsActive })
                .ToListAsync(ct);
            if (roles.Count != wanted.Count)
                throw AppException.Invalid("One or more roles do not exist in this hospital.");
            if (roles.Any(r => !r.IsActive))
                throw AppException.Invalid("Inactive roles cannot be assigned.");

            var before = user.Roles.Select(r => r.RoleId).ToList();
            foreach (var link in user.Roles.Where(r => !wanted.Contains(r.RoleId)).ToList())
                _db.UserRoles.Remove(link);
            foreach (var roleId in wanted.Where(id => !before.Contains(id)))
                _db.UserRoles.Add(new UserRole { HospitalId = hospitalId, UserId = user.Id, RoleId = roleId, AssignedByUserId = _currentUser.UserId });

            _audit.Record("user.roles_changed", nameof(User), user.Id.ToString(), new { Before = before, After = wanted });
            return user.Id;
        }, ct);

        _accessChanged.AccessChanged(hospitalId);
        return await UserQuery(hospitalId).FirstAsync(u => u.UserId == userId, ct);
    }

    public async Task<List<AuditEventDto>> ListAuditAsync(int take, DateTime? beforeUtc, CancellationToken ct = default)
    {
        var hospitalId = HospitalId;
        take = Math.Clamp(take, 1, 200);
        var query = _db.AuditEvents.Where(a => a.HospitalId == hospitalId);
        if (beforeUtc.HasValue) query = query.Where(a => a.OccurredAtUtc < beforeUtc.Value);
        return await query.OrderByDescending(a => a.OccurredAtUtc).Take(take)
            .Select(a => new AuditEventDto
            {
                Id = a.Id,
                OccurredAtUtc = a.OccurredAtUtc,
                ActorUserId = a.ActorUserId,
                ActorUsername = _db.Users.IgnoreQueryFilters().Where(u => u.Id == a.ActorUserId).Select(u => u.Username).FirstOrDefault(),
                Action = a.Action,
                EntityType = a.EntityType,
                EntityId = a.EntityId,
                DetailsJson = a.DetailsJson
            }).ToListAsync(ct);
    }

    public async Task<IssuedCredentialsDto> CreateLoginForEmployeeAsync(Guid employeeId, CreateLoginRequest request, CancellationToken ct = default)
    {
        var hospitalId = HospitalId;
        var employee = await _db.Employees.FirstOrDefaultAsync(e => e.Id == employeeId && e.HospitalId == hospitalId && !e.IsDeleted, ct)
            ?? throw AppException.NotFound("Staff member not found.");
        if (employee.UserId.HasValue)
            throw AppException.Conflict("LOGIN_EXISTS", "This staff member already has a login. Change their roles or reset the password instead.");
        if (!employee.IsActive)
            throw AppException.Invalid("Activate the staff member before creating a login.");
        var roleIds = (request.RoleIds ?? new List<Guid>()).Distinct().ToList();
        if (roleIds.Count == 0)
            throw AppException.Invalid("Choose at least one role for the new login.");
        var validRoles = await _db.Roles.CountAsync(r => roleIds.Contains(r.Id) && r.HospitalId == hospitalId && !r.IsDeleted && r.IsActive, ct);
        if (validRoles != roleIds.Count)
            throw AppException.Invalid("One or more roles do not exist or are inactive in this hospital.");

        var baseName = (employee.EmployeeCode ?? "user").ToLowerInvariant().Replace("-", "_");
        var username = baseName;
        for (var n = 2; await _db.Users.IgnoreQueryFilters().AnyAsync(u => u.Username.ToLower() == username.ToLower(), ct); n++)
            username = $"{baseName}_{n}";
        var temporary = TemporaryPasswords.New();
        var user = new User
        {
            Id = Guid.NewGuid(), HospitalId = hospitalId, Username = username,
            Email = string.IsNullOrWhiteSpace(employee.Email) ? $"{username}@hospital.local" : employee.Email!,
            Phone = employee.Phone, MustChangePassword = true, IsActive = true, PasswordHash = _passwords.HashPassword(temporary)
        };
        _db.Users.Add(user);
        employee.UserId = user.Id;
        foreach (var roleId in roleIds)
            _db.UserRoles.Add(new UserRole { HospitalId = hospitalId, UserId = user.Id, RoleId = roleId, AssignedByUserId = _currentUser.UserId });
        _audit.Record("user.login_created", nameof(User), user.Id.ToString(), new { employee.EmployeeCode, user.Username, Roles = roleIds });
        await _db.SaveChangesAsync(ct);
        _accessChanged.AccessChanged(hospitalId);
        var issued = new IssuedCredentialsDto { UserId = user.Id, Username = user.Username, TemporaryPassword = temporary };
        await EmailCredentialsAsync(issued, user, $"{employee.FirstName} {employee.LastName}".Trim(), isReset: false, ct);
        return issued;
    }

    private async Task EmailCredentialsAsync(IssuedCredentialsDto issued, User user, string staffName, bool isReset, CancellationToken ct)
    {
        var to = user.Email?.Trim();
        if (string.IsNullOrWhiteSpace(to) || to.EndsWith("@hospital.local", StringComparison.OrdinalIgnoreCase) || !to.Contains('@'))
            return;
        var hospitalName = await _db.Hospitals.IgnoreQueryFilters()
            .Where(h => h.Id == user.HospitalId).Select(h => h.Name).FirstOrDefaultAsync(ct) ?? "Hospital";
        var result = await _email.SendStaffCredentialsAsync(to, hospitalName, staffName, user.Username, issued.TemporaryPassword, _email.AppUrl("/login"), isReset);
        issued.EmailSent = result.Success && !(result.MessageId ?? "").StartsWith("DEV-");
        issued.EmailedTo = issued.EmailSent ? to : null;
        _audit.Record(isReset ? "user.password_reset_emailed" : "user.login_emailed", nameof(User), user.Id.ToString(),
            new { user.Username, Delivered = result.Success, Error = result.Success ? null : result.ErrorMessage });
        await _db.SaveChangesAsync(ct);
    }

    public async Task<IssuedCredentialsDto> ResetPasswordAsync(Guid userId, CancellationToken ct = default)
    {
        var hospitalId = HospitalId;
        if (userId == _currentUser.UserId)
            throw AppException.Invalid("Use Change password for your own account.");
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.HospitalId == hospitalId && !u.IsDeleted && !u.IsPlatformAdmin, ct)
            ?? throw AppException.NotFound("User not found.");
        var temporary = TemporaryPasswords.New();
        user.PasswordHash = _passwords.HashPassword(temporary);
        user.MustChangePassword = true;
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        _audit.Record("user.password_reset", nameof(User), user.Id.ToString(), new { user.Username });
        await _db.SaveChangesAsync(ct);
        _accessChanged.AccessChanged(hospitalId);
        var issued = new IssuedCredentialsDto { UserId = user.Id, Username = user.Username, TemporaryPassword = temporary };
        var staffName = await _db.Employees.Where(e => e.UserId == user.Id).Select(e => e.FirstName + " " + e.LastName).FirstOrDefaultAsync(ct);
        await EmailCredentialsAsync(issued, user, staffName?.Trim() ?? user.FullName ?? user.Username, isReset: true, ct);
        return issued;
    }

    private async Task AddPermissionsAsync(Role role, IReadOnlyCollection<string> codes, CancellationToken ct)
    {
        if (codes.Count == 0) return;
        var permissions = await _db.Permissions.Where(p => codes.Contains(p.Code) && p.IsActive).ToListAsync(ct);
        if (permissions.Count != codes.Count)
            throw new InvalidOperationException("Permission catalogue is not seeded. Restart the API so it can sync permissions.");
        foreach (var permission in permissions)
            _db.RolePermissions.Add(new RolePermission
            {
                HospitalId = role.HospitalId, RoleId = role.Id, PermissionId = permission.Id, GrantedByUserId = _currentUser.UserId
            });
    }

    private async Task EnsureNameFreeAsync(Guid hospitalId, string normalized, Guid? exceptRoleId, CancellationToken ct)
    {
        if (await _db.Roles.AnyAsync(r => r.HospitalId == hospitalId && !r.IsDeleted && r.NormalizedName == normalized && r.Id != exceptRoleId, ct))
            throw AppException.Conflict("ROLE_NAME_TAKEN", "A role with this name already exists.");
    }

    private static (string Name, string Normalized) ValidateName(string? name)
    {
        var trimmed = (name ?? string.Empty).Trim();
        if (trimmed.Length < 2 || trimmed.Length > 100)
            throw AppException.Invalid("Role name must be 2 to 100 characters.");
        return (trimmed, trimmed.ToUpperInvariant());
    }

    private static List<string> ValidateCodes(IEnumerable<string>? codes)
    {
        var list = (codes ?? Enumerable.Empty<string>()).Select(c => (c ?? string.Empty).Trim()).Distinct(StringComparer.Ordinal).ToList();
        var unknown = list.Where(c => !PermissionCatalog.Contains(c)).ToList();
        if (unknown.Count > 0)
            throw AppException.Invalid($"Unknown permission(s): {string.Join(", ", unknown)}. Only permissions the application implements can be granted.");
        return list;
    }
}
