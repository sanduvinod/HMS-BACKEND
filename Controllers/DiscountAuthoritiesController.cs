using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using HMS.API.Security;
using HMS.Application.DTOs;
using HMS.Application.Security;
using HMS.Application.Services;

namespace HMS.API.Controllers;

[ApiController]
[Route("api/v1/billing/discount-authorities")]
[Authorize]
public class DiscountAuthoritiesController : ControllerBase
{
    private readonly DiscountAuthoritiesService _service;
    public DiscountAuthoritiesController(DiscountAuthoritiesService service) => _service = service;

    [HttpGet]
    [RequirePermissionAny(Permissions.BillingRead, Permissions.BillingCreate, Permissions.SettingsManage)]
    public async Task<ActionResult> GetAll([FromQuery] SettingsPageQuery query, [FromQuery] bool paged = false) =>
        paged ? Ok(await _service.GetPage(query)) : Ok(await _service.GetAll());

    [HttpPost]
    [RequirePermission(Permissions.SettingsManage)]
    public async Task<ActionResult<DiscountAuthorityDto>> Create([FromBody] SaveDiscountAuthorityRequest request) => StatusCode(201, await _service.Save(null, request));

    [HttpPut("{id:guid}")]
    [RequirePermission(Permissions.SettingsManage)]
    public async Task<ActionResult<DiscountAuthorityDto>> Update(Guid id, [FromBody] SaveDiscountAuthorityRequest request) => Ok(await _service.Save(id, request));
}
