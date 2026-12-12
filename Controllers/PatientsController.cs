using System;
using System.Threading;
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
[Route("api/v1/patients")]
[Authorize]
public class PatientsController : ControllerBase
{
    private readonly PatientsService _service;

    public PatientsController(PatientsService service) => _service = service;

    [HttpGet]
    [RequirePermission(Permissions.PatientsRead)]
    public async Task<ActionResult> GetPatients([FromQuery] PatientListQuery query, CancellationToken ct, [FromQuery] int? page = null)
    {
        if (page is null) return Ok(await _service.GetPatients(query.Search, ct));
        query.Page = page.Value;
        return Ok(await _service.GetPatientPage(query, ct));
    }

    [HttpPost]
    [RequirePermission(Permissions.PatientsCreate)]
    public async Task<ActionResult<PatientDto>> CreatePatient([FromBody] CreatePatientRequest request) => StatusCode(201, await _service.CreatePatient(request));

    [HttpGet("{id}")]
    [RequirePermission(Permissions.PatientsRead)]
    public async Task<ActionResult<PatientDto>> GetPatientById(Guid id) => Ok(await _service.GetPatientById(id));

    [HttpGet("{id:guid}/history")]
    [RequirePermission(Permissions.PatientsRead)]
    public async Task<ActionResult<PatientHistoryDto>> GetPatientHistory(Guid id, [FromServices] PatientHistoryService history) => Ok(await history.Get(id));

    [HttpPut("{id}")]
    [RequirePermission(Permissions.PatientsUpdate)]
    public async Task<ActionResult<PatientDto>> UpdatePatient(Guid id, [FromBody] UpdatePatientRequest request) => Ok(await _service.UpdatePatient(id, request));

    [HttpDelete("{id}")]
    [RequirePermission(Permissions.PatientsDelete)]
    public async Task<IActionResult> DeletePatient(Guid id)
    {
        var result = await _service.DeletePatient(id);
        return result is null ? NoContent() : Ok(result);
    }
}
