using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using HMS.API.Security;
using HMS.Application.Security;
using HMS.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace HMS.API.Controllers;

[ApiController]
[Route("api/v1/superadmin/creations")]
[RequirePlatformAdmin]
[RequirePlatformPermission(PlatformPermissions.AdminsManage)]
public class CreationsController : ControllerBase
{
    private readonly CreationsService _service;

    public CreationsController(CreationsService service) => _service = service;

    [HttpGet("catalog")]
    public async Task<ActionResult<CreationsCatalogDto>> Catalog() => Ok(await _service.CatalogAsync());

    [HttpGet("role-templates")]
    public async Task<ActionResult<List<CreationRoleDto>>> Templates() => Ok(await _service.ListTemplatesAsync());

    [HttpPost("role-templates")]
    public async Task<ActionResult<CreationRoleDto>> CreateTemplate([FromBody] SaveCreationRoleRequest request) => StatusCode(201, await _service.CreateTemplateAsync(request));

    [HttpPut("role-templates/{id:guid}")]
    public async Task<ActionResult<CreationRoleDto>> UpdateTemplate(Guid id, [FromBody] SaveCreationRoleRequest request) => Ok(await _service.UpdateTemplateAsync(id, request));

    [HttpDelete("role-templates/{id:guid}")]
    public async Task<IActionResult> DeleteTemplate(Guid id) { await _service.DeleteTemplateAsync(id); return NoContent(); }

    [HttpPost("role-templates/{id:guid}/apply")]
    public async Task<ActionResult<List<ApplyTemplateResultDto>>> Apply(Guid id, [FromBody] ApplyTemplateRequest request) => Ok(await _service.ApplyTemplateAsync(id, request));

    [HttpGet("platform-roles")]
    public async Task<ActionResult<List<CreationRoleDto>>> PlatformRoles() => Ok(await _service.ListPlatformRolesAsync());

    [HttpPost("platform-roles")]
    public async Task<ActionResult<CreationRoleDto>> CreatePlatformRole([FromBody] SaveCreationRoleRequest request) => StatusCode(201, await _service.CreatePlatformRoleAsync(request));

    [HttpPut("platform-roles/{id:guid}")]
    public async Task<ActionResult<CreationRoleDto>> UpdatePlatformRole(Guid id, [FromBody] SaveCreationRoleRequest request) => Ok(await _service.UpdatePlatformRoleAsync(id, request));

    [HttpDelete("platform-roles/{id:guid}")]
    public async Task<IActionResult> DeletePlatformRole(Guid id) { await _service.DeletePlatformRoleAsync(id); return NoContent(); }
}
