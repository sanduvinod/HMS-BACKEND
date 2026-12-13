using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using HMS.API.Security;
using HMS.Application.DTOs;
using HMS.Application.Security;
using HMS.Application.Services;

namespace HMS.API.Controllers;

/// <summary>
/// The Invoice button on the list screens. Each call takes the ticked record ids, returns one full invoice per record that could be generated
/// and marks exactly those records "Report Issued". Records that are not eligible come back in Skipped and keep their status.
/// </summary>
[ApiController]
[Route("api/v1/invoices/issue")]
[Authorize]
public class BulkInvoicesController : ControllerBase
{
    private readonly BulkInvoiceService _service;
    public BulkInvoicesController(BulkInvoiceService service) => _service = service;

    [HttpPost("op-invoices")]
    [RequirePermission(Permissions.BillingRead)]
    public async Task<ActionResult<BulkInvoiceResult<OpInvoiceDto>>> OpInvoices([FromBody] BulkInvoiceRequest request) => Ok(await _service.IssueOpInvoices(request));

    [HttpPost("pharmacy-sales")]
    [RequirePermission(Permissions.PharmacyDispense)]
    public async Task<ActionResult<BulkInvoiceResult<PharmacySaleDto>>> PharmacySales([FromBody] BulkInvoiceRequest request) => Ok(await _service.IssuePharmacySales(request));

    // Lab / radiology visibility is enforced per department inside the service, so the controller only needs a signed-in user with one of the two.
    [HttpPost("diagnostic-reports")]
    [RequirePermissionAny(Permissions.LabRead, Permissions.RadiologyRead)]
    public async Task<ActionResult<BulkInvoiceResult<DiagnosticOrderDto>>> DiagnosticReports([FromBody] BulkInvoiceRequest request) => Ok(await _service.IssueDiagnosticReports(request));

    [HttpPost("admissions")]
    [RequirePermission(Permissions.AdmissionsRead)]
    public async Task<ActionResult<BulkInvoiceResult<AdmissionDto>>> Admissions([FromBody] BulkInvoiceRequest request) => Ok(await _service.IssueAdmissions(request));
}
