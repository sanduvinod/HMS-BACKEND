using HMS.Application.Common.Interfaces;
using HMS.Application.Common;
using HMS.Application.DTOs;
using HMS.Application.Security;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System;

namespace HMS.Application.Services;

public class PrescriptionsService
{
    private readonly IAppDbContext _context;
    private readonly ICurrentUserService _currentUserService;
    private readonly INumberSequence _numbers;

    private readonly IDoctorAccess _doctors;

    public PrescriptionsService(IAppDbContext context, ICurrentUserService currentUserService, INumberSequence numbers, IDoctorAccess? doctors = null)
    {
        _context = context;
        _currentUserService = currentUserService;
        _numbers = numbers;
        _doctors = doctors ?? NoDoctorAccess.Instance;
    }

    /// <summary>A doctor sees only prescriptions of their own patients.</summary>
    private async Task<IQueryable<Prescription>> ForDoctor(IQueryable<Prescription> query)
    {
        var mine = await _doctors.AssignedPatientIdsAsync();
        return mine == null ? query : query.Where(p => mine.Contains(p.PatientId));
    }

    private IQueryable<Prescription> Filtered(IQueryable<Prescription> query, string? status, Guid? patientId)
    {
        var targetHospitalId = _currentUserService.HospitalId;
        if (targetHospitalId.HasValue && targetHospitalId != Guid.Empty)
        {
            query = query.Where(p => p.HospitalId == targetHospitalId.Value);
        }

        // "open" is the pharmacy queue: written but not fully dispensed.
        if (string.Equals(status?.Trim(), "open", StringComparison.OrdinalIgnoreCase))
            query = query.Where(p => p.Status == "Prescribed" || p.Status == "Partially Dispensed");
        else if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(p => p.Status.ToLower() == status.Trim().ToLower());

        if (patientId.HasValue && patientId.Value != Guid.Empty)
            query = query.Where(p => p.PatientId == patientId.Value);
        return query;
    }

    public async Task<List<PrescriptionDto>> GetPrescriptions(string? status = null, Guid? patientId = null)
    {
        var query = Filtered(await ForDoctor(_context.Prescriptions.Include(p => p.Items)), status, patientId);
        var list = await query.OrderByDescending(p => p.CreatedAtUtc).ToListAsync();

        var result = list.Select(p => MapToDto(p)).ToList();
        return result;
    }

    public async Task<PrescriptionPageDto> GetPrescriptionPage(string? status, Guid? patientId, int page, int pageSize)
    {
        page = Math.Max(page, 1); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = Filtered(await ForDoctor(_context.Prescriptions.AsNoTracking()), status, patientId);
        var total = await query.CountAsync();
        var rows = await query.OrderByDescending(p => p.CreatedAtUtc).ThenBy(p => p.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).Include(p => p.Items).ToListAsync();
        return new PrescriptionPageDto { Items = rows.Select(MapToDto).ToList(), TotalCount = total, Page = page, PageSize = pageSize };
    }

    public async Task<PrescriptionDto> CreatePrescription(CreatePrescriptionRequest request)
    {
        var targetHospitalId = _currentUserService.HospitalId;
        if (!targetHospitalId.HasValue || targetHospitalId == Guid.Empty)
        {
            throw AppException.Http(400, new { message = "Active hospital context is required to create a prescription." });
        }

        if (request.Items == null || request.Items.Count == 0)
        {
            throw AppException.Http(400, new { message = "At least one prescription medicine item is required." });
        }

        // A doctor prescribes only for their own patients, under their own name.
        var restrictedDoctor = await _doctors.RestrictedDoctorIdAsync();
        if (restrictedDoctor != null)
        {
            await _doctors.EnsurePatientAsync(request.PatientId);
            if (request.DoctorId.HasValue && request.DoctorId.Value != restrictedDoctor.Value)
                throw AppException.Forbidden("You can only prescribe under your own name.");
            request.DoctorId = restrictedDoctor.Value;
        }

        var rxNum = $"RX-{await _numbers.NextAsync(targetHospitalId.Value, "prescription"):D5}";

        Guid? admissionId = request.AdmissionId;
        if (!admissionId.HasValue)
        {
            var activeAdmission = await _context.Admissions
                .FirstOrDefaultAsync(a => a.PatientId == request.PatientId && a.HospitalId == targetHospitalId.Value && a.Status == "Admitted");
            if (activeAdmission != null)
            {
                admissionId = activeAdmission.Id;
            }
        }

        decimal total = 0;
        var items = new List<PrescriptionItem>();
        foreach (var item in request.Items)
        {
            if (string.IsNullOrWhiteSpace(item.MedicineName))
                throw AppException.Http(400, new { message = "Medicine name cannot be empty." });

            var medName = item.MedicineName.Trim();
            var medMaster = await _context.Medicines
                .FirstOrDefaultAsync(m => m.HospitalId == targetHospitalId.Value && m.Name.ToLower() == medName.ToLower());

            decimal unitPrice = item.UnitPrice > 0 ? item.UnitPrice : (medMaster?.UnitPrice ?? 0.00m);
            int qty = item.Quantity > 0 ? item.Quantity : 10;
            var lineTotal = qty * unitPrice;
            total += lineTotal;

            items.Add(new PrescriptionItem
            {
                Id = Guid.NewGuid(),
                MedicineName = medName,
                Dose = item.Dose?.Trim() ?? string.Empty,
                Form = string.IsNullOrWhiteSpace(item.Form) ? (medMaster?.Form ?? "Tablet") : item.Form.Trim(),
                Route = string.IsNullOrWhiteSpace(item.Route) ? "Oral" : item.Route.Trim(),
                Frequency = string.IsNullOrWhiteSpace(item.Frequency) ? "1-0-1" : item.Frequency.Trim(),
                Duration = string.IsNullOrWhiteSpace(item.Duration) ? "5 days" : item.Duration.Trim(),
                Quantity = qty,
                UnitPrice = unitPrice,
                LineTotal = lineTotal,
                Instructions = item.Instructions?.Trim(),
                BatchNumber = medMaster?.BatchNumber,
                ExpiryDate = medMaster?.ExpiryDate
            });
        }

        var rx = new Prescription
        {
            Id = Guid.NewGuid(),
            HospitalId = targetHospitalId.Value,
            PrescriptionNumber = rxNum,
            ConsultationId = request.ConsultationId,
            AdmissionId = admissionId,
            PatientId = request.PatientId,
            PatientName = request.PatientName.Trim(),
            DoctorId = request.DoctorId,
            DoctorName = request.DoctorName.Trim(),
            PrescriptionDate = DateOnly.FromDateTime(DateTime.UtcNow),
            TotalAmount = total,
            AmountReceived = request.AmountReceived,
            Status = "Prescribed",
            Items = items,
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };

        _context.Prescriptions.Add(rx);

        if (admissionId.HasValue)
        {
            var admission = await _context.Admissions.Include(a => a.Charges).FirstOrDefaultAsync(a => a.Id == admissionId.Value);
            if (admission != null && admission.Status == "Admitted")
            {
                admission.Charges.Add(new AdmissionCharge
                {
                    Id = Guid.NewGuid(),
                    HospitalId = targetHospitalId.Value,
                    AdmissionId = admission.Id,
                    Category = "Pharmacy",
                    Description = $"Pharmacy Prescription {rx.PrescriptionNumber} ({items.Count} items)",
                    UnitPrice = rx.TotalAmount,
                    Quantity = 1,
                    TotalPrice = rx.TotalAmount,
                    ChargeDate = DateOnly.FromDateTime(DateTime.UtcNow)
                });
                admission.GrossTotal = admission.Charges.Sum(c => c.TotalPrice);
                admission.NetTotal = Math.Max(0, admission.GrossTotal - admission.DiscountAmount);
                admission.BalanceDue = admission.NetTotal - admission.AdvancePaid;
            }
        }

        await _context.SaveChangesAsync();

        return MapToDto(rx);
    }

    public async Task<object?> Dispense(Guid id, bool amountReceived = true)
    {
        var rx = await (await ForDoctor(_context.Prescriptions.Include(p => p.Items))).FirstOrDefaultAsync(p => p.Id == id);
        if (rx == null) throw AppException.Http(404, new { message = "Prescription not found" });

        if (rx.Status == "Dispensed")
        {
            throw AppException.Http(400, new { message = "Prescription has already been dispensed." });
        }

        // A part-sold prescription is finished at the counter, not deducted again in full.
        if (rx.Status == "Partially Dispensed")
            throw AppException.Http(400, new { message = "This prescription is partly dispensed. Sell the remaining medicines from the pharmacy counter." });

        foreach (var item in rx.Items)
        {
            var med = await _context.Medicines
                .FirstOrDefaultAsync(m => m.HospitalId == rx.HospitalId && m.Name.ToLower() == item.MedicineName.ToLower());
            if (med != null)
            {
                var today = DateOnly.FromDateTime(DateTime.Now);
                var batches = await _context.MedicineBatches
                    .Where(b => b.MedicineId == med.Id && b.HospitalId == rx.HospitalId && b.Quantity > 0 && b.ExpiryDate >= today)
                    .OrderBy(b => b.ExpiryDate).ToListAsync();
                if (batches.Count > 0 || await _context.MedicineBatches.AnyAsync(b => b.MedicineId == med.Id))
                {
                    if (batches.Sum(b => b.Quantity) < item.Quantity)
                        throw AppException.Http(409, new { code = "STOCK_UNAVAILABLE", message = $"Not enough unexpired stock of {med.Name} to dispense {item.Quantity}." });
                    var remaining = item.Quantity;
                    foreach (var b in batches)
                    {
                        if (remaining == 0) break;
                        var take = Math.Min(b.Quantity, remaining);
                        b.Quantity -= take;
                        remaining -= take;
                        item.BatchNumber = item.BatchNumber == null ? b.BatchNumber : item.BatchNumber + ", " + b.BatchNumber;
                        item.ExpiryDate ??= b.ExpiryDate;
                    }
                    med.StockQuantity = Math.Max(0, med.StockQuantity - item.Quantity);
                }
                else
                {
                    med.StockQuantity = Math.Max(0, med.StockQuantity - item.Quantity);
                    item.BatchNumber = med.BatchNumber;
                    item.ExpiryDate = med.ExpiryDate;
                }
            }
            item.DispensedQuantity = item.Quantity;
        }

        rx.Status = "Dispensed";
        rx.AmountReceived = amountReceived;
        rx.UpdatedAtUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        return new { message = "Prescription marked as dispensed", prescription = MapToDto(rx) };
    }

    private static PrescriptionDto MapToDto(Prescription p)
    {
        return new PrescriptionDto
        {
            Id = p.Id,
            HospitalId = p.HospitalId,
            PrescriptionNumber = p.PrescriptionNumber,
            ConsultationId = p.ConsultationId,
            AdmissionId = p.AdmissionId,
            PatientId = p.PatientId,
            PatientName = p.PatientName,
            DoctorId = p.DoctorId,
            DoctorName = p.DoctorName,
            PrescriptionDate = p.PrescriptionDate,
            TotalAmount = p.TotalAmount,
            AmountReceived = p.AmountReceived,
            Status = p.Status,
            CreatedAtUtc = p.CreatedAtUtc,
            Items = p.Items.Select(i => new PrescriptionItemDto
            {
                MedicineName = i.MedicineName,
                Dose = i.Dose,
                Form = i.Form,
                Route = i.Route,
                Frequency = i.Frequency,
                Duration = i.Duration,
                Quantity = i.Quantity,
                UnitPrice = i.UnitPrice,
                LineTotal = i.LineTotal,
                Instructions = i.Instructions,
                BatchNumber = i.BatchNumber,
                ExpiryDate = i.ExpiryDate,
                DispensedQuantity = i.DispensedQuantity
            }).ToList()
        };
    }
}
