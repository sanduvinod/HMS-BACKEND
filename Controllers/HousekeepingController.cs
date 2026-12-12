using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using HMS.API.Security;
using HMS.Application.DTOs;
using HMS.Application.Security;
using HMS.Application.Services;

namespace HMS.API.Controllers;

[ApiController]
[Route("api/v1/housekeeping")]
public class HousekeepingController : ControllerBase
{
    private readonly HousekeepingService _service;
    public HousekeepingController(HousekeepingService service) => _service = service;

    [HttpGet("tasks")]
    [RequirePermission(Permissions.HousekeepingRead)]
    public async Task<ActionResult> GetTasks([FromQuery] HousekeepingTaskQuery query, [FromQuery] bool paged = false)
        => paged ? Ok(await _service.GetTaskPage(query)) : Ok(await _service.GetTasks());

    [HttpGet("staff")]
    [RequirePermission(Permissions.HousekeepingRead)]
    public async Task<ActionResult<List<HousekeepingStaffDto>>> GetStaff() => Ok(await _service.GetStaff());

    [HttpPost("tasks")]
    [RequirePermission(Permissions.HousekeepingWrite)]
    public async Task<ActionResult<HousekeepingTaskDto>> Create([FromBody] CreateHousekeepingTaskRequest request) => StatusCode(201, await _service.Create(request));

    [HttpPut("tasks/{id:guid}/assignee")]
    [RequirePermission(Permissions.HousekeepingWrite)]
    public async Task<ActionResult<HousekeepingTaskDto>> Assign(Guid id, [FromBody] AssignHousekeepingTaskRequest request) => Ok(await _service.Assign(id, request));

    [HttpPost("tasks/{id:guid}/start")]
    [RequirePermission(Permissions.HousekeepingWrite)]
    public async Task<ActionResult<HousekeepingTaskDto>> Start(Guid id) => Ok(await _service.Start(id));

    [HttpPut("tasks/{id:guid}/checks")]
    [RequirePermission(Permissions.HousekeepingWrite)]
    public async Task<ActionResult<HousekeepingTaskDto>> UpdateChecks(Guid id, [FromBody] UpdateHousekeepingChecksRequest request) => Ok(await _service.UpdateChecks(id, request));

    [HttpPost("tasks/{id:guid}/photos/{kind}")]
    [RequirePermission(Permissions.HousekeepingWrite)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<ActionResult<HousekeepingTaskDto>> AttachPhoto(Guid id, string kind, IFormFile file)
    {
        if (file == null) return BadRequest(new { message = "Choose a JPEG, PNG or WebP image up to 5 MB." });
        await using var stream = file.OpenReadStream();
        return Ok(await _service.AttachPhoto(id, kind, stream, file.Length, file.FileName));
    }

    [HttpDelete("tasks/{id:guid}/photos/{kind}")]
    [RequirePermission(Permissions.HousekeepingWrite)]
    public async Task<ActionResult<HousekeepingTaskDto>> RemovePhoto(Guid id, string kind) => Ok(await _service.RemovePhoto(id, kind));

    [HttpGet("tasks/{id:guid}/photos/{kind}")]
    [RequirePermission(Permissions.HousekeepingRead)]
    public async Task<IActionResult> ReadPhoto(Guid id, string kind)
    {
        var photo = await _service.ReadPhoto(id, kind);
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(photo.Content, photo.ContentType);
    }

    [HttpPost("tasks/{id:guid}/submit")]
    [RequirePermission(Permissions.HousekeepingWrite)]
    public async Task<ActionResult<HousekeepingTaskDto>> Submit(Guid id) => Ok(await _service.Submit(id));

    [HttpPost("tasks/{id:guid}/review")]
    [RequirePermission(Permissions.HousekeepingReview)]
    public async Task<ActionResult<HousekeepingTaskDto>> Review(Guid id, [FromBody] ReviewHousekeepingTaskRequest request) => Ok(await _service.Review(id, request));
}
