using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using HMS.Application.Common;
using HMS.Application.Common.Interfaces;
using HMS.API.Security;
using HMS.Application.DTOs;
using HMS.Application.Security;
using HMS.Domain.Entities;
using HMS.Application.Services;

namespace HMS.API.Controllers;

[ApiController]
[Route("api/v1/employees")]
[Authorize]
public class EmployeesController : ControllerBase
{
    private readonly EmployeesService _service;

    public EmployeesController(EmployeesService service) => _service = service;

    [RequirePermission(Permissions.EmployeesRead)]
    [HttpGet]
    public async Task<ActionResult> GetEmployees([FromQuery] EmployeeListQuery query, [FromQuery] bool paged = false)
    {
        if (!paged) return Ok(await _service.GetEmployees());
        return Ok(await _service.GetEmployeePage(query));
    }

    [RequirePermission(Permissions.EmployeesRead)]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<EmployeeDto>> GetEmployee(Guid id) => Ok(await _service.GetEmployee(id));

    [RequirePermission(Permissions.EmployeesRead)]
    [HttpGet("{id:guid}/history")]
    public async Task<ActionResult<PatientHistoryDto>> GetEmployeeHistory(Guid id, [FromServices] EmployeeHistoryService history) => Ok(await history.Get(id));

    [RequirePermission(Permissions.EmployeesManage)]
    [HttpPost]
    public async Task<ActionResult<EmployeeDto>> CreateEmployee([FromBody] CreateEmployeeRequest request) => StatusCode(201, await _service.CreateEmployee(request));

    [RequirePermission(Permissions.EmployeesManage)]
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateEmployee(Guid id, [FromBody] UpdateEmployeeProfileRequest request)
    {
        var result = await _service.UpdateEmployee(id, request);
        return result is null ? NoContent() : Ok(result);
    }

    [RequirePermission(Permissions.EmployeesManage)]
    [HttpPut("{id}/toggle-status")]
    public async Task<IActionResult> ToggleStatus(Guid id, [FromQuery] string? reason = null)
    {
        var result = await _service.ToggleStatus(id, reason);
        return result is null ? NoContent() : Ok(result);
    }
}
