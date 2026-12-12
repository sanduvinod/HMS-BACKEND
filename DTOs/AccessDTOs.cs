using System;
using System.Collections.Generic;
using System.Linq;

namespace HMS.Application.DTOs;

public class PermissionDto
{
    public string Code { get; set; }
    public string Module { get; set; }
    public string Name { get; set; }
    public string Description { get; set; }
}

public class RoleDto
{
    public Guid Id { get; set; }
    public string Name { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public bool IsSystem { get; set; }
    public uint Version { get; set; }
    public int UserCount { get; set; }
    public List<string> Permissions { get; set; } = new();
    public List<string> Menus => HMS.Application.Security.NavigationCatalog.All
        .Where(m => !m.IsPlatformAdmin && m.ShowInSidebar && m.RequiredPermissions.Length > 0
                    && m.RequiredPermissions.Any(p => Permissions.Contains(p)))
        .OrderBy(m => m.SortOrder)
        .Select(m => m.Label)
        .ToList();
}

public class SaveRoleRequest
{
    public string Name { get; set; }
    public string? Description { get; set; }
    public bool? IsActive { get; set; }
    public List<string> Permissions { get; set; } = new();
    public uint? Version { get; set; }
}

public class RoleRefDto
{
    public Guid Id { get; set; }
    public string Name { get; set; }
    public bool IsActive { get; set; }
}

public class UserAccessDto
{
    public Guid UserId { get; set; }
    public string Username { get; set; }
    public string Email { get; set; }
    public bool IsActive { get; set; }
    public string? EmployeeCode { get; set; }
    public string? EmployeeName { get; set; }
    public List<RoleRefDto> Roles { get; set; } = new();
}

public class CreateLoginRequest
{
    public List<Guid> RoleIds { get; set; } = new();
}

public class IssuedCredentialsDto
{
    public Guid UserId { get; set; }
    public string Username { get; set; }
    public string TemporaryPassword { get; set; }
    public bool EmailSent { get; set; }
    public string? EmailedTo { get; set; }
}

public class SetUserRolesRequest
{
    public List<Guid> RoleIds { get; set; } = new();
}

public class AuditEventDto
{
    public Guid Id { get; set; }
    public DateTime OccurredAtUtc { get; set; }
    public Guid? ActorUserId { get; set; }
    public string? ActorUsername { get; set; }
    public string Action { get; set; }
    public string EntityType { get; set; }
    public string? EntityId { get; set; }
    public string? DetailsJson { get; set; }
}
