using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using HMS.API.Security;
using HMS.Application.DTOs;
using HMS.Application.Security;
using HMS.Application.Services;

namespace HMS.API.Controllers;

/// <summary>Which doctor looks after which patient (OP and IP), with the full reassignment history.</summary>
[ApiController]
[Route("api/v1/doctor-assignments")]
[Authorize]
public class DoctorAssignmentsController : ControllerBase
{
    private readonly DoctorAssignmentsService _service;
    public DoctorAssignmentsController(DoctorAssignmentsService service) => _service = service;

    [HttpGet]
    [RequirePermission(Permissions.DoctorAssignmentsRead)]
    public async Task<ActionResult<DoctorAssignmentPageDto>> GetPage([FromQuery] DoctorAssignmentQuery query) => Ok(await _service.GetPage(query));

    [HttpGet("patient/{patientId:guid}/history")]
    [RequirePermission(Permissions.DoctorAssignmentsRead)]
    public async Task<ActionResult<List<DoctorAssignmentDto>>> History(Guid patientId) => Ok(await _service.GetHistory(patientId));

    [HttpPost]
    [RequirePermission(Permissions.DoctorAssignmentsManage)]
    public async Task<ActionResult<DoctorAssignmentDto>> Assign([FromBody] AssignDoctorRequest request) => StatusCode(201, await _service.Assign(request));

    [HttpPost("reassign")]
    [RequirePermission(Permissions.DoctorAssignmentsManage)]
    public async Task<ActionResult<DoctorAssignmentDto>> Reassign([FromBody] ReassignDoctorRequest request) => Ok(await _service.Reassign(request));

    [HttpPost("{id:guid}/end")]
    [RequirePermission(Permissions.DoctorAssignmentsManage)]
    public async Task<ActionResult<DoctorAssignmentDto>> End(Guid id, [FromBody] EndDoctorAssignmentRequest request) => Ok(await _service.EndAssignment(id, request));
}
