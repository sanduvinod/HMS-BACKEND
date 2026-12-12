using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using HMS.API.Security;
using HMS.Application.Security;
using HMS.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HMS.API.Controllers;

[ApiController]
[Route("api/v1/notifications")]
[Authorize]
public class NotificationsController : ControllerBase
{
    private readonly NotificationsService _service;
    public NotificationsController(NotificationsService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<NotificationListDto>> List([FromQuery] bool unreadOnly = false, [FromQuery] string? module = null, [FromQuery] int take = 50) =>
        Ok(await _service.List(unreadOnly, module, take));

    [HttpGet("unread-count")]
    public async Task<ActionResult<object>> UnreadCount() => Ok(new { count = await _service.UnreadCount() });

    [HttpPost("read")]
    public async Task<ActionResult<object>> MarkRead([FromBody] MarkNotificationsReadRequest request) =>
        Ok(new { marked = await _service.MarkRead(request), unread = await _service.UnreadCount() });
}

[ApiController]
[Route("api/v1/floors")]
[Authorize]
public class FloorsController : ControllerBase
{
    private readonly FloorsService _service;
    public FloorsController(FloorsService service) => _service = service;

    [HttpGet]
    [RequirePermissionAny(Permissions.NursingRead, Permissions.FloorsManage)]
    public async Task<ActionResult<List<FloorDto>>> List() => Ok(await _service.ListFloors());

    [HttpPost]
    [RequirePermission(Permissions.FloorsManage)]
    public async Task<ActionResult<FloorDto>> Create([FromBody] SaveFloorRequest request) => StatusCode(201, await _service.SaveFloor(null, request));

    [HttpPut("{id:guid}")]
    [RequirePermission(Permissions.FloorsManage)]
    public async Task<ActionResult<FloorDto>> Update(Guid id, [FromBody] SaveFloorRequest request) => Ok(await _service.SaveFloor(id, request));

    [HttpGet("nurses")]
    [RequirePermissionAny(Permissions.NursingRead, Permissions.FloorsManage)]
    public async Task<ActionResult<List<NurseOptionDto>>> Nurses() => Ok(await _service.ListNurses());

    [HttpPost("{id:guid}/duty")]
    [RequirePermission(Permissions.NursingWrite)]
    public async Task<ActionResult<FloorDutyDto>> StartDuty(Guid id, [FromBody] StartDutyRequest request) => StatusCode(201, await _service.StartDuty(id, request));

    [HttpPost("{id:guid}/handover")]
    [RequirePermission(Permissions.NursingWrite)]
    public async Task<ActionResult<object>> Handover(Guid id, [FromBody] HandoverRequest request) => Ok(new { next = await _service.Handover(id, request) });

    [HttpGet("history")]
    [RequirePermissionAny(Permissions.NursingRead, Permissions.FloorsManage)]
    public async Task<ActionResult<List<FloorDutyDto>>> History([FromQuery] Guid? floorId = null, [FromQuery] int take = 100) =>
        Ok(await _service.History(floorId, take));
}
