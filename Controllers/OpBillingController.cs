using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using HMS.Application.Common.Interfaces;
using HMS.API.Security;
using HMS.Application.Common;
using HMS.Application.DTOs;
using HMS.Application.Security;
using HMS.Domain.Entities;
using HMS.Application.Services;

namespace HMS.API.Controllers;

[ApiController]
[Route("api/v1/billing/op-invoices")]
[Authorize]
public class OpBillingController : ControllerBase
{
    private readonly OpBillingService _service;

    public OpBillingController(OpBillingService service) => _service = service;

    [HttpGet]
    [RequirePermission(Permissions.BillingRead)]
    public async Task<ActionResult> GetInvoices([FromQuery] OpInvoiceListQuery query, [FromQuery] Guid? patientId = null, [FromQuery] bool paged = false)
    {
        if (!paged) return Ok(await _service.GetInvoices(patientId));
        return Ok(await _service.GetInvoicePage(query));
    }

    [HttpGet("{id}/history")]
    [RequirePermission(Permissions.BillingRead)]
    public async Task<ActionResult<PatientHistoryDto>> GetInvoiceHistory(Guid id, [FromServices] OpInvoiceHistoryService history) => Ok(await history.Get(id));

    [HttpGet("{id}")]
    [RequirePermission(Permissions.BillingRead)]
    public async Task<ActionResult<OpInvoiceDto>> GetInvoiceById(Guid id) => Ok(await _service.GetInvoiceById(id));

    [HttpPost]
    [RequirePermission(Permissions.BillingCreate)]
    public async Task<ActionResult<OpInvoiceDto>> CreateInvoice([FromBody] CreateOpInvoiceRequest request) => StatusCode(201, await _service.CreateInvoice(request));

    [HttpPost("{id}/lines")]
    [RequirePermission(Permissions.BillingCreate)]
    public async Task<ActionResult<OpInvoiceDto>> AddLines(Guid id, [FromBody] AddOpInvoiceLinesRequest request) => Ok(await _service.AddLines(id, request));

    [HttpGet("advance/{patientId}")]
    [RequirePermission(Permissions.BillingRead)]
    public async Task<ActionResult<OpAdvanceDto>> GetAdvance(Guid patientId) => Ok(new OpAdvanceDto { Available = await _service.GetAdvance(patientId) });

    [HttpPost("{id}/advance-refund")]
    [RequirePermission(Permissions.BillingCollect)]
    public async Task<ActionResult<OpInvoiceDto>> RefundAdvance(Guid id, [FromBody] RefundOpAdvanceRequest request) => Ok(await _service.RefundAdvance(id, request));

    [HttpPost("{id}/payments")]
    [RequirePermission(Permissions.BillingCollect)]
    public async Task<ActionResult<OpInvoiceDto>> CollectPayment(Guid id, [FromBody] CollectOpPaymentRequest request) => Ok(await _service.CollectPayment(id, request));
}
