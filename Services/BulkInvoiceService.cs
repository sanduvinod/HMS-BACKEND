using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HMS.Application.Common;
using HMS.Application.Common.Interfaces;
using HMS.Application.DTOs;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HMS.Application.Services;

/// <summary>
/// The list screens' bulk Invoice button. For the records ticked it returns each full invoice (the same DTO the single-record screen prints) and
/// marks only those records "Report Issued" in the database. The mark is claimed with one conditional UPDATE (… WHERE ReportIssuedAtUtc IS NULL) inside
/// the same transaction that loads the invoices, so a double click or two users racing cannot issue a record twice, and a failure leaves every status as it was.
/// </summary>
public class BulkInvoiceService
{
    public const int MaxBatch = 100;

    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _user;
    private readonly IAuditLog _audit;
    private readonly IDoctorAccess _doctors;

    private readonly DiagnosticsService _diagnostics;

    public BulkInvoiceService(IAppDbContext db, ICurrentUserService user, IAuditLog audit, DiagnosticsService diagnostics, IDoctorAccess? doctors = null)
    {
        _db = db; _user = user; _audit = audit; _diagnostics = diagnostics; _doctors = doctors ?? NoDoctorAccess.Instance;
    }

    private Guid HospitalId => _user.HospitalId is { } h && h != Guid.Empty ? h : throw AppException.Http(400, new { message = "Hospital context is required." });

    public Task<BulkInvoiceResult<OpInvoiceDto>> IssueOpInvoices(BulkInvoiceRequest request)
    {
        var hospitalId = HospitalId;
        return RunAsync("op-invoice", request,
            async ids =>
            {
                var mine = await _doctors.AssignedPatientIdsAsync();
                var q = _db.OpInvoices.AsNoTracking().Where(i => i.HospitalId == hospitalId && ids.Contains(i.Id));
                if (mine != null) q = q.Where(i => mine.Contains(i.PatientId));
                var rows = await q.Select(i => new { i.Id, Issued = i.ReportIssuedAtUtc != null }).ToListAsync();
                return rows.ToDictionary(r => r.Id, r => (string?)null);
            },
            async (ids, now, by) =>
            {
                await _db.OpInvoices.Where(i => i.HospitalId == hospitalId && ids.Contains(i.Id) && i.ReportIssuedAtUtc == null)
                    .ExecuteUpdateAsync(s => s.SetProperty(i => i.ReportIssuedAtUtc, now).SetProperty(i => i.ReportIssuedBy, by));
                return await _db.OpInvoices.Where(i => i.HospitalId == hospitalId && ids.Contains(i.Id) && i.ReportIssuedAtUtc == now && i.ReportIssuedBy == by).Select(i => i.Id).ToListAsync();
            },
            async ids =>
            {
                var rows = await _db.OpInvoices.AsNoTracking().Include(i => i.Lines).Include(i => i.Payments).Where(i => ids.Contains(i.Id)).ToListAsync();
                return rows.ToDictionary(r => r.Id, r => OpBillingService.MapToDto(r));
            });
    }

    public Task<BulkInvoiceResult<PharmacySaleDto>> IssuePharmacySales(BulkInvoiceRequest request)
    {
        var hospitalId = HospitalId;
        return RunAsync("pharmacy-sale", request,
            async ids =>
            {
                var mine = await _doctors.AssignedPatientIdsAsync();
                var q = _db.PharmacySales.AsNoTracking().Where(s => s.HospitalId == hospitalId && ids.Contains(s.Id));
                if (mine != null) q = q.Where(s => s.PatientId != null && mine.Contains(s.PatientId.Value));
                var rows = await q.Select(s => new { s.Id, Issued = s.ReportIssuedAtUtc != null }).ToListAsync();
                return rows.ToDictionary(r => r.Id, r => (string?)null);
            },
            async (ids, now, by) =>
            {
                await _db.PharmacySales.Where(s => s.HospitalId == hospitalId && ids.Contains(s.Id) && s.ReportIssuedAtUtc == null)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.ReportIssuedAtUtc, now).SetProperty(x => x.ReportIssuedBy, by));
                return await _db.PharmacySales.Where(s => s.HospitalId == hospitalId && ids.Contains(s.Id) && s.ReportIssuedAtUtc == now && s.ReportIssuedBy == by).Select(s => s.Id).ToListAsync();
            },
            async ids =>
            {
                var rows = await _db.PharmacySales.AsNoTracking()
                    .Include(s => s.Lines).ThenInclude(l => l.Batch).ThenInclude(b => b.Medicine).Include(s => s.Returns)
                    .Where(s => ids.Contains(s.Id)).ToListAsync();
                var admIds = rows.Where(s => s.AdmissionId.HasValue).Select(s => s.AdmissionId!.Value).Distinct().ToList();
                var adms = admIds.Count == 0 ? new Dictionary<Guid, string>() : await _db.Admissions.Where(a => admIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.AdmissionNumber);
                return rows.ToDictionary(r => r.Id, r => { var d = PharmacyService.ToDto(r); if (r.AdmissionId is { } id && adms.TryGetValue(id, out var n)) d.AdmissionNumber = n; return d; });
            });
    }

    /// <summary>Only a discharged stay has a final invoice, so only discharged admissions can be issued.</summary>
    public Task<BulkInvoiceResult<AdmissionDto>> IssueAdmissions(BulkInvoiceRequest request)
    {
        var hospitalId = HospitalId;
        return RunAsync("admission", request,
            async ids =>
            {
                var mine = await _doctors.AssignedPatientIdsAsync(PatientDoctorAssignment.Ip);
                var q = _db.Admissions.AsNoTracking().Where(a => a.HospitalId == hospitalId && ids.Contains(a.Id));
                if (mine != null) q = q.Where(a => mine.Contains(a.PatientId));
                var rows = await q.Select(a => new { a.Id, a.Status, Issued = a.ReportIssuedAtUtc != null }).ToListAsync();
                return rows.ToDictionary(r => r.Id, r => r.Status != "Discharged" ? "The invoice can be generated only after discharge." : null);
            },
            async (ids, now, by) =>
            {
                await _db.Admissions.Where(a => a.HospitalId == hospitalId && ids.Contains(a.Id) && a.Status == "Discharged" && a.ReportIssuedAtUtc == null)
                    .ExecuteUpdateAsync(s => s.SetProperty(a => a.ReportIssuedAtUtc, now).SetProperty(a => a.ReportIssuedBy, by));
                return await _db.Admissions.Where(a => a.HospitalId == hospitalId && ids.Contains(a.Id) && a.ReportIssuedAtUtc == now && a.ReportIssuedBy == by).Select(a => a.Id).ToListAsync();
            },
            async ids =>
            {
                var rows = await _db.Admissions.AsNoTracking()
                    .Include(x => x.Patient).Include(x => x.Doctor).ThenInclude(d => d.Employee).Include(x => x.Room).Include(x => x.Bed)
                    .Include(x => x.Charges).Include(x => x.BedStays).Include(x => x.Payments)
                    .Where(a => ids.Contains(a.Id)).ToListAsync();
                return rows.ToDictionary(r => r.Id, r => AdmissionsService.MapToDto(r));
            });
    }

    /// <summary>Lab and radiology reports: only a completed report can be issued, and only for the departments the user may see.</summary>
    public Task<BulkInvoiceResult<DiagnosticOrderDto>> IssueDiagnosticReports(BulkInvoiceRequest request)
    {
        _ = HospitalId;
        return RunAsync("diagnostic-report", request, _diagnostics.ReportProbe, _diagnostics.ReportClaim, _diagnostics.ReportLoad);
    }

    private async Task<BulkInvoiceResult<T>> RunAsync<T>(
        string module,
        BulkInvoiceRequest request,
        Func<List<Guid>, Task<Dictionary<Guid, string?>>> probe,
        Func<List<Guid>, DateTime, string, Task<List<Guid>>> claim,
        Func<List<Guid>, Task<Dictionary<Guid, T>>> load)
    {
        var ids = (request?.Ids ?? new()).Where(i => i != Guid.Empty).Distinct().ToList();
        if (ids.Count == 0) throw AppException.Http(400, new { message = "Select at least one record to generate invoices." });
        if (ids.Count > MaxBatch) throw AppException.Http(400, new { message = $"Select at most {MaxBatch} records at a time." });

        var by = _user.Username ?? "system";
        var strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            // Postgres stores microseconds; trimming here lets the claim read back exactly the rows this call stamped.
            var now = DateTime.UtcNow; now = new DateTime(now.Ticks - now.Ticks % 10, DateTimeKind.Utc);
            var result = new BulkInvoiceResult<T> { Requested = ids.Count };
            await using var tx = await _db.Database.BeginTransactionAsync();

            var seen = await probe(ids);
            var eligible = ids.Where(i => seen.TryGetValue(i, out var why) && why == null).ToList();
            var won = eligible.Count == 0 ? new List<Guid>() : await claim(eligible, now, by);
            // "Report Issued" only records that the documents were handed over; it never stops an invoice from being generated again.
            var invoices = eligible.Count == 0 ? new Dictionary<Guid, T>() : await load(eligible);

            foreach (var id in ids)
            {
                if (eligible.Contains(id) && invoices.TryGetValue(id, out var dto)) result.Issued.Add(dto);
                else result.Skipped.Add(new BulkInvoiceSkipDto { Id = id, Reason = !seen.TryGetValue(id, out var why) ? "Record not found." : why ?? "Invoice could not be generated." });
            }
            if (result.Issued.Count != eligible.Count) throw new InvalidOperationException("An invoice could not be generated; nothing was marked as issued.");

            if (won.Count > 0)
            {
                result.IssuedAtUtc = now;
                _audit.Record("invoice.report_issued", module, null, new { Count = won.Count, Ids = won });
                await _db.SaveChangesAsync();
            }
            await tx.CommitAsync();
            return result;
        });
    }
}
