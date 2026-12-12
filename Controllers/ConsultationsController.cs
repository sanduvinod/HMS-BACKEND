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
[Route("api/v1/clinical/consultations")]
[Authorize]
public class ConsultationsController : ControllerBase
{
    private readonly ConsultationsService _service;

    public ConsultationsController(ConsultationsService service) => _service = service;

    [RequirePermission(Permissions.ConsultationsRead)]
    [HttpGet]
    public async Task<ActionResult> GetConsultations([FromQuery] ConsultationQuery query, [FromQuery] bool paged = false)
    {
        if (paged) return Ok(await _service.GetConsultationPage(query));
        return Ok(await _service.GetConsultations(query.PatientId, query.DoctorId));
    }

    [RequirePermission(Permissions.ConsultationsRead)]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ConsultationDto>> GetConsultation(Guid id) => Ok(await _service.GetConsultation(id));

    [RequirePermission(Permissions.ConsultationsWrite)]
    [HttpPost]
    public async Task<ActionResult<ConsultationDto>> SaveConsultation([FromBody] SaveConsultationRequest request) => Ok(await _service.SaveConsultation(request));

    [RequirePermission(Permissions.ConsultationsWrite)]
    [HttpPut("{id}")]
    public async Task<ActionResult<ConsultationDto>> UpdateConsultation(Guid id, [FromBody] SaveConsultationRequest request) => Ok(await _service.UpdateConsultation(id, request));

    [HttpPost("{id}/finalize")]
    [RequirePermission(Permissions.ConsultationsWrite)]
    public async Task<ActionResult<ConsultationDto>> Finalize(Guid id) => Ok(await _service.Finalize(id));
}
