using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using HMS.API.Security;
using HMS.Application.DTOs;
using HMS.Application.Security;
using HMS.Application.Services;

namespace HMS.API.Controllers;

[ApiController]
[Route("api/v1/billing/services")]
public class BillableServicesController : ControllerBase
{
    private readonly BillableServicesService _service;
    public BillableServicesController(BillableServicesService service) => _service = service;

    [HttpGet]
    [RequirePermissionAny(Permissions.BillingRead, Permissions.BillingCreate, Permissions.BillingServicesManage)]
    public async Task<ActionResult<List<BillableServiceDto>>> GetAll() => Ok(await _service.GetAll());

    [HttpGet("registration-fee/{patientId:guid}")]
    [RequirePermissionAny(Permissions.BillingRead, Permissions.BillingCreate)]
    public async Task<ActionResult<RegistrationFeeDueDto>> RegistrationFeeDue(Guid patientId) => Ok(await _service.RegistrationFeeDue(patientId));

    [HttpPost]
    [RequirePermission(Permissions.BillingServicesManage)]
    public async Task<ActionResult<BillableServiceDto>> Create([FromBody] SaveBillableServiceRequest request) => StatusCode(201, await _service.Save(null, request));

    [HttpPut("{id:guid}")]
    [RequirePermission(Permissions.BillingServicesManage)]
    public async Task<ActionResult<BillableServiceDto>> Update(Guid id, [FromBody] SaveBillableServiceRequest request) => Ok(await _service.Save(id, request));

    [HttpDelete("{id:guid}")]
    [RequirePermission(Permissions.BillingServicesManage)]
    public async Task<IActionResult> Delete(Guid id) { await _service.Delete(id); return NoContent(); }
}
