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
[Route("api/v1/pharmacy")]
public class PharmacyController : ControllerBase
{
    private readonly PharmacyService _service;
    public PharmacyController(PharmacyService service) => _service = service;

    [HttpGet("stock")]
    [RequirePermission(Permissions.MedicinesRead)]
    public async Task<ActionResult<List<MedicineBatchDto>>> GetStock() => Ok(await _service.GetStock());

    [HttpGet("stock/page")]
    [RequirePermission(Permissions.MedicinesRead)]
    public async Task<ActionResult<StockPageDto>> GetStockPage([FromQuery] StockQuery q) => Ok(await _service.GetStockPage(q));

    [HttpPost("stock/receipts")]
    [RequirePermission(Permissions.MedicinesAdjustStock)]
    public async Task<ActionResult<MedicineBatchDto>> Receive([FromBody] ReceiveBatchRequest request) => StatusCode(201, await _service.ReceiveBatch(request));

    [HttpGet("dashboard")]
    [RequirePermission(Permissions.PharmacyDispense)]
    public async Task<ActionResult<PharmacyDashboardDto>> Dashboard([FromQuery] DateOnly? from, [FromQuery] DateOnly? to) => Ok(await _service.GetDashboard(from, to));

    [HttpGet("sales/page")]
    [RequirePermission(Permissions.PharmacyDispense)]
    public async Task<ActionResult<SalesPageDto>> GetSalesPage([FromQuery] SalesQuery query) => Ok(await _service.GetSalesPage(query));

    [HttpGet("sales")]
    [RequirePermission(Permissions.PharmacyDispense)]
    public async Task<ActionResult<List<PharmacySaleDto>>> GetSales() => Ok(await _service.GetSales());

    [HttpPost("sales")]
    [RequirePermission(Permissions.PharmacyDispense)]
    public async Task<ActionResult<PharmacySaleDto>> CreateSale([FromBody] CreatePharmacySaleRequest request) => StatusCode(201, await _service.CreateSale(request));

    [HttpPost("sales/{id:guid}/returns")]
    [RequirePermission(Permissions.PharmacyDispense)]
    public async Task<ActionResult<PharmacySaleDto>> RecordReturn(Guid id, [FromBody] PharmacyReturnRequest request) => Ok(await _service.RecordReturn(id, request));
}
