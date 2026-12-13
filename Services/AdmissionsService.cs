using HMS.Application.Common.Interfaces;
using HMS.Application.Common;
using HMS.Application.DTOs;
using HMS.Application.Security;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System;

namespace HMS.Application.Services;

public class AdmissionsService
{
    private readonly IAppDbContext _context;
    private readonly ICurrentUserService _currentUserService;
    private readonly INumberSequence _numbers;
    private readonly IAuditLog _audit;
    private readonly IDoctorAccess _doctors;
    private readonly DoctorAssignmentsService? _assignments;

    public AdmissionsService(IAppDbContext context, ICurrentUserService currentUserService, INumberSequence numbers, IAuditLog audit,
        IDoctorAccess? doctors = null, DoctorAssignmentsService? assignments = null)
    {
        _context = context;
        _currentUserService = currentUserService;
        _numbers = numbers;
        _audit = audit;
        _doctors = doctors ?? NoDoctorAccess.Instance;
        _assignments = assignments;
    }

    /// <summary>A doctor sees only admissions of patients currently assigned to them for IP care.</summary>
    private async Task<IQueryable<Admission>> VisibleAdmissions(IQueryable<Admission> query)
    {
        var ids = await _doctors.AssignedPatientIdsAsync(PatientDoctorAssignment.Ip);
        return ids == null ? query : query.Where(a => ids.Contains(a.PatientId));
    }

    private void BedEvent(string action, Bed bed, string? patient, string? admission, string? otherBed = null, string? from = null) =>
        _audit.Record(action, nameof(Bed), bed.Id.ToString(), new { by = _currentUserService.Username, Bed = bed.BedNumber, Patient = patient, Admission = admission, Other = otherBed, From = from });

    public async Task<List<AdmissionDto>> GetAdmissions(string? status = null)
    {
        var query = (await VisibleAdmissions(_context.Admissions))
            .Include(a => a.Patient)
            .Include(a => a.Doctor).ThenInclude(d => d.Employee)
            .Include(a => a.Room)
            .Include(a => a.Bed).ThenInclude(b => b.Ward)
            .Include(a => a.Charges)
            .Include(a => a.BedStays)
            .Include(a => a.Payments)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(a => a.Status.ToLower() == status.Trim().ToLower());
        }

        var list = await query
            .OrderByDescending(a => a.AdmissionDate)
            .ToListAsync();

        var result = list.Select(a => MapToDto(a, null, null, null, null, _currentUserService)).ToList();
        return result;
    }

    public async Task<AdmissionPageDto> GetAdmissionPage(AdmissionListQuery q)
    {
        var hospitalId = _currentUserService.HospitalId;
        var page = Math.Max(q.Page, 1);
        var pageSize = Math.Clamp(q.PageSize, 1, 100);

        var all = (await VisibleAdmissions(_context.Admissions.AsNoTracking())).AsQueryable();
        if (hospitalId.HasValue && hospitalId != Guid.Empty) all = all.Where(a => a.HospitalId == hospitalId.Value);

        var scoped = all;
        var term = q.Search?.Trim().ToLower();
        if (!string.IsNullOrEmpty(term))
            scoped = scoped.Where(a => a.AdmissionNumber.ToLower().Contains(term) || a.Patient.FullName.ToLower().Contains(term)
                || a.Patient.Uhid.ToLower().Contains(term) || a.Bed.BedNumber.ToLower().Contains(term)
                || a.Doctor.Employee.FirstName.ToLower().Contains(term) || a.Doctor.Employee.LastName.ToLower().Contains(term));
        if (q.From.HasValue) { var from = DateTime.SpecifyKind(q.From.Value.ToDateTime(TimeOnly.MinValue), DateTimeKind.Local).ToUniversalTime(); scoped = scoped.Where(a => a.AdmissionDate >= from); }
        if (q.To.HasValue) { var to = DateTime.SpecifyKind(q.To.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Local).ToUniversalTime(); scoped = scoped.Where(a => a.AdmissionDate < to); }
        if (!string.IsNullOrWhiteSpace(q.Stay)) { var stay = q.Stay.Trim().ToLower(); scoped = scoped.Where(a => a.Status.ToLower() == stay); }

        var totals = await scoped.GroupBy(_ => 1).Select(g => new
        {
            Count = g.Count(), Billed = g.Sum(a => a.NetTotal), Collected = g.Sum(a => a.AdvancePaid > a.NetTotal ? a.NetTotal : a.AdvancePaid), Due = g.Sum(a => a.BalanceDue > 0 ? a.BalanceDue : 0),
            Unpaid = g.Count(a => a.BalanceDue > 0 && a.AdvancePaid <= 0),
            Part = g.Count(a => a.BalanceDue > 0 && a.AdvancePaid > 0),
            Refund = g.Count(a => a.BalanceDue < 0),
        }).FirstOrDefaultAsync();
        var periodCount = totals?.Count ?? 0;
        var statusCounts = new Dictionary<string, int>
        {
            ["Unpaid"] = totals?.Unpaid ?? 0, ["Part paid"] = totals?.Part ?? 0, ["Refund pending"] = totals?.Refund ?? 0,
            ["Settled"] = periodCount - (totals?.Unpaid ?? 0) - (totals?.Part ?? 0) - (totals?.Refund ?? 0),
        };

        var filtered = scoped;
        var status = q.Status?.Trim().ToLower();
        if (status == "unpaid") filtered = filtered.Where(a => a.BalanceDue > 0 && a.AdvancePaid <= 0);
        else if (status == "part paid") filtered = filtered.Where(a => a.BalanceDue > 0 && a.AdvancePaid > 0);
        else if (status == "refund pending") filtered = filtered.Where(a => a.BalanceDue < 0);
        else if (status == "settled") filtered = filtered.Where(a => a.BalanceDue == 0);
        var totalCount = string.IsNullOrWhiteSpace(status) ? periodCount : await filtered.CountAsync();
        var totalAll = await all.CountAsync();

        var desc = !string.Equals(q.SortOrder, "asc", StringComparison.OrdinalIgnoreCase);
        IOrderedQueryable<Admission> ordered = (q.SortBy?.ToLowerInvariant()) switch
        {
            "number" => desc ? filtered.OrderByDescending(a => a.AdmissionNumber) : filtered.OrderBy(a => a.AdmissionNumber),
            "patient" => desc ? filtered.OrderByDescending(a => a.Patient.FullName) : filtered.OrderBy(a => a.Patient.FullName),
            "bed" => desc ? filtered.OrderByDescending(a => a.Bed.BedNumber) : filtered.OrderBy(a => a.Bed.BedNumber),
            "total" => desc ? filtered.OrderByDescending(a => a.NetTotal) : filtered.OrderBy(a => a.NetTotal),
            "paid" => desc ? filtered.OrderByDescending(a => a.AdvancePaid) : filtered.OrderBy(a => a.AdvancePaid),
            "due" => desc ? filtered.OrderByDescending(a => a.BalanceDue) : filtered.OrderBy(a => a.BalanceDue),
            "stay" => desc ? filtered.OrderByDescending(a => a.Status) : filtered.OrderBy(a => a.Status),
            _ => desc ? filtered.OrderByDescending(a => a.AdmissionDate) : filtered.OrderBy(a => a.AdmissionDate),
        };
        var ids = await ordered.ThenBy(a => a.Id).Skip((page - 1) * pageSize).Take(pageSize).Select(a => a.Id).ToListAsync();
        var rows = await _context.Admissions.AsNoTracking()
            .Include(a => a.Patient).Include(a => a.Doctor).ThenInclude(d => d.Employee)
            .Include(a => a.Room).Include(a => a.Bed).ThenInclude(b => b.Ward)
            .Include(a => a.Charges).Include(a => a.Payments)
            .Where(a => ids.Contains(a.Id)).ToListAsync();

        return new AdmissionPageDto
        {
            Items = ids.Select(id => rows.First(r => r.Id == id)).Select(a => MapToDto(a, null, null, null, null, _currentUserService)).ToList(),
            TotalCount = totalCount, TotalAll = totalAll, PeriodCount = periodCount,
            PeriodBilled = Math.Round(totals?.Billed ?? 0, 2), PeriodCollected = Math.Round(totals?.Collected ?? 0, 2), PeriodDue = Math.Round(totals?.Due ?? 0, 2),
            StatusCounts = statusCounts, Page = page, PageSize = pageSize,
        };
    }

    public async Task<DoctorIpChargePageDto> GetDoctorCharges(Guid doctorId, int page, int pageSize)
    {
        var hospitalId = _currentUserService.HospitalId;
        // A doctor can only see their own charges, whatever doctor id the request names.
        var me = await _doctors.RestrictedDoctorIdAsync();
        if (me != null && me.Value != doctorId) throw AppException.NotFound("Record not found.");
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = _context.AdmissionCharges.AsNoTracking().Where(c => c.DoctorId == doctorId);
        if (hospitalId.HasValue && hospitalId != Guid.Empty) query = query.Where(c => c.HospitalId == hospitalId.Value);
        var count = await query.CountAsync();
        var amount = count == 0 ? 0 : await query.SumAsync(c => c.TotalPrice);
        var rows = await query.OrderByDescending(c => c.ChargeDate).ThenByDescending(c => c.CreatedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(c => new DoctorIpChargeDto
            {
                ChargeId = c.Id, AdmissionId = c.AdmissionId, AdmissionNumber = c.Admission.AdmissionNumber, PatientName = c.Admission.Patient.FullName,
                Description = c.Description, Category = c.Category, UnitPrice = c.UnitPrice, Quantity = c.Quantity, TotalPrice = c.TotalPrice,
                ChargeDate = c.ChargeDate, StayStatus = c.Admission.Status,
            }).ToListAsync();
        return new DoctorIpChargePageDto { Items = rows, TotalCount = count, TotalAmount = amount, Page = page, PageSize = pageSize };
    }

    public async Task<AdmissionDto> GetAdmissionById(Guid id)
    {
        await _doctors.EnsureAdmissionAsync(id);
        var a = await _context.Admissions
            .Include(x => x.Patient)
            .Include(x => x.Doctor).ThenInclude(d => d.Employee)
            .Include(x => x.Room)
            .Include(x => x.Bed)
            .Include(x => x.Charges)
            .Include(x => x.BedStays)
            .Include(x => x.Payments)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (a == null)
            throw AppException.Http(404, new { message = "Admission not found." });

        return await WithOrdersAsync(MapToDto(a, null, null, null, null, _currentUserService));
    }

    public async Task<AdmissionDto> CreateAdmission(CreateAdmissionRequest request)
    {
        if (_currentUserService.HospitalId == null)
            throw AppException.Http(400, new { message = "Hospital context is required." });

        var hospitalId = _currentUserService.HospitalId.Value;

        // A doctor can admit only their own patients, under their own name.
        var restrictedDoctor = await _doctors.RestrictedDoctorIdAsync();
        if (restrictedDoctor != null)
        {
            await _doctors.EnsurePatientAsync(request.PatientId);
            if (request.DoctorId != restrictedDoctor.Value) throw AppException.Forbidden("You can only admit patients under your own name.");
        }

        var activeAdmission = await _context.Admissions.AnyAsync(a => a.PatientId == request.PatientId && a.HospitalId == hospitalId && a.Status == "Admitted");
        if (activeAdmission)
            throw AppException.Http(400, new { message = "Patient already has an active admission." });

        var patient = await _context.Patients.FirstOrDefaultAsync(p => p.Id == request.PatientId && p.HospitalId == hospitalId);
        if (patient == null)
            throw AppException.Http(400, new { message = "Patient not found." });

        var doctor = await _context.Doctors
            .Include(d => d.Employee)
            .Include(d => d.TariffSchedules.Where(t => t.IsCurrent))
            .FirstOrDefaultAsync(d => d.Id == request.DoctorId && d.HospitalId == hospitalId);
        if (doctor == null)
            throw AppException.Http(400, new { message = "Doctor not found." });

        var bed = await _context.Beds.Include(b => b.Ward).FirstOrDefaultAsync(b => b.Id == request.BedId && b.HospitalId == hospitalId);
        if (bed == null)
            throw AppException.Http(400, new { message = "Bed not found." });

        var roomId = request.RoomId ?? bed.RoomId;
        Room? room = null;
        if (roomId.HasValue)
        {
            room = await _context.Rooms.FirstOrDefaultAsync(r => r.Id == roomId.Value && r.HospitalId == hospitalId)
                ?? throw AppException.Http(400, new { message = "Room not found." });
            if (bed.RoomId.HasValue && bed.RoomId != room.Id)
                throw AppException.Http(400, new { message = "The bed does not belong to the selected room." });
        }
        if (string.IsNullOrWhiteSpace(request.AdmissionReason))
            throw AppException.Http(400, new { message = "Enter the admission reason." });
        if (request.InitialDeposit < 0)
            throw AppException.Http(400, new { message = "Deposit cannot be negative." });
        var initialMode = NormalizeMode(request.InitialPaymentMode);
        if (request.InitialDeposit > 0) ValidatePayment(initialMode, request.InitialPaymentReference);
        var dailyRate = room?.DailyRate ?? bed.DailyRate;

        if (bed.Status != "Available")
            throw AppException.Http(400, new { message = $"Bed '{bed.BedNumber}' is currently {bed.Status}." });

        var year = DateTime.UtcNow.Year;
        var seq = await _numbers.NextAsync(hospitalId, $"admission:{year}");
        var admissionNumber = $"ADM-{year}-{seq:D4}";

        var currentTariff = doctor.TariffSchedules.FirstOrDefault(t => t.IsCurrent);
        decimal docFee = currentTariff?.IpVisitFee ?? 0.00m;

        var admission = new Admission
        {
            Id = Guid.NewGuid(),
            HospitalId = hospitalId,
            AdmissionNumber = admissionNumber,
            PatientId = patient.Id,
            DoctorId = doctor.Id,
            RoomId = room?.Id,
            BedId = bed.Id,
            AdmissionDate = DateTime.UtcNow,
            AdmissionReason = request.AdmissionReason.Trim(),
            Status = "Admitted",
            RoomTier = room?.PricingTier ?? "Ward",
            IsAc = room?.IsAc ?? false,
            DailyRoomRate = dailyRate,
            DoctorIpVisitFee = docFee,
            CalculatedDays = 1,
            History = HistoryLine(null, $"Admitted to bed {bed.BedNumber}" + (room != null ? $" (room {room.RoomNumber})" : ""))
        };

        admission.BedStays.Add(NewStay(admission, bed, room, dailyRate, admission.AdmissionDate));
        BedStayBilling.Rebuild(admission, DateTime.UtcNow, null, c => _context.AdmissionCharges.Remove(c));

        var doctorName = DoctorDisplayName(doctor);
        admission.Charges.Add(new AdmissionCharge
        {
            Id = Guid.NewGuid(),
            HospitalId = hospitalId,
            AdmissionId = admission.Id,
            Category = "DoctorVisit",
            Description = $"IP Inpatient Consultation - {doctorName} ({doctor.Specialization})",
            UnitPrice = docFee,
            Quantity = 1,
            TotalPrice = docFee,
            ChargeDate = DateOnly.FromDateTime(DateTime.Now),
            DoctorId = doctor.Id,
            DoctorName = doctorName
        });

        if (request.InitialDeposit > 0)
        {
            admission.Payments.Add(new AdmissionPayment
            {
                Id = Guid.NewGuid(),
                HospitalId = hospitalId,
                AdmissionId = admission.Id,
                Amount = request.InitialDeposit,
                PaymentMode = initialMode,
                TransactionReference = request.InitialPaymentReference?.Trim(),
                PaymentDate = DateTime.UtcNow,
                ReceiptNumber = $"RCP-{year}-{await _numbers.NextAsync(hospitalId, $"receipt:{year}"):D5}"
            });
        }

        BedEvent("bed.occupied", bed, patient.FullName, admission.AdmissionNumber, from: bed.Status);
        bed.Status = "Occupied";
        bed.CurrentPatientId = patient.Id;
        await ApplyMemberDiscountAsync(admission);
        RecalculateTotals(admission);

        _context.Admissions.Add(admission);
        // The admitting doctor can see the patient from now on (added in the same save).
        if (_assignments != null) await _assignments.EnsureAssigned(patient.Id, doctor.Id, PatientDoctorAssignment.Ip, PatientDoctorAssignment.SourceAdmission);
        await _context.SaveChangesAsync();

        return MapToDto(admission, patient, doctor, room, bed, _currentUserService);
    }

    public async Task<AdmissionDto> AddCharge(Guid id, AddAdmissionChargeRequest request)
    {
        await _doctors.EnsureAdmissionAsync(id);
        var admission = await _context.Admissions
            .Include(a => a.Charges)
            .Include(a => a.BedStays)
            .Include(a => a.Payments)
            .Include(a => a.Patient)
            .Include(a => a.Doctor).ThenInclude(d => d.Employee)
            .Include(a => a.Room)
            .Include(a => a.Bed).ThenInclude(b => b.Ward)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (admission == null)
            throw AppException.Http(404, new { message = "Admission not found." });

        if (admission.Status != "Admitted")
            throw AppException.Http(400, new { message = "Cannot add charges to a discharged admission." });

        if (string.IsNullOrWhiteSpace(request.Description) || request.UnitPrice < 0 || request.Quantity < 1)
            throw AppException.Http(400, new { message = "Valid description, positive unit price, and quantity >= 1 are required." });

        var total = request.UnitPrice * request.Quantity;
        Doctor? billedDoctor = null;
        if (request.DoctorId.HasValue)
        {
            billedDoctor = await _context.Doctors.Include(d => d.Employee)
                .FirstOrDefaultAsync(d => d.Id == request.DoctorId.Value && d.HospitalId == admission.HospitalId && d.IsActive)
                ?? throw AppException.Http(400, new { message = "Select an active doctor." });
        }
        var today = DateOnly.FromDateTime(DateTime.Now);
        var chargeDay = request.ChargeDate ?? today;
        var charge = new AdmissionCharge
        {
            Id = Guid.NewGuid(),
            HospitalId = admission.HospitalId,
            AdmissionId = admission.Id,
            Category = string.IsNullOrWhiteSpace(request.Category) ? (billedDoctor != null ? "DoctorVisit" : "Other") : request.Category.Trim(),
            Description = request.Description.Trim(),
            UnitPrice = request.UnitPrice,
            Quantity = request.Quantity,
            TotalPrice = total,
            ChargeDate = chargeDay,
            DoctorId = billedDoctor?.Id,
            DoctorName = billedDoctor == null ? null : DoctorDisplayName(billedDoctor)
        };

        admission.Charges.Add(charge);
        if (billedDoctor == null && admission.Patient != null)
            await DiagnosticOrdering.AddAsync(_context, _numbers, admission.HospitalId, admission.PatientId, admission.Patient.FullName, admission.Doctor == null ? null : DoctorDisplayName(admission.Doctor),
                "IP admission " + admission.AdmissionNumber, null, admission.Id, charge.Category, charge.Description, charge.Quantity);
        admission.History = HistoryLine(admission.History,
            $"Service added: {charge.Description} × {charge.Quantity} = {charge.TotalPrice:0.00}" + (charge.DoctorName != null ? $" · {charge.DoctorName}" : ""));
        await ApplyMemberDiscountAsync(admission);
        RecalculateTotals(admission);

        await _context.SaveChangesAsync();
        return await WithOrdersAsync(MapToDto(admission, null, null, null, null, _currentUserService));
    }

    public async Task<AdmissionDto> AddPayment(Guid id, AddAdmissionPaymentRequest request)
    {
        await _doctors.EnsureAdmissionAsync(id);
        var admission = await _context.Admissions
            .Include(a => a.Charges)
            .Include(a => a.BedStays)
            .Include(a => a.Payments)
            .Include(a => a.Patient)
            .Include(a => a.Doctor).ThenInclude(d => d.Employee)
            .Include(a => a.Room)
            .Include(a => a.Bed).ThenInclude(b => b.Ward)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (admission == null)
            throw AppException.Http(404, new { message = "Admission not found." });

        if (request.Amount <= 0)
            throw AppException.Http(400, new { message = "Payment amount must be greater than zero." });
        var mode = NormalizeMode(request.PaymentMode);
        ValidatePayment(mode, request.TransactionReference);
        var today = DateOnly.FromDateTime(DateTime.Now);
        var paymentDay = request.PaymentDate ?? today;

        var receiptYear = DateTime.UtcNow.Year;
        var receiptSeq = await _numbers.NextAsync(admission.HospitalId, $"receipt:{receiptYear}");
        var payment = new AdmissionPayment
        {
            Id = Guid.NewGuid(),
            HospitalId = admission.HospitalId,
            AdmissionId = admission.Id,
            Amount = request.Amount,
            PaymentMode = mode,
            TransactionReference = request.TransactionReference?.Trim(),
            PaymentDate = paymentDay == today ? DateTime.UtcNow : paymentDay.ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc),
            ReceiptNumber = $"RCP-{receiptYear}-{receiptSeq:D5}"
        };

        admission.Payments.Add(payment);
        admission.History = HistoryLine(admission.History, $"Payment received {payment.Amount:0.00} · {mode} · {payment.ReceiptNumber}");
        await ApplyMemberDiscountAsync(admission);
        RecalculateTotals(admission);

        await _context.SaveChangesAsync();
        return MapToDto(admission, null, null, null, null, _currentUserService);
    }

    public async Task<AdmissionDto> CalculateBill(Guid id)
    {
        await _doctors.EnsureAdmissionAsync(id);
        var admission = await _context.Admissions
            .Include(a => a.Charges)
            .Include(a => a.BedStays)
            .Include(a => a.Payments)
            .Include(a => a.Patient)
            .Include(a => a.Doctor).ThenInclude(d => d.Employee)
            .Include(a => a.Room)
            .Include(a => a.Bed).ThenInclude(b => b.Ward)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (admission == null)
            throw AppException.Http(404, new { message = "Admission not found." });

        if (admission.Status != "Admitted")
            throw AppException.Http(400, new { message = "A discharged bill cannot accrue new room charges." });

        EnsureStay(admission);
        BedStayBilling.Rebuild(admission, DateTime.UtcNow, null, c => _context.AdmissionCharges.Remove(c));

        await ApplyMemberDiscountAsync(admission);
        RecalculateTotals(admission);
        await _context.SaveChangesAsync();

        return await WithOrdersAsync(MapToDto(admission, null, null, null, null, _currentUserService));
    }

    public async Task<AdmissionDto> DischargePatient(Guid id, bool allowUnpaid = false)
    {
        await _doctors.EnsureAdmissionAsync(id);
        var admission = await _context.Admissions
            .Include(a => a.Charges)
            .Include(a => a.BedStays)
            .Include(a => a.Payments)
            .Include(a => a.Patient)
            .Include(a => a.Doctor).ThenInclude(d => d.Employee)
            .Include(a => a.Room)
            .Include(a => a.Bed).ThenInclude(b => b.Ward)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (admission == null)
            throw AppException.Http(404, new { message = "Admission not found." });

        if (admission.Status == "Discharged")
            throw AppException.Http(400, new { message = "Patient is already discharged." });

        var leftAt = DateTime.UtcNow;
        EnsureStay(admission);
        BedStayBilling.Rebuild(admission, leftAt, leftAt, c => _context.AdmissionCharges.Remove(c));
        await ApplyMemberDiscountAsync(admission);
        RecalculateTotals(admission);

        if (admission.BalanceDue > 0 && !allowUnpaid)
        {
            throw AppException.Http(400, new {
                message = $"Cannot discharge patient with an outstanding balance of {admission.BalanceDue:C}. Clear the balance first or provide allowUnpaid=true authorization.",
                balanceDue = admission.BalanceDue
            });
        }

        if (admission.BalanceDue > 0 && allowUnpaid)
        {
            if (!_currentUserService.Has(Permissions.AdmissionsDischargeUnpaid))
            {
                throw AppException.Http(403, new { code = "FORBIDDEN", message = "Discharging with a balance due needs the 'Discharge with balance due' permission." });
            }
        }

        admission.Status = "Discharged";
        admission.DischargeDate = leftAt;
        foreach (var open in admission.BedStays.Where(x => x.ToUtc == null)) open.ToUtc = leftAt;
        admission.History = HistoryLine(admission.History, admission.BalanceDue < 0
            ? $"Discharged · refund pending {-admission.BalanceDue:0.00}"
            : admission.BalanceDue > 0 ? $"Discharged with balance due {admission.BalanceDue:0.00}" : "Discharged · settled");

        var bed = await _context.Beds.FirstOrDefaultAsync(b => b.Id == admission.BedId);
        if (bed != null)
        {
            BedEvent("bed.released", bed, admission.Patient?.FullName, admission.AdmissionNumber);
            bed.Status = "Cleaning required";
            bed.CurrentPatientId = null;
            bed.CurrentCleaningCycle++;
            await HousekeepingService.QueueBedCleaningAsync(_context, _numbers, bed);
        }

        await _context.SaveChangesAsync();
        return MapToDto(admission, null, null, null, null, _currentUserService);
    }

    public async Task<AdmissionDto> TransferPatient(Guid id, TransferAdmissionRequest request)
    {
        await _doctors.EnsureAdmissionAsync(id);
        var admission = await _context.Admissions
            .Include(a => a.Charges)
            .Include(a => a.BedStays)
            .Include(a => a.Payments)
            .Include(a => a.Patient)
            .Include(a => a.Doctor).ThenInclude(d => d.Employee)
            .Include(a => a.Room)
            .Include(a => a.Bed).ThenInclude(b => b.Ward)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (admission == null)
            throw AppException.Http(404, new { message = "Admission not found." });

        if (admission.Status != "Admitted")
            throw AppException.Http(400, new { message = "Cannot transfer a discharged patient." });

        var newBed = await _context.Beds.Include(b => b.Ward).FirstOrDefaultAsync(b => b.Id == request.NewBedId && b.HospitalId == admission.HospitalId);
        if (newBed == null)
            throw AppException.Http(400, new { message = "Destination bed not found." });

        var newRoomId = request.NewRoomId ?? newBed.RoomId;
        Room? newRoom = null;
        if (newRoomId.HasValue)
        {
            newRoom = await _context.Rooms.FirstOrDefaultAsync(r => r.Id == newRoomId.Value && r.HospitalId == admission.HospitalId)
                ?? throw AppException.Http(400, new { message = "Destination room not found." });
            if (newBed.RoomId.HasValue && newBed.RoomId != newRoom.Id)
                throw AppException.Http(400, new { message = "Destination bed does not belong to the selected room." });
        }

        if (newBed.Id == admission.BedId)
            throw AppException.Http(400, new { message = "The patient is already in this bed." });
        if (newBed.Status != "Available")
            throw AppException.Http(400, new { message = $"Bed '{newBed.BedNumber}' is currently {newBed.Status}." });

        var oldBed = await _context.Beds.FirstOrDefaultAsync(b => b.Id == admission.BedId);
        if (oldBed != null)
        {
            BedEvent("bed.transferred_out", oldBed, admission.Patient?.FullName, admission.AdmissionNumber, newBed.BedNumber);
            oldBed.Status = "Cleaning required";
            oldBed.CurrentPatientId = null;
            oldBed.CurrentCleaningCycle++;
            await HousekeepingService.QueueBedCleaningAsync(_context, _numbers, oldBed);
        }

        BedEvent("bed.transferred_in", newBed, admission.Patient?.FullName, admission.AdmissionNumber, oldBed?.BedNumber);
        newBed.Status = "Occupied";
        newBed.CurrentPatientId = admission.PatientId;

        var fromBed = oldBed?.BedNumber ?? "?";
        EnsureStay(admission);
        var movedAt = DateTime.UtcNow;
        foreach (var open in admission.BedStays.Where(x => x.ToUtc == null)) open.ToUtc = movedAt;
        admission.RoomId = newRoom?.Id;
        admission.BedId = newBed.Id;
        admission.RoomTier = newRoom?.PricingTier ?? "Ward";
        admission.IsAc = newRoom?.IsAc ?? false;
        admission.DailyRoomRate = newRoom?.DailyRate ?? newBed.DailyRate;
        admission.History = HistoryLine(admission.History, $"Transfer {fromBed} → {newBed.BedNumber}" + (string.IsNullOrWhiteSpace(request.Reason) ? "" : $" · {request.Reason.Trim()}"));

        admission.BedStays.Add(NewStay(admission, newBed, newRoom, admission.DailyRoomRate, movedAt));
        BedStayBilling.Rebuild(admission, movedAt, null, c => _context.AdmissionCharges.Remove(c));
        await ApplyMemberDiscountAsync(admission);
        RecalculateTotals(admission);

        if (!string.IsNullOrWhiteSpace(request.Reason))
        {
            admission.Charges.Add(new AdmissionCharge
            {
                Id = Guid.NewGuid(),
                HospitalId = admission.HospitalId,
                AdmissionId = admission.Id,
                Category = "Procedure",
                Description = $"Bed transfer to {newBed.BedNumber}: {request.Reason}",
                UnitPrice = 0,
                Quantity = 1,
                TotalPrice = 0,
                ChargeDate = DateOnly.FromDateTime(DateTime.UtcNow)
            });
        }

        await _context.SaveChangesAsync();
        return MapToDto(admission, admission.Patient, admission.Doctor, newRoom, newBed, _currentUserService);
    }

    public async Task<AdmissionDto> UpdateCharge(Guid id, Guid chargeId, UpdateAdmissionChargeRequest request)
    {
        var admission = await LoadOpenAsync(id);
        var charge = admission.Charges.FirstOrDefault(c => c.Id == chargeId)
            ?? throw AppException.Http(404, new { message = "Charge not found." });
        if (request.Quantity is < 1 or > 99)
            throw AppException.Http(400, new { message = "Quantity must be a whole number from 1 to 99." });
        if (request.Quantity > charge.Quantity && admission.Patient != null && DiagnosticOrdering.IsDiagnostic(charge.Category))
            await DiagnosticOrdering.AddAsync(_context, _numbers, admission.HospitalId, admission.PatientId, admission.Patient.FullName, admission.Doctor == null ? null : DoctorDisplayName(admission.Doctor),
                "IP admission " + admission.AdmissionNumber, null, admission.Id, charge.Category, charge.Description, request.Quantity - charge.Quantity);
        else if (request.Quantity < charge.Quantity)
            await CancelDiagnosticOrdersAsync(admission, charge, charge.Quantity - request.Quantity);
        admission.History = HistoryLine(admission.History, $"Quantity of '{charge.Description}' changed {charge.Quantity} → {request.Quantity}");
        charge.Quantity = request.Quantity;
        charge.IsAuto = false;
        charge.TotalPrice = charge.UnitPrice * charge.Quantity;
        await ApplyMemberDiscountAsync(admission);
        RecalculateTotals(admission);
        await _context.SaveChangesAsync();
        return await WithOrdersAsync(MapToDto(admission, null, null, null, null, _currentUserService));
    }

    public async Task<AdmissionDto> RemoveCharge(Guid id, Guid chargeId)
    {
        var admission = await LoadOpenAsync(id);
        var charge = admission.Charges.FirstOrDefault(c => c.Id == chargeId)
            ?? throw AppException.Http(404, new { message = "Charge not found." });
        if (charge.IsAuto)
            throw AppException.Http(400, new { message = "Room charges follow the beds the patient used. Transfer the patient to another bed to change them." });
        await CancelDiagnosticOrdersAsync(admission, charge, charge.Quantity);
        admission.History = HistoryLine(admission.History, $"Charge removed: {charge.Description} ({charge.TotalPrice:0.00})");
        admission.Charges.Remove(charge);
        _context.AdmissionCharges.Remove(charge);
        await ApplyMemberDiscountAsync(admission);
        RecalculateTotals(admission);
        await _context.SaveChangesAsync();
        return await WithOrdersAsync(MapToDto(admission, null, null, null, null, _currentUserService));
    }

    private async Task<Admission> LoadOpenAsync(Guid id)
    {
        await _doctors.EnsureAdmissionAsync(id);
        var admission = await _context.Admissions
            .Include(a => a.Charges).Include(a => a.Payments).Include(a => a.Patient)
            .Include(a => a.Doctor).ThenInclude(d => d.Employee).Include(a => a.Room).Include(a => a.Bed).ThenInclude(b => b.Ward)
            .FirstOrDefaultAsync(a => a.Id == id)
            ?? throw AppException.Http(404, new { message = "Admission not found." });
        if (admission.Status != "Admitted")
            throw AppException.Http(400, new { message = "The bill of a discharged patient cannot be changed." });
        return admission;
    }

    public static readonly string[] PaymentModes = { "Cash", "UPI", "Card", "Bank Transfer" };

    private static string NormalizeMode(string? mode)
    {
        var m = string.IsNullOrWhiteSpace(mode) ? string.Empty : mode.Trim();
        return PaymentModes.FirstOrDefault(x => x.Equals(m, StringComparison.OrdinalIgnoreCase)) ?? m;
    }

    private static void ValidatePayment(string mode, string? reference)
    {
        if (!PaymentModes.Contains(mode))
            throw AppException.Http(400, new { message = "Payment mode must be Cash, UPI, Card or Bank Transfer." });
        if (mode != "Cash" && string.IsNullOrWhiteSpace(reference))
            throw AppException.Http(400, new { message = "Enter the transaction reference for non-cash payments." });
    }

    private static AdmissionBedStay NewStay(Admission a, Bed bed, Room? room, decimal rate, DateTime from) => new()
    {
        Id = Guid.NewGuid(), HospitalId = a.HospitalId, AdmissionId = a.Id, BedId = bed.Id, RoomId = room?.Id, BedNumber = bed.BedNumber, WardName = bed.Ward?.Name,
        RoomLabel = room != null ? $"Room {room.RoomNumber} ({room.PricingTier} {(room.IsAc ? "AC" : "Non-AC")})" : null, DailyRate = rate, FromUtc = from,
    };

    private void EnsureStay(Admission a)
    {
        if (a.BedStays.Count > 0) return;
        var stay = NewStay(a, a.Bed, a.Room, a.DailyRoomRate, a.AdmissionDate);
        stay.ToUtc = a.DischargeDate;
        a.BedStays.Add(stay);
        _context.AdmissionBedStays.Add(stay);
    }

    private static string StayDescription(Room? room, Bed? bed, int day) => room != null
        ? $"Room {room.RoomNumber} ({room.PricingTier} {(room.IsAc ? "AC" : "Non-AC")}) - Day {day}"
        : $"Bed {bed?.BedNumber}{(bed?.Ward != null ? " · " + bed.Ward.Name : "")} - Day {day}";

    private static string HistoryLine(string? existing, string entry)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm} · {entry}";
        return string.IsNullOrWhiteSpace(existing) ? line : existing + "\n" + line;
    }

    private static string DoctorDisplayName(Doctor? doctor)
    {
        if (doctor?.Employee == null) return "Doctor";
        var name = $"{doctor.Employee.FirstName} {doctor.Employee.LastName}".Trim();
        return name.StartsWith("Dr", StringComparison.OrdinalIgnoreCase) ? name : "Dr. " + name;
    }

    private async Task ApplyMemberDiscountAsync(Admission a)
    {
        if (a.Status != "Admitted") return;
        var member = await MemberDiscounts.CalculateAsync(_context, a.HospitalId, a.PatientId, DateOnly.FromDateTime(DateTime.Now),
            a.Charges.Select(c => ("IP billing", c.TotalPrice)));
        a.DiscountAmount = Math.Min(member.Amount, a.Charges.Sum(c => c.TotalPrice));
    }

    private static void RecalculateTotals(Admission a)
    {
        a.RoomChargesTotal = a.Charges.Where(c => c.Category == "Room").Sum(c => c.TotalPrice);
        a.DoctorChargesTotal = a.Charges.Where(c => c.Category == "DoctorVisit").Sum(c => c.TotalPrice);
        a.OtChargesTotal = a.Charges.Where(c => c.Category == "OT").Sum(c => c.TotalPrice);
        a.IcuChargesTotal = a.Charges.Where(c => c.Category == "ICU").Sum(c => c.TotalPrice);
        a.OtherChargesTotal = a.Charges.Where(c => !new[] { "Room", "DoctorVisit", "OT", "ICU" }.Contains(c.Category)).Sum(c => c.TotalPrice);

        a.GrossTotal = a.Charges.Sum(c => c.TotalPrice);
        a.NetTotal = Math.Max(0, a.GrossTotal - a.DiscountAmount);
        a.AdvancePaid = a.Payments.Sum(p => p.Amount);
        a.BalanceDue = a.NetTotal - a.AdvancePaid;
    }

    private async Task CancelDiagnosticOrdersAsync(Admission admission, AdmissionCharge charge, int count)
    {
        if (!DiagnosticOrdering.IsDiagnostic(charge.Category) || count < 1) return;
        var key = charge.Description.Trim();
        var open = await _context.DiagnosticOrders.Where(o => o.AdmissionId == admission.Id && o.TestName == key && o.Status == "Ordered").OrderByDescending(o => o.CreatedAtUtc).ToListAsync();
        if (open.Count < count)
            throw AppException.Http(400, new { message = $"'{charge.Description}' is already being processed by the {charge.Category.ToLowerInvariant()} department. Ask them to cancel the order first." });
        foreach (var o in open.Take(count))
        {
            o.Status = "Cancelled";
            o.History = (string.IsNullOrEmpty(o.History) ? "" : o.History + "\n") + $"{DateTime.Now:dd MMM yyyy HH:mm} · Cancelled: IP bill changed";
        }
    }

    private async Task<AdmissionDto> WithOrdersAsync(AdmissionDto dto)
    {
        dto.DiagnosticOrders = await _context.DiagnosticOrders.AsNoTracking().Where(o => o.AdmissionId == dto.Id && o.Status != "Cancelled").OrderBy(o => o.CreatedAtUtc)
            .Select(o => new AdmissionDiagnosticOrderDto { OrderNumber = o.OrderNumber, Department = o.Department, TestName = o.TestName, Status = o.Status }).ToListAsync();
        return dto;
    }

    internal static AdmissionDto MapToDto(Admission a, Patient? p = null, Doctor? d = null, Room? r = null, Bed? b = null, ICurrentUserService? user = null)
    {
        var patient = p ?? a.Patient;
        var doctor = d ?? a.Doctor;
        var room = r ?? a.Room;
        var bed = b ?? a.Bed;

        var doctorName = DoctorDisplayName(doctor);

        return new AdmissionDto
        {
            AllowedActions = user == null ? new() : RowActions.Admission(a.Status, a.BalanceDue, user),
            Id = a.Id,
            HospitalId = a.HospitalId,
            AdmissionNumber = a.AdmissionNumber,
            PatientId = a.PatientId,
            PatientName = patient?.FullName ?? string.Empty,
            PatientUhid = patient?.Uhid ?? string.Empty,
            DoctorId = a.DoctorId,
            DoctorName = doctorName,
            DoctorSpecialization = doctor?.Specialization ?? string.Empty,
            RoomId = a.RoomId,
            RoomNumber = room?.RoomNumber ?? string.Empty,
            FloorNumber = room?.FloorNumber ?? string.Empty,
            RoomTier = a.RoomTier,
            IsAc = a.IsAc,
            DailyRoomRate = a.DailyRoomRate,
            DoctorIpVisitFee = a.DoctorIpVisitFee,
            BedId = a.BedId,
            BedNumber = bed?.BedNumber ?? string.Empty,
            AdmissionDate = a.AdmissionDate,
            DischargeDate = a.DischargeDate,
            AdmissionReason = a.AdmissionReason,
            Status = a.Status,
            ReportIssued = a.ReportIssuedAtUtc != null, ReportIssuedAtUtc = a.ReportIssuedAtUtc,
            CalculatedDays = a.CalculatedDays,
            StayDays = a.CalculatedDays,
            BedStays = a.BedStays.OrderBy(x => x.FromUtc).Select(x => new AdmissionBedStayDto
            {
                BedNumber = x.BedNumber, WardName = x.WardName, RoomLabel = x.RoomLabel, DailyRate = x.DailyRate, FromUtc = x.FromUtc, ToUtc = x.ToUtc,
                Days = BedStayBilling.Days(a, a.BedStays.ToList(), DateTime.UtcNow, a.DischargeDate).Count(d => d.Stay == x),
            }).ToList(),
            RoomChargesTotal = a.RoomChargesTotal,
            DoctorChargesTotal = a.DoctorChargesTotal,
            OtChargesTotal = a.OtChargesTotal,
            IcuChargesTotal = a.IcuChargesTotal,
            OtherChargesTotal = a.OtherChargesTotal,
            GrossTotal = a.GrossTotal,
            DiscountAmount = a.DiscountAmount,
            NetTotal = a.NetTotal,
            AdvancePaid = a.AdvancePaid,
            BalanceDue = a.BalanceDue,
            History = (a.History ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries).ToList(),
            Charges = a.Charges.OrderBy(c => c.ChargeDate).Select(c => new AdmissionChargeDto
            {
                Id = c.Id,
                Category = c.Category,
                Description = c.Description,
                UnitPrice = c.UnitPrice,
                Quantity = c.Quantity,
                TotalPrice = c.TotalPrice,
                ChargeDate = c.ChargeDate,
                DoctorId = c.DoctorId,
                DoctorName = c.DoctorName,
                IsAuto = c.IsAuto
            }).ToList(),
            Payments = a.Payments.OrderBy(p => p.PaymentDate).Select(p => new AdmissionPaymentDto
            {
                Id = p.Id,
                Amount = p.Amount,
                PaymentMode = p.PaymentMode,
                TransactionReference = p.TransactionReference,
                PaymentDate = p.PaymentDate,
                ReceiptNumber = p.ReceiptNumber
            }).ToList()
        };
    }
}
