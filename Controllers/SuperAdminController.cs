using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.IO;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using HMS.API.Security;
using HMS.Application.Common.Interfaces;
using HMS.Application.Common;
using HMS.Application.DTOs;
using HMS.Application.Security;
using HMS.Domain.Entities;
using HMS.Application.Services;

namespace HMS.API.Controllers;

[ApiController]
[Route("api/v1/superadmin")]
[RequirePlatformAdmin]
public class SuperAdminController : ControllerBase
{
    private readonly SuperAdminService _service;
    private readonly HospitalModuleService _modules;
    private readonly IStorageService _storageService;

    public SuperAdminController(SuperAdminService service, IStorageService storageService, HospitalModuleService modules)
    {
        _service = service;
        _modules = modules;
        _storageService = storageService;
    }

    [RequirePlatformPermission(PlatformPermissions.HospitalsView)]
    [HttpGet("modules")]
    public async Task<ActionResult<ModuleOverviewDto>> GetModules() => Ok(await _modules.OverviewAsync());

    [RequirePlatformPermission(PlatformPermissions.HospitalsManage)]
    [HttpPost("modules/release")]
    public async Task<ActionResult<ModuleOverviewDto>> ReleaseModules([FromBody] ReleaseModulesRequest request) => Ok(await _modules.ReleaseAsync(request));

    [RequirePlatformPermission(PlatformPermissions.HospitalsManage)]
    [HttpPost("hospitals/upload-document")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(20971520)]
    public async Task<ActionResult<FileUploadResultDto>> UploadOnboardingDocument(
        IFormFile file,
        [FromForm] string documentType = "general")
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { message = "No file was uploaded or file is empty." });

        var safeType = (documentType ?? "general").Trim().ToLowerInvariant().Replace("..", "").Replace("/", "").Replace("\\", "");
        if (string.IsNullOrWhiteSpace(safeType)) safeType = "general";

        var originalFileName = Path.GetFileName(file.FileName);
        var contentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType;
        using var stream = file.OpenReadStream();
        var result = await _storageService.UploadAsync(stream, originalFileName, contentType, $"platform/hospital-onboarding/{safeType}");
        return Ok(result);
    }

    [RequirePlatformPermission(PlatformPermissions.HospitalsView)]
    [HttpGet("hospitals/file/{*fileKey}")]
    public async Task<IActionResult> GetOnboardingDocument(string fileKey, CancellationToken cancellationToken)
    {
        fileKey = (fileKey ?? "").Trim().Replace("..", "").Replace("\\", "/").TrimStart('/');
        if (!fileKey.StartsWith("platform/hospital-onboarding/", StringComparison.Ordinal))
            return NotFound();

        var stream = await _storageService.OpenReadAsync(fileKey, cancellationToken);
        if (stream == null) return NotFound();

        var contentType = Path.GetExtension(fileKey).ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            _ => "application/octet-stream"
        };
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Cache-Control"] = "private, no-store";
        return File(stream, contentType);
    }

    [RequirePlatformPermission(PlatformPermissions.DashboardView)]
    [HttpGet("dashboard-stats")]
    public async Task<ActionResult<SuperAdminDashboardStatsDto>> GetDashboardStats([FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate) =>
        Ok(await _service.GetDashboardStats(fromDate, toDate));

    [RequirePlatformPermission(PlatformPermissions.HospitalsView)]
    [HttpGet("hospitals")]
    public async Task<ActionResult<List<HospitalDto>>> GetHospitals() => Ok(await _service.GetHospitals());

    [RequirePlatformPermission(PlatformPermissions.HospitalsView)]
    [HttpGet("hospitals/{id}")]
    public async Task<ActionResult<HospitalDetailDto>> GetHospital(Guid id) => Ok(await _service.GetHospitalById(id));

    [RequirePlatformPermission(PlatformPermissions.HospitalsManage)]
    [HttpPost("hospitals")]
    public async Task<ActionResult<HospitalDetailDto>> CreateHospital([FromBody] CreateHospitalRequest request) => StatusCode(201, await _service.CreateHospital(request));

    [RequirePlatformPermission(PlatformPermissions.HospitalsManage)]
    [HttpPut("hospitals/{id}")]
    public async Task<ActionResult<HospitalDto>> UpdateHospital(Guid id, [FromBody] UpdateHospitalRequest request) => Ok(await _service.UpdateHospital(id, request));

    [RequirePlatformPermission(PlatformPermissions.HospitalsManage)]
    [HttpPost("hospitals/{id}/reissue-credentials")]
    public async Task<ActionResult<ReissueCredentialsResponse>> ReissueCredentials(Guid id) => Ok(await _service.ReissueCredentials(id));

    [RequirePlatformPermission(PlatformPermissions.HospitalsSuspend)]
    [HttpPut("hospitals/{id}/toggle-status")]
    public async Task<IActionResult> ToggleHospitalStatus(Guid id)
    {
        var result = await _service.ToggleHospitalStatus(id);
        return result is null ? NoContent() : Ok(result);
    }

    [RequirePlatformPermission(PlatformPermissions.PlansView)]
    [HttpGet("subscription-plans")]
    public async Task<ActionResult<List<SubscriptionPlanDto>>> GetSubscriptionPlans() => Ok(await _service.GetSubscriptionPlans());

    [RequirePlatformPermission(PlatformPermissions.PlansManage)]
    [HttpPost("subscription-plans")]
    public async Task<ActionResult<SubscriptionPlanDto>> CreateSubscriptionPlan([FromBody] CreateSubscriptionPlanRequest request) => StatusCode(201, await _service.CreateSubscriptionPlan(request));

    [RequirePlatformPermission(PlatformPermissions.PlansManage)]
    [HttpPut("subscription-plans/{id}")]
    public async Task<ActionResult<SubscriptionPlanDto>> UpdateSubscriptionPlan(Guid id, [FromBody] UpdateSubscriptionPlanRequest request) => Ok(await _service.UpdateSubscriptionPlan(id, request));

    [RequirePlatformPermission(PlatformPermissions.PlansManage)]
    [HttpPut("subscription-plans/{id}/toggle-status")]
    public async Task<IActionResult> ToggleSubscriptionPlanStatus(Guid id) => Ok(await _service.ToggleSubscriptionPlanStatus(id));

    [RequirePlatformPermission(PlatformPermissions.AdminsManage)]
    [HttpGet("administrators")]
    public async Task<ActionResult<List<PlatformAdminDto>>> GetPlatformAdministrators() => Ok(await _service.GetPlatformAdministrators());

    [RequirePlatformPermission(PlatformPermissions.AdminsManage)]
    [HttpPost("administrators")]
    public async Task<ActionResult<PlatformAdminDto>> CreatePlatformAdmin([FromBody] CreatePlatformAdminRequest request) => StatusCode(201, await _service.CreatePlatformAdmin(request));

    [RequirePlatformPermission(PlatformPermissions.AdminsManage)]
    [HttpPut("administrators/{id}")]
    public async Task<ActionResult<PlatformAdminDto>> UpdatePlatformAdmin(Guid id, [FromBody] UpdatePlatformAdminRequest request) => Ok(await _service.UpdatePlatformAdmin(id, request));

    [RequirePlatformPermission(PlatformPermissions.AdminsManage)]
    [HttpPut("administrators/{id}/toggle-status")]
    public async Task<IActionResult> TogglePlatformAdminStatus(Guid id) => Ok(await _service.TogglePlatformAdminStatus(id));

    [RequirePlatformPermission(PlatformPermissions.AdminsManage)]
    [HttpPost("administrators/{id}/reset-credentials")]
    public async Task<ActionResult<ReissueCredentialsResponse>> ResetPlatformAdminCredentials(Guid id) => Ok(await _service.ResetPlatformAdminCredentials(id));

    [RequirePlatformPermission(PlatformPermissions.AdminsManage)]
    [HttpGet("platform-roles")]
    public async Task<ActionResult<List<PlatformRoleDefinitionDto>>> GetPlatformRoles() => Ok(await _service.GetPlatformRoles());

    [RequirePlatformPermission(PlatformPermissions.SubscriptionsView)]
    [HttpGet("hospitals/{hospitalId}/subscription")]
    public async Task<ActionResult<HospitalSubscriptionDto>> GetHospitalSubscription(Guid hospitalId) => Ok(await _service.GetHospitalSubscription(hospitalId));

    [RequirePlatformPermission(PlatformPermissions.SubscriptionsManage)]
    [HttpPost("hospitals/{hospitalId}/subscription")]
    public async Task<ActionResult<HospitalSubscriptionDto>> AssignSubscription(
    Guid hospitalId,
    [FromBody] AssignSubscriptionRequest request) => Ok(await _service.AssignSubscription(hospitalId, request));

    [RequirePlatformPermission(PlatformPermissions.SubscriptionsManage)]
    [HttpPut("hospitals/{hospitalId}/subscription/extend")]
    public async Task<ActionResult<HospitalSubscriptionDto>> ExtendSubscriptionDate(
    Guid hospitalId,
    [FromBody] ExtendSubscriptionDateRequest request) => Ok(await _service.ExtendSubscriptionDate(hospitalId, request));

    [RequirePlatformPermission(PlatformPermissions.SubscriptionsView, PlatformPermissions.FinanceView)]
    [HttpGet("subscriptions/history")]
    public async Task<ActionResult<List<HospitalSubscriptionHistoryDto>>> GetGlobalSubscriptionHistory([FromQuery] Guid? hospitalId) => Ok(await _service.GetGlobalSubscriptionHistory(hospitalId));

    [RequirePlatformPermission(PlatformPermissions.AuditsView)]
    [HttpGet("audits")]
    public async Task<ActionResult<List<PlatformAuditDto>>> GetAuditLogs(
        [FromQuery] string? action,
        [FromQuery] Guid? hospitalId,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] int limit = 200) => Ok(await _service.GetAuditLogs(action, hospitalId, fromDate, toDate, limit));

    [RequirePlatformPermission(PlatformPermissions.AuditsView)]
    [HttpGet("audit-logs")]
    public async Task<ActionResult<List<PlatformAuditDto>>> GetAuditLogsAlias(
        [FromQuery] string? action,
        [FromQuery] Guid? hospitalId,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] int limit = 200) => Ok(await _service.GetAuditLogs(action, hospitalId, fromDate, toDate, limit));

    [RequirePlatformPermission(PlatformPermissions.DashboardView)]
    [HttpGet("settings")]
    public async Task<ActionResult<PlatformSettingsDto>> GetPlatformSettings() => Ok(await _service.GetPlatformSettings());

    [RequirePlatformPermission(PlatformPermissions.SettingsManage)]
    [HttpPut("settings")]
    public async Task<ActionResult<PlatformSettingsDto>> UpdatePlatformSettings([FromBody] PlatformSettingsDto request) => Ok(await _service.UpdatePlatformSettings(request));

    [RequirePlatformPermission(PlatformPermissions.SettingsManage)]
    [HttpPost("settings/logo")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<ActionResult<object>> UploadPlatformLogo(IFormFile file)
    {
        if (file == null || file.Length == 0) return BadRequest(new { message = "Choose a logo image." });
        if (file.Length > 2 * 1024 * 1024) return BadRequest(new { message = "The logo must be 2 MB or smaller." });
        var ext = System.IO.Path.GetExtension(file.FileName).ToLowerInvariant();
        var type = ext switch { ".png" => "image/png", ".jpg" or ".jpeg" => "image/jpeg", ".webp" => "image/webp", _ => null };
        if (type == null) return BadRequest(new { message = "Use a PNG, JPG or WebP image for the logo." });
        await using var stream = file.OpenReadStream();
        var result = await _storageService.UploadAsync(stream, "logo" + ext, type, "platform/logo");
        return Ok(new { logoKey = result.FileKey });
    }
}
