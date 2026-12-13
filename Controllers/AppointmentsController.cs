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
[Route("api/v1/appointments")]
[Authorize]
public class AppointmentsController : ControllerBase
{
    private readonly AppointmentsService _service;

    public AppointmentsController(AppointmentsService service) => _service = service;

    [RequirePermission(Permissions.AppointmentsRead)]
    [HttpGet]
    public async Task<ActionResult> GetAppointments([FromQuery] AppointmentListQuery query, [FromQuery] DateOnly? date = null,
        [FromQuery] Guid? doctorId = null, [FromQuery] int? page = null)
    {
        if (page.HasValue)
        {
            query.Page = page.Value;
            if (doctorId.HasValue) query.DoctorId = doctorId;
            if (date.HasValue) { query.From = date; query.To = date; }
            return Ok(await _service.GetAppointmentPage(query));
        }
        return Ok(await _service.GetAppointments(date, doctorId));
    }

    [RequirePermission(Permissions.AppointmentsRead)]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AppointmentDto>> GetAppointment(Guid id) => Ok(await _service.GetAppointment(id));

    /// <summary>Opens the paper and completes the visit if the patient is checked in.</summary>
    [RequirePermission(Permissions.AppointmentsUpdateStatus)]
    [HttpPost("{id:guid}/opd-paper")]
    public async Task<ActionResult<OpdPaperDto>> OpenOpdPaper(Guid id) => Ok(await _service.OpenOpdPaper(id));

    [RequirePermission(Permissions.AppointmentsRead)]
    [HttpGet("{id:guid}/opd-paper")]
    public async Task<ActionResult<OpdPaperDto>> GetOpdPaper(Guid id) => Ok(await _service.GetOpdPaper(id));

    [RequirePermission(Permissions.AppointmentsCreate)]
    [HttpPost]
    public async Task<ActionResult<AppointmentDto>> BookAppointment([FromBody] BookAppointmentRequest request) => Ok(await _service.BookAppointment(request));

    [HttpPut("{id}/status")]
    [RequirePermission(Permissions.AppointmentsUpdateStatus)]
    public async Task<ActionResult<AppointmentDto>> UpdateStatus(Guid id, [FromQuery] string status, [FromQuery] string? reason = null) =>
        Ok(await _service.UpdateStatus(id, status, reason));

    [HttpPut("{id}/reschedule")]
    [RequirePermission(Permissions.AppointmentsUpdateStatus)]
    public async Task<ActionResult<AppointmentDto>> Reschedule(Guid id, [FromBody] RescheduleAppointmentRequest request) =>
        Ok(await _service.Reschedule(id, request));
}
