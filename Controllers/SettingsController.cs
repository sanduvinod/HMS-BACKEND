using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using HMS.Application.Common.Interfaces;
using HMS.API.Security;
using HMS.Application.DTOs;
using HMS.Application.Security;
using HMS.Application.Services;

namespace HMS.API.Controllers;

[ApiController]
[Route("api/v1/settings")]
public class SettingsController : ControllerBase
{
    private readonly SettingsService _service;
    public SettingsController(SettingsService service) => _service = service;

    [HttpGet("lists")]
    [RequirePermissionAny(Permissions.SettingsManage, Permissions.RolesRead, Permissions.EmployeesRead, Permissions.EmployeesManage, Permissions.PatientsRead,
        Permissions.PatientsCreate, Permissions.BillingRead, Permissions.MedicinesRead, Permissions.ReferralDoctorsRead, Permissions.ReferralDoctorsManage)]
    public async Task<ActionResult<HospitalListsDto>> GetLists() => Ok(await _service.GetLists());

    [HttpPost("departments")]
    [RequirePermission(Permissions.SettingsManage)]
    public async Task<ActionResult<HospitalListsDto>> AddDepartment([FromBody] AddListItemRequest request) => Ok(await _service.AddItem("Department", request));

    [HttpPut("departments/{name}/modules")]
    [RequirePermission(Permissions.SettingsManage)]
    public async Task<ActionResult<HospitalListsDto>> SetDepartmentModules(string name, [FromBody] SetDepartmentModulesRequest request) => Ok(await _service.SetDepartmentModules(name, request));

    [HttpPost("job-roles")]
    [RequirePermission(Permissions.SettingsManage)]
    public async Task<ActionResult<HospitalListsDto>> AddJobRole([FromBody] AddListItemRequest request) => Ok(await _service.AddItem("JobRole", request));

    [HttpPost("categories")]
    [RequirePermission(Permissions.SettingsManage)]
    public async Task<ActionResult<HospitalListsDto>> AddCategory([FromBody] AddListItemRequest request) => Ok(await _service.AddItem("Category", request));

    [HttpPut("categories/{name}")]
    [RequirePermission(Permissions.SettingsManage)]
    public async Task<ActionResult<HospitalListsDto>> RenameCategory(string name, [FromBody] AddListItemRequest request) => Ok(await _service.RenameCategory(name, request));

    [HttpDelete("categories/{name}")]
    [RequirePermission(Permissions.SettingsManage)]
    public async Task<ActionResult<HospitalListsDto>> DeleteCategory(string name) => Ok(await _service.DeleteCategory(name));

    [HttpPost("referral-doctors")]
    [RequirePermissionAny(Permissions.SettingsManage, Permissions.ReferralDoctorsManage)]
    public async Task<ActionResult<HospitalListsDto>> AddReferral([FromBody] SaveReferralDoctorRequest request) => Ok(await _service.AddReferral(request));

    [HttpPut("referral-doctors/{id:guid}")]
    [RequirePermissionAny(Permissions.SettingsManage, Permissions.ReferralDoctorsManage)]
    public async Task<ActionResult<ReferralDoctorDto>> UpdateReferral(System.Guid id, [FromBody] SaveReferralDoctorRequest request) => Ok(await _service.UpdateReferral(id, request));

    [HttpGet("roles")]
    [RequirePermissionAny(Permissions.SettingsManage, Permissions.RolesRead)]
    public async Task<ActionResult<RolePageDto>> GetRoles([FromQuery] SettingsPageQuery query) => Ok(await _service.GetRolePage(query));

    [HttpGet("referral-doctors")]
    [RequirePermissionAny(Permissions.SettingsManage, Permissions.ReferralDoctorsRead, Permissions.ReferralDoctorsManage)]
    public async Task<ActionResult<ReferralPageDto>> GetReferrals([FromQuery] SettingsPageQuery query) => Ok(await _service.GetReferralPage(query));

    [HttpGet("referral-doctors/{id:guid}")]
    [RequirePermissionAny(Permissions.SettingsManage, Permissions.ReferralDoctorsRead, Permissions.ReferralDoctorsManage)]
    public async Task<ActionResult<ReferralDoctorDto>> GetReferral(System.Guid id) => Ok(await _service.GetReferral(id));

    [HttpGet("history/{kind}/{id:guid}")]
    [RequirePermissionAny(Permissions.SettingsManage, Permissions.RolesRead, Permissions.ReferralDoctorsRead, Permissions.ReferralDoctorsManage)]
    public async Task<ActionResult<PatientHistoryDto>> GetHistory(string kind, System.Guid id) => Ok(await _service.GetHistory(kind, id));

    [HttpGet("hospital")]
    [RequirePermissionAny(Permissions.SettingsManage, Permissions.RolesRead, Permissions.BillingRead, Permissions.AdmissionsRead, Permissions.PrescriptionsRead,
        Permissions.MedicinesRead)]
    public async Task<ActionResult<HospitalProfileDto>> GetHospital() => Ok(await _service.GetProfile());

    [Authorize]
    [HttpGet("hospital-logo")]
    public async Task<IActionResult> GetHospitalLogo([FromServices] IStorageService storage, [FromServices] ICurrentUserService user, System.Threading.CancellationToken ct)
    {
        var hospitalId = user.HospitalId;
        if (!hospitalId.HasValue) return NotFound();
        var logo = (await _service.GetProfile()).LogoUrl?.Trim();
        if (string.IsNullOrEmpty(logo)) return NotFound();
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Cache-Control"] = "private, no-cache";

        if (logo.StartsWith("data:image/", System.StringComparison.OrdinalIgnoreCase))
        {
            var comma = logo.IndexOf(',');
            var header = comma > 0 ? logo[..comma] : "";
            if (comma < 0 || !header.Contains(";base64", System.StringComparison.OrdinalIgnoreCase)) return NotFound();
            var mime = header["data:".Length..].Split(';')[0].ToLowerInvariant();
            if (mime is not ("image/png" or "image/jpeg" or "image/webp" or "image/svg+xml")) return NotFound();
            try { return File(System.Convert.FromBase64String(logo[(comma + 1)..]), mime); }
            catch (System.FormatException) { return NotFound(); }
        }

        if (!logo.StartsWith($"h_{hospitalId.Value}/", System.StringComparison.Ordinal) || logo.Contains("..")) return NotFound();
        var stream = await storage.OpenReadAsync(logo, ct);
        if (stream == null) return NotFound();
        var ext = System.IO.Path.GetExtension(logo).ToLowerInvariant();
        var type = ext switch { ".png" => "image/png", ".jpg" or ".jpeg" => "image/jpeg", ".webp" => "image/webp", ".svg" => "image/svg+xml", _ => "application/octet-stream" };
        return File(stream, type);
    }

    [HttpPut("hospital")]
    [RequirePermission(Permissions.SettingsManage)]
    public async Task<ActionResult<HospitalProfileDto>> UpdateHospital([FromBody] UpdateHospitalProfileRequest request) => Ok(await _service.UpdateProfile(request));
}
