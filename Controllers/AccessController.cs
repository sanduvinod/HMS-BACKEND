using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using HMS.API.Security;
using HMS.Application.DTOs;
using HMS.Application.Security;

namespace HMS.API.Controllers;

[ApiController]
[Route("api/v1/access")]
public class AccessController : ControllerBase
{
    private readonly IAccessAdministrationService _service;

    public AccessController(IAccessAdministrationService service) => _service = service;

    [RequirePermission(Permissions.RolesRead)]
    [HttpGet("permissions")]
    public async Task<ActionResult<IReadOnlyList<PermissionDto>>> GetPermissions(CancellationToken ct) => Ok(await _service.ListPermissionsAsync(ct));

    [RequirePermission(Permissions.RolesRead)]
    [HttpGet("roles")]
    public async Task<ActionResult<List<RoleDto>>> GetRoles(CancellationToken ct) => Ok(await _service.ListRolesAsync(ct));

    [RequirePermission(Permissions.RolesRead)]
    [HttpGet("roles/{id:guid}")]
    public async Task<ActionResult<RoleDto>> GetRole(Guid id, CancellationToken ct) => Ok(await _service.GetRoleAsync(id, ct));

    [RequirePermission(Permissions.RolesManage)]
    [HttpPost("roles")]
    public async Task<ActionResult<RoleDto>> CreateRole([FromBody] SaveRoleRequest request, CancellationToken ct)
    {
        var role = await _service.CreateRoleAsync(request, ct);
        return CreatedAtAction(nameof(GetRole), new { id = role.Id }, role);
    }

    [RequirePermission(Permissions.RolesManage)]
    [HttpPut("roles/{id:guid}")]
    public async Task<ActionResult<RoleDto>> UpdateRole(Guid id, [FromBody] SaveRoleRequest request, CancellationToken ct) =>
        Ok(await _service.UpdateRoleAsync(id, request, ct));

    [RequirePermission(Permissions.RolesManage)]
    [HttpDelete("roles/{id:guid}")]
    public async Task<IActionResult> DeleteRole(Guid id, CancellationToken ct)
    {
        await _service.DeleteRoleAsync(id, ct);
        return NoContent();
    }

    [RequirePermission(Permissions.UsersRead)]
    [HttpGet("users")]
    public async Task<ActionResult<List<UserAccessDto>>> GetUsers(CancellationToken ct) => Ok(await _service.ListUsersAsync(ct));

    [RequirePermission(Permissions.UsersManage)]
    [HttpPut("users/{userId:guid}/roles")]
    public async Task<ActionResult<UserAccessDto>> SetUserRoles(Guid userId, [FromBody] SetUserRolesRequest request, CancellationToken ct) =>
        Ok(await _service.SetUserRolesAsync(userId, request, ct));

    [RequirePermission(Permissions.AuditRead)]
    [HttpGet("audit")]
    public async Task<ActionResult<List<AuditEventDto>>> GetAudit([FromQuery] int take = 50, [FromQuery] DateTime? before = null, CancellationToken ct = default) =>
        Ok(await _service.ListAuditAsync(take, before, ct));

    [RequirePermission(Permissions.UsersManage)]
    [HttpPost("users/from-employee/{employeeId:guid}")]
    public async Task<ActionResult<IssuedCredentialsDto>> CreateLogin(Guid employeeId, [FromBody] CreateLoginRequest request, CancellationToken ct) =>
        StatusCode(201, await _service.CreateLoginForEmployeeAsync(employeeId, request, ct));

    [RequirePermission(Permissions.UsersManage)]
    [HttpPost("users/{userId:guid}/reset-password")]
    public async Task<ActionResult<IssuedCredentialsDto>> ResetPassword(Guid userId, CancellationToken ct) =>
        Ok(await _service.ResetPasswordAsync(userId, ct));
}
