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
[Route("api/v1/pharmacy/prescriptions")]
[Authorize]
public class PrescriptionsController : ControllerBase
{
    private readonly PrescriptionsService _service;

    public PrescriptionsController(PrescriptionsService service) => _service = service;

    [HttpGet]
    [RequirePermission(Permissions.PrescriptionsRead)]
    public async Task<ActionResult> GetPrescriptions([FromQuery] string? status = null, [FromQuery] Guid? patientId = null,
        [FromQuery] bool paged = false, [FromQuery] int page = 1, [FromQuery] int pageSize = 25) =>
        paged ? Ok(await _service.GetPrescriptionPage(status, patientId, page, pageSize)) : Ok(await _service.GetPrescriptions(status, patientId));

    [HttpPost]
    [RequirePermission(Permissions.PrescriptionsCreate)]
    public async Task<ActionResult<PrescriptionDto>> CreatePrescription([FromBody] CreatePrescriptionRequest request) => Ok(await _service.CreatePrescription(request));

    [HttpPut("{id}/dispense")]
    [RequirePermission(Permissions.PharmacyDispense)]
    public async Task<IActionResult> Dispense(Guid id, [FromQuery] bool amountReceived = true)
    {
        var result = await _service.Dispense(id, amountReceived);
        return result is null ? NoContent() : Ok(result);
    }
}
