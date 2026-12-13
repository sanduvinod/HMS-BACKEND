using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using HMS.API.Security;
using HMS.Application.DTOs;
using HMS.Application.Security;
using HMS.Application.Services;

namespace HMS.API.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/diagnostics/orders")]
public class DiagnosticsController : ControllerBase
{
    private readonly DiagnosticsService _service;
    public DiagnosticsController(DiagnosticsService service) => _service = service;

    [HttpGet]
    [RequirePermissionAny(Permissions.LabRead, Permissions.RadiologyRead)]
    public async Task<ActionResult<DiagnosticOrderPageDto>> GetPage([FromQuery] DiagnosticOrderQuery query) => Ok(await _service.GetPage(query));

    [HttpGet("dashboard")]
    [RequirePermissionAny(Permissions.LabRead, Permissions.RadiologyRead)]
    public async Task<ActionResult<DiagnosticDashboardDto>> Dashboard([FromQuery] string? department) => Ok(await _service.GetDashboard(department));

    [HttpGet("providers")]
    [RequirePermissionAny(Permissions.LabRead, Permissions.RadiologyRead)]
    public async Task<ActionResult<System.Collections.Generic.List<ExternalProviderDto>>> Providers([FromQuery] string? department, [FromQuery] string? search) => Ok(await _service.GetProviders(department, search));

    [HttpGet("{id:guid}")]
    [RequirePermissionAny(Permissions.LabRead, Permissions.RadiologyRead)]
    public async Task<ActionResult<DiagnosticOrderDto>> Get(Guid id) => Ok(await _service.Get(id));

    [HttpPut("{id:guid}/results")]
    [RequirePermissionAny(Permissions.LabResults, Permissions.RadiologyReport)]
    public async Task<ActionResult<DiagnosticOrderDto>> Save(Guid id, [FromBody] SaveDiagnosticResultsRequest request) => Ok(await _service.SaveResults(id, request));

    [HttpPost("{id:guid}/transition")]
    [RequirePermissionAny(Permissions.LabCollect, Permissions.LabResults, Permissions.RadiologyReport)]
    public async Task<ActionResult<DiagnosticOrderDto>> Transition(Guid id, [FromBody] DiagnosticTransitionRequest request) => Ok(await _service.Transition(id, request));
}

[ApiController]
[Authorize]
[Route("api/v1/diagnostics/catalog")]
public class HospitalCatalogController : ControllerBase
{
    private readonly DiagnosticCatalogService _service;
    public HospitalCatalogController(DiagnosticCatalogService service) => _service = service;

    [HttpGet]
    [RequirePermissionAny(Permissions.SettingsManage, Permissions.LabRead, Permissions.RadiologyRead)]
    public async Task<ActionResult<CatalogPageDto>> GetPage([FromQuery] CatalogQuery query) => Ok(await _service.GetPage(query));

    [HttpPost]
    [RequirePermission(Permissions.SettingsManage)]
    public async Task<ActionResult<CatalogTestDto>> Create([FromBody] CatalogTestDto request) => StatusCode(201, await _service.Create(request));

    [HttpPut("{id:guid}")]
    [RequirePermission(Permissions.SettingsManage)]
    public async Task<ActionResult<CatalogTestDto>> Update(Guid id, [FromBody] CatalogTestDto request) => Ok(await _service.Update(id, request));

    [HttpDelete("{id:guid}")]
    [RequirePermission(Permissions.SettingsManage)]
    public async Task<IActionResult> Delete(Guid id) { await _service.Delete(id); return NoContent(); }
}

[ApiController]
[Route("api/v1/superadmin/diagnostic-catalog")]
[RequirePlatformAdmin]
public class DiagnosticCatalogController : ControllerBase
{
    private readonly DiagnosticCatalogService _service;
    public DiagnosticCatalogController(DiagnosticCatalogService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<CatalogPageDto>> GetPage([FromQuery] CatalogQuery query) => Ok(await _service.GetPage(query));

    [HttpPost]
    public async Task<ActionResult<CatalogTestDto>> Create([FromBody] CatalogTestDto request) => StatusCode(201, await _service.Create(request));

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<CatalogTestDto>> Update(Guid id, [FromBody] CatalogTestDto request) => Ok(await _service.Update(id, request));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id) { await _service.Delete(id); return NoContent(); }
}
