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
[Route("api/v1/doctors")]
[Authorize]
public class DoctorsController : ControllerBase
{
    private readonly DoctorsService _service;

    public DoctorsController(DoctorsService service) => _service = service;

    [RequirePermission(Permissions.DoctorsRead)]
    [HttpGet]
    public async Task<ActionResult> GetDoctors([FromQuery] DoctorListQuery query, [FromQuery] int? page)
    {
        if (!page.HasValue) return Ok(await _service.GetDoctors());
        query.Page = page.Value;
        return Ok(await _service.GetDoctorPage(query));
    }

    [RequirePermission(Permissions.DoctorsRead)]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<DoctorDto>> GetDoctor(Guid id) => Ok(await _service.GetDoctor(id));

    [RequirePermission(Permissions.DoctorsRead)]
    [HttpGet("{id:guid}/history")]
    public async Task<ActionResult<PatientHistoryDto>> GetDoctorHistory(Guid id, [FromServices] DoctorHistoryService history) => Ok(await history.Get(id));

    [HttpPost]
    [RequirePermission(Permissions.DoctorsManage)]
    public async Task<ActionResult<DoctorDto>> CreateDoctor([FromBody] CreateDoctorRequest request) => StatusCode(201, await _service.CreateDoctor(request));

    [HttpPost("{id}/tariffs")]
    [RequirePermission(Permissions.DoctorsManage)]
    public async Task<ActionResult<DoctorTariffScheduleDto>> UpdateTariff(Guid id, [FromBody] UpdateDoctorTariffRequest request) => Ok(await _service.UpdateTariff(id, request));

    [RequirePermission(Permissions.DoctorsRead)]
    [HttpGet("{id}/tariffs")]
    public async Task<ActionResult<List<DoctorTariffScheduleDto>>> GetTariffHistory(Guid id) => Ok(await _service.GetTariffHistory(id));

    [HttpPut("{id}")]
    [RequirePermission(Permissions.DoctorsManage)]
    public async Task<ActionResult<DoctorDto>> UpdateDoctor(Guid id, [FromBody] UpdateDoctorRequest request) => Ok(await _service.UpdateDoctor(id, request));
}
