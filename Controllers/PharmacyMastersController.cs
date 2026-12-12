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
[Route("api/v1/pharmacy/masters")]
public class PharmacyMastersController : ControllerBase
{
    private readonly PharmacyMastersService _service;
    public PharmacyMastersController(PharmacyMastersService service) => _service = service;

    [HttpGet("lookup/{kind}")]
    [RequirePermission(Permissions.MedicinesRead)]
    public async Task<ActionResult<List<LookupOptionDto>>> Lookup(string kind, [FromQuery] string? search, [FromQuery] Guid? parentId, [FromQuery] int take = 50) => Ok(await _service.Lookup(kind, search, parentId, take));

    [HttpGet("categories")]
    [RequirePermission(Permissions.MedicinesRead)]
    public async Task<ActionResult<PharmacyMasterPage<MedicineCategoryDto>>> Categories([FromQuery] PharmacyMasterQuery q) => Ok(await _service.GetCategories(q));

    [HttpPost("categories")]
    [RequirePermission(Permissions.MedicinesManage)]
    public async Task<ActionResult<MedicineCategoryDto>> CreateCategory([FromBody] MedicineCategoryRequest r) => StatusCode(201, await _service.CreateCategory(r));

    [HttpPut("categories/{id:guid}")]
    [RequirePermission(Permissions.MedicinesManage)]
    public async Task<ActionResult<MedicineCategoryDto>> UpdateCategory(Guid id, [FromBody] MedicineCategoryRequest r) => Ok(await _service.UpdateCategory(id, r));

    [HttpDelete("categories/{id:guid}")]
    [RequirePermission(Permissions.MedicinesManage)]
    public async Task<IActionResult> DeleteCategory(Guid id) { await _service.DeleteCategory(id); return NoContent(); }

    [HttpGet("manufacturers")]
    [RequirePermission(Permissions.MedicinesRead)]
    public async Task<ActionResult<PharmacyMasterPage<PharmacyManufacturerDto>>> Manufacturers([FromQuery] PharmacyMasterQuery q) => Ok(await _service.GetManufacturers(q));

    [HttpPost("manufacturers")]
    [RequirePermission(Permissions.MedicinesManage)]
    public async Task<ActionResult<PharmacyManufacturerDto>> CreateManufacturer([FromBody] PharmacyManufacturerRequest r) => StatusCode(201, await _service.SaveManufacturer(null, r));

    [HttpPut("manufacturers/{id:guid}")]
    [RequirePermission(Permissions.MedicinesManage)]
    public async Task<ActionResult<PharmacyManufacturerDto>> UpdateManufacturer(Guid id, [FromBody] PharmacyManufacturerRequest r) => Ok(await _service.SaveManufacturer(id, r));

    [HttpDelete("manufacturers/{id:guid}")]
    [RequirePermission(Permissions.MedicinesManage)]
    public async Task<IActionResult> DeleteManufacturer(Guid id) { await _service.DeleteManufacturer(id); return NoContent(); }

    [HttpGet("suppliers")]
    [RequirePermission(Permissions.MedicinesRead)]
    public async Task<ActionResult<PharmacyMasterPage<PharmacySupplierDto>>> Suppliers([FromQuery] PharmacyMasterQuery q) => Ok(await _service.GetSuppliers(q));

    [HttpPost("suppliers")]
    [RequirePermission(Permissions.MedicinesManage)]
    public async Task<ActionResult<PharmacySupplierDto>> CreateSupplier([FromBody] PharmacySupplierRequest r) => StatusCode(201, await _service.SaveSupplier(null, r));

    [HttpPut("suppliers/{id:guid}")]
    [RequirePermission(Permissions.MedicinesManage)]
    public async Task<ActionResult<PharmacySupplierDto>> UpdateSupplier(Guid id, [FromBody] PharmacySupplierRequest r) => Ok(await _service.SaveSupplier(id, r));

    [HttpDelete("suppliers/{id:guid}")]
    [RequirePermission(Permissions.MedicinesManage)]
    public async Task<IActionResult> DeleteSupplier(Guid id) { await _service.DeleteSupplier(id); return NoContent(); }
}
