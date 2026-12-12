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

/// <summary>The doctor's workspace: dashboard, patients of the day, the clinical record of a visit, and the orders placed from it.</summary>
[ApiController]
[Authorize]
[Route("api/v1/doctor-workspace")]
public class DoctorWorkspaceController : ControllerBase
{
    private readonly DoctorWorkspaceService _service;
    public DoctorWorkspaceController(DoctorWorkspaceService service) => _service = service;

    [HttpGet("me")]
    [RequirePermission(Permissions.ConsultationsRead)]
    public async Task<ActionResult<WorkspaceMeDto>> Me() => Ok(await _service.Me());

    [HttpGet("dashboard")]
    [RequirePermission(Permissions.ConsultationsRead)]
    public async Task<ActionResult<WorkspaceDashboardDto>> Dashboard([FromQuery] Guid? doctorId) => Ok(await _service.GetDashboard(doctorId));

    [HttpGet("patients")]
    [RequirePermission(Permissions.ConsultationsRead)]
    public async Task<ActionResult<WorkspaceListDto>> Patients([FromQuery] WorkspaceListQuery query) => Ok(await _service.GetList(query));

    [HttpPost("record")]
    [RequirePermission(Permissions.ConsultationsRead)]
    public async Task<ActionResult<WorkspaceRecordDto>> Record([FromBody] WorkspaceEncounterRef request) => Ok(await _service.GetRecord(request));

    [HttpGet("catalog")]
    [RequirePermission(Permissions.ConsultationsWrite)]
    public async Task<ActionResult<List<WorkspaceCatalogItemDto>>> Catalog([FromQuery] string? q, [FromQuery] string? category) => Ok(await _service.Catalog(q, category));

    [HttpGet("catalog/categories")]
    [RequirePermission(Permissions.ConsultationsWrite)]
    public async Task<ActionResult<List<string>>> Categories() => Ok(await _service.Categories());

    [HttpGet("medicines")]
    [RequirePermission(Permissions.ConsultationsWrite)]
    public async Task<ActionResult> Medicines([FromQuery] string? q) => Ok(await _service.MedicineSearch(q));

    [HttpPost("start")]
    [RequirePermission(Permissions.ConsultationsWrite)]
    public async Task<ActionResult<WorkspaceRecordDto>> Start([FromBody] WorkspaceEncounterRef request) => Ok(await _service.Start(request));

    [HttpPut("consultation")]
    [RequirePermission(Permissions.ConsultationsWrite)]
    public async Task<ActionResult<ConsultationDto>> Save([FromBody] SaveWorkspaceConsultationRequest request) => Ok(await _service.SaveConsultation(request));

    [HttpPost("complete")]
    [RequirePermission(Permissions.ConsultationsWrite)]
    public async Task<ActionResult<WorkspaceRecordDto>> Complete([FromBody] WorkspaceEncounterRef request) => Ok(await _service.Complete(request));

    [HttpPost("close")]
    [RequirePermission(Permissions.ConsultationsWrite)]
    public async Task<ActionResult<WorkspaceRecordDto>> Close([FromBody] WorkspaceEncounterRef request) => Ok(await _service.Close(request));

    [HttpPost("orders")]
    [RequirePermission(Permissions.ConsultationsWrite)]
    public async Task<ActionResult<DoctorOrderResultDto>> Orders([FromBody] SubmitDoctorOrdersRequest request) => Ok(await _service.SubmitOrders(request));
}
