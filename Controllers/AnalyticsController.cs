using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using HMS.API.Security;
using HMS.Application.Security;
using HMS.Application.Services;

namespace HMS.API.Controllers;

[ApiController]
[Route("api/v1/analytics")]
public class AnalyticsController : ControllerBase
{
    private readonly AnalyticsService _service;
    private readonly AnalyticsInsightsService _insights;
    private readonly DashboardLiveService _live;
    public AnalyticsController(AnalyticsService service, AnalyticsInsightsService insights, DashboardLiveService live) { _service = service; _insights = insights; _live = live; }

    [HttpGet("overview")]
    [RequirePermission(Permissions.DashboardView)]
    public async Task<ActionResult<AnalyticsOverviewDto>> Overview([FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken ct)
        => Ok(await _service.GetOverview(from, to, ct));

    [HttpGet("insights")]
    [RequirePermission(Permissions.DashboardView)]
    public async Task<ActionResult<AnalyticsInsightsDto>> Insights([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? doctorId, [FromQuery] string? paymentMode, CancellationToken ct)
        => Ok(await _insights.Get(from, to, doctorId, paymentMode, ct));

    [HttpGet("live")]
    [RequirePermission(Permissions.DashboardView)]
    public async Task<ActionResult<LiveDashboardDto>> Live([FromQuery] Guid? doctorId, [FromQuery] string? department, CancellationToken ct)
        => Ok(await _live.Get(doctorId, department, ct));
}
