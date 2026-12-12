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
[Route("api/v1/nursing")]
public class NursingController : ControllerBase
{
    private readonly NursingService _service;
    private readonly NursingCareService _care;
    public NursingController(NursingService service, NursingCareService care) { _service = service; _care = care; }

    [HttpGet("board")]
    [RequirePermission(Permissions.NursingRead)]
    public async Task<ActionResult<NursingBoardDto>> Board([FromQuery] NursingBoardQuery query) => Ok(await _care.GetBoard(query));

    [HttpGet("vitals")]
    [RequirePermissionAny(Permissions.NursingRead, Permissions.ConsultationsRead)]
    public async Task<ActionResult<VitalPageDto>> Vitals([FromQuery] VitalQuery query) => Ok(await _care.GetVitals(query));

    [HttpPost("vitals")]
    [RequirePermission(Permissions.NursingWrite)]
    public async Task<ActionResult<VitalDto>> RecordVitals([FromBody] RecordVitalsRequest request) => StatusCode(201, await _care.RecordVitals(request));

    [HttpPost("vitals/assign")]
    [RequirePermission(Permissions.NursingWrite)]
    public async Task<ActionResult<VitalsRequestDto>> AssignVitals([FromBody] AssignVitalsRequest request) => Ok(await _care.AssignVitals(request));

    [HttpGet("vitals/current")]
    [RequirePermissionAny(Permissions.NursingRead, Permissions.ConsultationsRead)]
    public async Task<ActionResult<CurrentVitalsDto>> CurrentVitals([FromQuery] Guid patientId) => Ok(await _care.GetCurrentVitals(patientId));

    [HttpGet("assignments/patients")]
    [RequirePermissionAny(Permissions.NursingRead, Permissions.ConsultationsRead)]
    public async Task<ActionResult> PatientAssignments([FromQuery] PatientAssignmentQuery query, [FromQuery] bool paged = false) =>
        paged ? Ok(await _care.GetAssignmentPage(query)) : Ok((await _care.GetAssignmentPage(new PatientAssignmentQuery
        {
            PatientId = query.PatientId, DoctorId = query.DoctorId, NurseEmployeeId = query.NurseEmployeeId, AppointmentId = query.AppointmentId,
            AdmissionId = query.AdmissionId, Type = query.Type, Page = 1, PageSize = 100,
        })).Items);

    [HttpPut("assignments/patients")]
    [RequirePermission(Permissions.NursingWrite)]
    public async Task<ActionResult<PatientAssignmentDto>> AssignPatient([FromBody] AssignPatientRequest request) => Ok(await _care.AssignPatient(request));

    [HttpGet("services/catalog")]
    [RequirePermission(Permissions.NursingRead)]
    public async Task<ActionResult<List<NursingServiceOptionDto>>> ServiceCatalog() => Ok(await _care.GetServiceCatalog());

    [HttpGet("services")]
    [RequirePermission(Permissions.NursingRead)]
    public async Task<ActionResult<NursingServiceRequestPageDto>> ServiceRequests([FromQuery] NursingServiceRequestQuery query) => Ok(await _care.GetServiceRequests(query));

    [HttpPost("services")]
    [RequirePermission(Permissions.NursingWrite)]
    public async Task<ActionResult<List<NursingServiceRequestDto>>> AddServices([FromBody] AddNursingServicesRequest request) => StatusCode(201, await _care.AddServices(request));

    [HttpGet("entries")]
    [RequirePermission(Permissions.NursingRead)]
    public async Task<ActionResult> GetEntries([FromQuery] NursingEntryQuery query, [FromQuery] bool paged = false) =>
        paged ? Ok(await _service.GetEntryPage(query)) : Ok(await _service.GetEntries(query.AdmissionId));

    [HttpPost("entries")]
    [RequirePermission(Permissions.NursingWrite)]
    public async Task<ActionResult<NursingEntryDto>> AddEntry([FromBody] CreateNursingEntryRequest request) => StatusCode(201, await _service.AddEntry(request));

    [HttpGet("tasks")]
    [RequirePermission(Permissions.NursingRead)]
    public async Task<ActionResult> GetTasks([FromQuery] CareTaskQuery query, [FromQuery] bool paged = false) =>
        paged ? Ok(await _service.GetTaskPage(query)) : Ok(await _service.GetTasks(query.AdmissionId));

    [HttpPost("tasks")]
    [RequirePermission(Permissions.NursingWrite)]
    public async Task<ActionResult<CareTaskDto>> AddTask([FromBody] CreateCareTaskRequest request) => StatusCode(201, await _service.AddTask(request));

    [HttpPost("tasks/{id:guid}/complete")]
    [RequirePermission(Permissions.NursingWrite)]
    public async Task<ActionResult<CareTaskDto>> CompleteTask(Guid id, [FromBody] CompleteCareTaskRequest request) => Ok(await _service.CompleteTask(id, request));

    [HttpGet("assignments")]
    [RequirePermission(Permissions.NursingRead)]
    public async Task<ActionResult<List<NurseAssignmentDto>>> GetAssignments() => Ok(await _service.GetAssignments());

    [HttpPut("assignments/{admissionId:guid}")]
    [RequirePermission(Permissions.NursingWrite)]
    public async Task<ActionResult<NurseAssignmentDto>> Assign(Guid admissionId, [FromBody] AssignNurseRequest request) => Ok(await _service.AssignNurse(admissionId, request));

    [HttpGet("indents")]
    [RequirePermissionAny(Permissions.NursingRead, Permissions.PharmacyDispense)]
    public async Task<ActionResult> GetIndents([FromQuery] IndentQuery query, [FromQuery] bool paged = false) =>
        paged ? Ok(await _service.GetIndentPage(query)) : Ok(await _service.GetIndents());

    [HttpPost("indents")]
    [RequirePermission(Permissions.NursingWrite)]
    public async Task<ActionResult<IndentDto>> CreateIndent([FromBody] CreateIndentRequest request) => StatusCode(201, await _service.CreateIndent(request));

    [HttpPost("indents/{id:guid}/transition")]
    [RequirePermissionAny(Permissions.NursingWrite, Permissions.PharmacyDispense)]
    public async Task<ActionResult<IndentDto>> Transition(Guid id, [FromBody] IndentTransitionRequest request) => Ok(await _service.TransitionIndent(id, request));
}
