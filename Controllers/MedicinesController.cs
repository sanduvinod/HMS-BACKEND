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
[Route("api/v1/medicines")]
[Authorize]
public class MedicinesController : ControllerBase
{
    private readonly MedicinesService _service;

    public MedicinesController(MedicinesService service) => _service = service;

    [HttpGet]
    [RequirePermission(Permissions.MedicinesRead)]
    public async Task<ActionResult<List<MedicineDto>>> GetMedicines([FromQuery] string? search = null, [FromQuery] string? form = null) => Ok(await _service.GetMedicines(search, form));

    [HttpGet("page")]
    [RequirePermission(Permissions.MedicinesRead)]
    public async Task<ActionResult<MedicinePageDto>> GetMedicinePage([FromQuery] MedicineQuery q) => Ok(await _service.GetMedicinePage(q));

    [HttpGet("{id}")]
    [RequirePermission(Permissions.MedicinesRead)]
    public async Task<ActionResult<MedicineDto>> GetMedicine(Guid id) => Ok(await _service.GetMedicine(id));

    [HttpPost]
    [RequirePermission(Permissions.MedicinesManage)]
    public async Task<ActionResult<MedicineDto>> CreateMedicine([FromBody] CreateMedicineRequest request) => StatusCode(201, await _service.CreateMedicine(request));

    [HttpPut("{id}")]
    [RequirePermission(Permissions.MedicinesManage)]
    public async Task<ActionResult<MedicineDto>> UpdateMedicine(Guid id, [FromBody] UpdateMedicineRequest request) => Ok(await _service.UpdateMedicine(id, request));

    [HttpPost("{id}/stock-adjust")]
    [RequirePermission(Permissions.MedicinesAdjustStock)]
    public async Task<ActionResult<MedicineDto>> AdjustStock(Guid id, [FromBody] StockAdjustmentRequest request) => Ok(await _service.AdjustStock(id, request));

    [HttpDelete("{id}")]
    [RequirePermission(Permissions.MedicinesDelete)]
    public async Task<IActionResult> DeleteMedicine(Guid id)
    {
        var result = await _service.DeleteMedicine(id);
        return result is null ? NoContent() : Ok(result);
    }
}
