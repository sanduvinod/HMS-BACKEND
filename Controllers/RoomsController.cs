using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using HMS.Application.Common.Interfaces;
using HMS.API.Security;
using HMS.Application.DTOs;
using HMS.Application.Security;
using HMS.Domain.Entities;
using HMS.Application.Services;
using HMS.Application.Common;

namespace HMS.API.Controllers;

[ApiController]
[Route("api/v1/rooms")]
[Authorize]
public class RoomsController : ControllerBase
{
    private readonly RoomsService _service;

    public RoomsController(RoomsService service) => _service = service;

    [RequirePermission(Permissions.RoomsRead)]
    [HttpGet("tiers")]
    public ActionResult<List<RoomTierPricingDto>> GetDefaultTiers() => Ok(_service.GetDefaultTiers());

    [HttpGet]
    [RequirePermission(Permissions.RoomsRead)]
    public async Task<ActionResult<List<RoomDto>>> GetRooms(
    [FromQuery] string? roomType = null, 
    [FromQuery] string? floor = null,
    [FromQuery] string? tier = null) => Ok(await _service.GetRooms(roomType, floor, tier));

    [HttpPost]
    [RequirePermission(Permissions.RoomsManage)]
    public async Task<ActionResult<RoomDto>> CreateRoom([FromBody] CreateRoomRequest request) => StatusCode(201, await _service.CreateRoom(request));

    [HttpPost("bulk")]
    [RequirePermission(Permissions.RoomsManage)]
    public async Task<ActionResult<BulkCreateRoomsResultDto>> BulkCreateRooms([FromBody] BulkCreateRoomsRequest request) => Ok(await _service.BulkCreateRooms(request));

    [HttpPut("{id}")]
    [RequirePermission(Permissions.RoomsManage)]
    public async Task<ActionResult<RoomDto>> UpdateRoom(Guid id, [FromBody] CreateRoomRequest request) => Ok(await _service.UpdateRoom(id, request));
}
