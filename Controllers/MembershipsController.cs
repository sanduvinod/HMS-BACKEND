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
[Route("api/v1/memberships")]
public class MembershipsController : ControllerBase
{
    private readonly MembershipsService _service;
    public MembershipsController(MembershipsService service) => _service = service;

    [HttpGet("plans")]
    [RequirePermissionAny(Permissions.MembershipsRead, Permissions.BillingCreate, Permissions.PharmacyDispense, Permissions.AdmissionsAddCharge)]
    public async Task<ActionResult> GetPlans([FromQuery] MembershipPlanQuery query, [FromQuery] bool paged = false)
    {
        if (paged) return Ok(await _service.GetPlanPage(query));
        return Ok(await _service.GetPlans());
    }

    [HttpPost("plans")]
    [RequirePermission(Permissions.MembershipPlansManage)]
    public async Task<ActionResult<MembershipPlanDto>> CreatePlan([FromBody] SaveMembershipPlanRequest request) => StatusCode(201, await _service.CreatePlan(request));

    [HttpPut("plans/{id:guid}")]
    [RequirePermission(Permissions.MembershipPlansManage)]
    public async Task<ActionResult<MembershipPlanDto>> UpdatePlan(Guid id, [FromBody] SaveMembershipPlanRequest request) => Ok(await _service.UpdatePlan(id, request));

    [HttpGet]
    [RequirePermissionAny(Permissions.MembershipsRead, Permissions.BillingCreate, Permissions.PharmacyDispense, Permissions.AdmissionsAddCharge)]
    public async Task<ActionResult> GetMemberships([FromQuery] MembershipQuery query, [FromQuery] bool paged = false)
    {
        if (paged) return Ok(await _service.GetMembershipPage(query));
        return Ok(await _service.GetMemberships(query.PatientId));
    }

    [HttpPost]
    [RequirePermission(Permissions.MembershipsSell)]
    public async Task<ActionResult<PatientMembershipDto>> Create([FromBody] CreatePatientMembershipRequest request) => StatusCode(201, await _service.Create(request));

    [HttpPost("{id:guid}/cancel")]
    [RequirePermission(Permissions.MembershipsSell)]
    public async Task<ActionResult<PatientMembershipDto>> Cancel(Guid id) => Ok(await _service.Cancel(id));
}
