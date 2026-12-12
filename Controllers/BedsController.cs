using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using HMS.Application.Common.Interfaces;
using HMS.API.Security;
using HMS.Application.Common;
using HMS.Application.DTOs;
using HMS.Application.Security;
using HMS.Domain.Entities;
using HMS.Application.Services;

namespace HMS.API.Controllers;

[ApiController]
[Route("api/v1/beds")]
[Authorize]
public class BedsController : ControllerBase
{
    private readonly BedsService _service;

    public BedsController(BedsService service) => _service = service;

    [HttpGet("wards")]
    [RequirePermission(Permissions.BedsRead)]
    public async Task<ActionResult<List<WardDto>>> GetWards() => Ok(await _service.GetWards());

    [HttpPost("wards")]
    [RequirePermission(Permissions.BedsManage)]
    public async Task<ActionResult<WardDto>> CreateWard([FromBody] CreateWardRequest request) => Ok(await _service.CreateWard(request));

    [HttpGet]
    [RequirePermission(Permissions.BedsRead)]
    public async Task<ActionResult> GetBeds([FromQuery] BedListQuery query, [FromQuery] bool paged = false)
        => paged ? Ok(await _service.GetBedPage(query)) : Ok(await _service.GetBeds(query.WardId));

    [HttpGet("{id:guid}/history")]
    [RequirePermission(Permissions.BedsRead)]
    public async Task<ActionResult<PatientHistoryDto>> GetHistory(Guid id) => Ok(await _service.GetHistory(id));

    [HttpPost]
    [RequirePermission(Permissions.BedsManage)]
    public async Task<ActionResult<BedDto>> CreateBed([FromBody] CreateBedRequest request) => Ok(await _service.CreateBed(request));

    [HttpPut("{id}/status")]
    [RequirePermission(Permissions.BedsUpdateStatus)]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] UpdateBedStatusRequest request)
    {
        var result = await _service.UpdateStatus(id, request);
        return result is null ? NoContent() : Ok(result);
    }
}
