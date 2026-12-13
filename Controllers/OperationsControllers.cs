using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using HMS.API.Security;
using HMS.Application.DTOs;
using HMS.Application.Security;
using HMS.Application.Services;

namespace HMS.API.Controllers;

[ApiController]
[Route("api/v1/doctor-payments")]
public class DoctorPaymentsController : ControllerBase
{
    private readonly FinanceService _service;
    public DoctorPaymentsController(FinanceService service) => _service = service;

    [HttpGet]
    [RequirePermission(Permissions.DoctorPaymentsRead)]
    public async Task<ActionResult> Get([FromQuery] bool paged = false, [FromQuery] int page = 1, [FromQuery] int pageSize = 25) =>
        paged ? Ok(await _service.GetEarningPage(page, pageSize)) : Ok(await _service.GetEarnings());

    [HttpPost]
    [RequirePermission(Permissions.DoctorPaymentsManage)]
    public async Task<ActionResult<DoctorEarningDto>> Create([FromBody] CreateDoctorEarningRequest request) => StatusCode(201, await _service.CreateEarning(request));

    [HttpPost("{id:guid}/payments")]
    [RequirePermission(Permissions.DoctorPaymentsManage)]
    public async Task<ActionResult<DoctorEarningDto>> Pay(Guid id, [FromBody] RecordOperationsPaymentRequest request) => Ok(await _service.PayEarning(id, request));
}

[ApiController]
[Route("api/v1/work-tasks")]
public class WorkTasksController : ControllerBase
{
    private readonly WorkTasksService _service;
    public WorkTasksController(WorkTasksService service) => _service = service;

    [HttpGet]
    [RequirePermissionAny(Permissions.WorkTasksManage, Permissions.WorkTasksOwn)]
    public async Task<ActionResult> Get([FromQuery] bool paged = false, [FromQuery] int page = 1, [FromQuery] int pageSize = 25) =>
        paged ? Ok(await _service.GetTaskPage(page, pageSize)) : Ok(await _service.GetTasks());

    [HttpGet("scope")]
    [RequirePermissionAny(Permissions.WorkTasksManage, Permissions.WorkTasksOwn)]
    public async Task<ActionResult<WorkTaskScopeDto>> Scope() => Ok(await _service.GetScope());

    [HttpPost]
    [RequirePermission(Permissions.WorkTasksManage)]
    public async Task<ActionResult<WorkTaskDto>> Create([FromBody] CreateWorkTaskRequest request) => StatusCode(201, await _service.Create(request));

    [HttpPost("{id:guid}/status")]
    [RequirePermissionAny(Permissions.WorkTasksManage, Permissions.WorkTasksOwn)]
    public async Task<ActionResult<WorkTaskDto>> Move(Guid id, [FromBody] WorkTaskStatusRequest request) => Ok(await _service.Move(id, request));
}

[ApiController]
[Route("api/v1/registers")]
public class RegistersController : ControllerBase
{
    private readonly RegistersService _service;
    public RegistersController(RegistersService service) => _service = service;

    [HttpGet]
    [RequirePermissionAny(Permissions.MrdRead, Permissions.InsuranceRead, Permissions.TheatreRead, Permissions.EquipmentRead,
        Permissions.MrdManage, Permissions.InsuranceManage, Permissions.TheatreManage, Permissions.EquipmentManage)]
    public async Task<ActionResult> Get([FromQuery] RegisterQuery query, [FromQuery] bool paged = false)
    {
        if (paged) return Ok(await _service.GetRecordPage(query));
        return Ok(await _service.GetRecords(query.Module));
    }

    [HttpPost]
    [RequirePermissionAny(Permissions.MrdManage, Permissions.InsuranceManage, Permissions.TheatreManage, Permissions.EquipmentManage)]
    public async Task<ActionResult<RegisterRecordDto>> Create([FromBody] CreateRegisterRecordRequest request) => StatusCode(201, await _service.Create(request));

    [HttpPost("{id:guid}/status")]
    [RequirePermissionAny(Permissions.MrdManage, Permissions.InsuranceManage, Permissions.TheatreManage, Permissions.EquipmentManage)]
    public async Task<ActionResult<RegisterRecordDto>> ChangeStatus(Guid id, [FromBody] RegisterStatusRequest request) => Ok(await _service.ChangeStatus(id, request));

    [HttpGet("{id:guid}/checks")]
    [RequirePermissionAny(Permissions.EquipmentRead, Permissions.EquipmentManage)]
    public async Task<ActionResult<List<EquipmentCheckDto>>> GetChecks(Guid id) => Ok(await _service.GetChecks(id));

    [HttpPost("{id:guid}/checks")]
    [RequirePermission(Permissions.EquipmentManage)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<ActionResult<EquipmentCheckDto>> SaveCheck(Guid id, [FromForm] bool present, [FromForm] string? note, IFormFile photo)
    {
        if (photo == null) return BadRequest(new { message = "Daily equipment verification requires a photo." });
        await using var stream = photo.OpenReadStream();
        return Ok(await _service.SaveCheck(id, present, note, stream, photo.Length));
    }

    [HttpGet("{id:guid}/checks/{checkId:guid}/photo")]
    [RequirePermissionAny(Permissions.EquipmentRead, Permissions.EquipmentManage)]
    public async Task<IActionResult> ReadCheckPhoto(Guid id, Guid checkId)
    {
        var photo = await _service.ReadCheckPhoto(id, checkId);
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(photo.Content, photo.ContentType);
    }
}

[ApiController]
[Route("api/v1/payments/{type}")]
public class PaymentsController : ControllerBase
{
    private readonly PayoutService _service;
    public PaymentsController(PayoutService service) => _service = service;

    [HttpGet("summary")]
    [RequirePermission(Permissions.DoctorPaymentsRead)]
    public async Task<ActionResult<PayoutSummaryDto>> Summary(string type) => Ok(await _service.GetSummary(type));

    [HttpGet("recipients")]
    [RequirePermission(Permissions.DoctorPaymentsRead)]
    public async Task<ActionResult<PayoutPageDto<PayoutRecipientDto>>> Recipients(string type, [FromQuery] PayoutQuery query) => Ok(await _service.GetRecipients(type, query));

    [HttpGet("recipients/{id:guid}")]
    [RequirePermission(Permissions.DoctorPaymentsRead)]
    public async Task<ActionResult<PayoutRecipientDetailDto>> Detail(string type, Guid id, [FromQuery] PayoutQuery query) => Ok(await _service.GetDetail(type, id, query));

    [HttpGet("recipients/{id:guid}/totals")]
    [RequirePermission(Permissions.DoctorPaymentsRead)]
    public async Task<ActionResult<PayoutReferralTotalsDto>> Totals(string type, Guid id) =>
        string.Equals(type, "referral", StringComparison.OrdinalIgnoreCase) ? Ok(await _service.GetReferralTotals(id)) : NotFound();

    [HttpGet("settlements")]
    [RequirePermission(Permissions.DoctorPaymentsRead)]
    public async Task<ActionResult<PayoutPageDto<PayoutSettlementDto>>> Settlements(string type, [FromQuery] PayoutQuery query) => Ok(await _service.GetSettlements(type, query));

    [HttpPost("recipients/{id:guid}/settle")]
    [RequirePermission(Permissions.DoctorPaymentsManage)]
    public async Task<ActionResult<PayoutSettlementDto>> Settle(string type, Guid id, [FromBody] PayoutSettleRequest request) => Ok(await _service.Settle(type, id, request));
}
