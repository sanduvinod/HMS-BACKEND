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
[Route("api/v1/admissions")]
[Authorize]
public class AdmissionsController : ControllerBase
{
    private readonly AdmissionsService _service;

    public AdmissionsController(AdmissionsService service) => _service = service;

    [RequirePermission(Permissions.AdmissionsRead)]
    [HttpGet]
    public async Task<ActionResult> GetAdmissions([FromQuery] AdmissionListQuery query, [FromQuery] string? status = null, [FromQuery] bool paged = false)
    {
        if (!paged) return Ok(await _service.GetAdmissions(status));
        return Ok(await _service.GetAdmissionPage(query));
    }

    [RequirePermission(Permissions.DoctorsRead)]
    [HttpGet("doctor-charges/{doctorId:guid}")]
    public async Task<ActionResult<DoctorIpChargePageDto>> GetDoctorCharges(Guid doctorId, [FromQuery] int page = 1, [FromQuery] int pageSize = 10) =>
        Ok(await _service.GetDoctorCharges(doctorId, page, pageSize));

    [RequirePermission(Permissions.AdmissionsRead)]
    [HttpGet("{id}")]
    public async Task<ActionResult<AdmissionDto>> GetAdmissionById(Guid id) => Ok(await _service.GetAdmissionById(id));

    [HttpPost]
    [RequirePermission(Permissions.AdmissionsCreate)]
    public async Task<ActionResult<AdmissionDto>> CreateAdmission([FromBody] CreateAdmissionRequest request) => StatusCode(201, await _service.CreateAdmission(request));

    [HttpPost("{id}/charges")]
    [RequirePermission(Permissions.AdmissionsAddCharge)]
    public async Task<ActionResult<AdmissionDto>> AddCharge(Guid id, [FromBody] AddAdmissionChargeRequest request) => Ok(await _service.AddCharge(id, request));

    [HttpPost("{id}/payments")]
    [RequirePermission(Permissions.BillingCollect)]
    public async Task<ActionResult<AdmissionDto>> AddPayment(Guid id, [FromBody] AddAdmissionPaymentRequest request) => Ok(await _service.AddPayment(id, request));

    [HttpPost("{id}/calculate-bill")]
    [RequirePermission(Permissions.BillingCreate)]
    public async Task<ActionResult<AdmissionDto>> CalculateBill(Guid id) => Ok(await _service.CalculateBill(id));

    [HttpPost("{id}/discharge")]
    [RequirePermission(Permissions.AdmissionsDischarge)]
    public async Task<ActionResult<AdmissionDto>> DischargePatient(Guid id, [FromQuery] bool allowUnpaid = false) => Ok(await _service.DischargePatient(id, allowUnpaid));

    [HttpPost("{id}/transfer")]
    [RequirePermission(Permissions.AdmissionsTransfer)]
    public async Task<ActionResult<AdmissionDto>> TransferPatient(Guid id, [FromBody] TransferAdmissionRequest request) => Ok(await _service.TransferPatient(id, request));

    [HttpPut("{id}/charges/{chargeId}")]
    [RequirePermission(Permissions.AdmissionsAddCharge)]
    public async Task<ActionResult<AdmissionDto>> UpdateCharge(Guid id, Guid chargeId, [FromBody] UpdateAdmissionChargeRequest request) =>
        Ok(await _service.UpdateCharge(id, chargeId, request));

    [HttpDelete("{id}/charges/{chargeId}")]
    [RequirePermission(Permissions.AdmissionsAddCharge)]
    public async Task<ActionResult<AdmissionDto>> RemoveCharge(Guid id, Guid chargeId) => Ok(await _service.RemoveCharge(id, chargeId));
}
