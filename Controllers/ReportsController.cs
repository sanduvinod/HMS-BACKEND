using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using HMS.API.Security;
using HMS.Application.Security;
using HMS.Application.Services;

namespace HMS.API.Controllers;

[ApiController]
[Route("api/v1/reports")]
public class ReportsController : ControllerBase
{
    private readonly ReportsService _service;
    public ReportsController(ReportsService service) => _service = service;

    [HttpGet("cash")]
    [RequirePermission(Permissions.ReportsCashRead)]
    public async Task<ActionResult<List<CashEntryDto>>> GetCash([FromQuery] DateOnly from, [FromQuery] DateOnly to) => Ok(await _service.GetCash(from, to));
}
