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

public class OpBillingService
{
    private readonly IAppDbContext _context;
    private readonly ICurrentUserService _currentUserService;
    private readonly INumberSequence _numbers;
    private readonly IAuditLog _audit;
    private readonly IEmailService _email;
    private readonly Microsoft.Extensions.Logging.ILogger<OpBillingService> _log;
    private readonly IDoctorAccess _doctors;

    public OpBillingService(IAppDbContext context, ICurrentUserService currentUserService, INumberSequence numbers, IAuditLog audit,
        IEmailService email, Microsoft.Extensions.Logging.ILogger<OpBillingService> log, IDoctorAccess? doctors = null)
    {
        _doctors = doctors ?? NoDoctorAccess.Instance;
        _audit = audit;
        _email = email;
        _log = log;
        _context = context;
        _currentUserService = currentUserService;
        _numbers = numbers;
    }

    public async Task<List<OpInvoiceDto>> GetInvoices(Guid? patientId = null)
    {
        var targetHospitalId = _currentUserService.HospitalId;
        var query = _context.OpInvoices
            .Include(i => i.Lines).Include(i => i.Payments)
            .AsQueryable();

        if (targetHospitalId.HasValue && targetHospitalId != Guid.Empty)
        {
            query = query.Where(i => i.HospitalId == targetHospitalId.Value);
        }
        var mine = await _doctors.AssignedPatientIdsAsync();
        if (mine != null) query = query.Where(i => mine.Contains(i.PatientId));

        if (patientId.HasValue && patientId.Value != Guid.Empty)
            query = query.Where(i => i.PatientId == patientId.Value);

        var list = await query.OrderByDescending(i => i.InvoiceDate).ToListAsync();

        var result = list.Select(i => MapToDto(i, _currentUserService)).ToList();

        return result;
    }

    public async Task<OpInvoicePageDto> GetInvoicePage(OpInvoiceListQuery q)
    {
        var hospitalId = _currentUserService.HospitalId;
        var page = Math.Max(q.Page, 1);
        var pageSize = Math.Clamp(q.PageSize, 1, 100);

        var all = _context.OpInvoices.AsNoTracking().AsQueryable();
        if (hospitalId.HasValue && hospitalId != Guid.Empty) all = all.Where(i => i.HospitalId == hospitalId.Value);

        var mine = await _doctors.AssignedPatientIdsAsync();
        if (mine != null) all = all.Where(i => mine.Contains(i.PatientId));
        var scoped = all;
        var term = q.Search?.Trim().ToLower();
        if (!string.IsNullOrEmpty(term))
            scoped = scoped.Where(i => i.InvoiceNumber.ToLower().Contains(term) || i.PatientName.ToLower().Contains(term) || i.DoctorName.ToLower().Contains(term));
        if (q.From.HasValue) { var from = DateTime.SpecifyKind(q.From.Value.ToDateTime(TimeOnly.MinValue), DateTimeKind.Local).ToUniversalTime(); scoped = scoped.Where(i => i.InvoiceDate >= from); }
        if (q.To.HasValue) { var to = DateTime.SpecifyKind(q.To.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Local).ToUniversalTime(); scoped = scoped.Where(i => i.InvoiceDate < to); }

        var totals = await scoped.GroupBy(_ => 1).Select(g => new
        {
            Count = g.Count(), Billed = g.Sum(i => i.NetTotal), Collected = g.Sum(i => i.TotalPaid), Due = g.Sum(i => i.BalanceDue),
            Paid = g.Count(i => i.PaymentStatus == "Paid"), Unpaid = g.Count(i => i.PaymentStatus == "Unpaid"),
        }).FirstOrDefaultAsync();
        var periodCount = totals?.Count ?? 0;
        var statusCounts = new Dictionary<string, int>
        {
            ["Paid"] = totals?.Paid ?? 0, ["Unpaid"] = totals?.Unpaid ?? 0, ["Part paid"] = periodCount - (totals?.Paid ?? 0) - (totals?.Unpaid ?? 0),
        };

        var filtered = scoped;
        var status = q.Status?.Trim();
        if (string.Equals(status, "Paid", StringComparison.OrdinalIgnoreCase)) filtered = filtered.Where(i => i.PaymentStatus == "Paid");
        else if (string.Equals(status, "Unpaid", StringComparison.OrdinalIgnoreCase)) filtered = filtered.Where(i => i.PaymentStatus == "Unpaid");
        else if (string.Equals(status, "Part paid", StringComparison.OrdinalIgnoreCase)) filtered = filtered.Where(i => i.PaymentStatus != "Paid" && i.PaymentStatus != "Unpaid");
        var totalCount = string.IsNullOrWhiteSpace(status) ? periodCount : await filtered.CountAsync();
        var totalAll = await all.CountAsync();

        var desc = !string.Equals(q.SortOrder, "asc", StringComparison.OrdinalIgnoreCase);
        IOrderedQueryable<OpInvoice> ordered = (q.SortBy?.ToLowerInvariant()) switch
        {
            "number" => desc ? filtered.OrderByDescending(i => i.InvoiceNumber) : filtered.OrderBy(i => i.InvoiceNumber),
            "patient" => desc ? filtered.OrderByDescending(i => i.PatientName) : filtered.OrderBy(i => i.PatientName),
            "total" => desc ? filtered.OrderByDescending(i => i.NetTotal) : filtered.OrderBy(i => i.NetTotal),
            "paid" => desc ? filtered.OrderByDescending(i => i.TotalPaid) : filtered.OrderBy(i => i.TotalPaid),
            "due" => desc ? filtered.OrderByDescending(i => i.BalanceDue) : filtered.OrderBy(i => i.BalanceDue),
            "status" => desc ? filtered.OrderByDescending(i => i.PaymentStatus) : filtered.OrderBy(i => i.PaymentStatus),
            _ => desc ? filtered.OrderByDescending(i => i.InvoiceDate) : filtered.OrderBy(i => i.InvoiceDate),
        };
        var rows = await ordered.ThenBy(i => i.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        return new OpInvoicePageDto
        {
            Items = rows.Select(r => MapToDto(r, _currentUserService)).ToList(), TotalCount = totalCount, TotalAll = totalAll, PeriodCount = periodCount,
            PeriodBilled = Math.Round(totals?.Billed ?? 0, 2), PeriodCollected = Math.Round(totals?.Collected ?? 0, 2), PeriodDue = Math.Round(totals?.Due ?? 0, 2),
            StatusCounts = statusCounts, Page = page, PageSize = pageSize,
        };
    }

    public async Task<OpInvoiceDto> GetInvoiceById(Guid id)
    {
        var targetHospitalId = _currentUserService.HospitalId;
        var query = _context.OpInvoices.Include(i => i.Lines).Include(i => i.Payments).AsQueryable();

        if (targetHospitalId.HasValue && targetHospitalId != Guid.Empty)
            query = query.Where(i => i.HospitalId == targetHospitalId.Value);

        var invoice = await query.FirstOrDefaultAsync(i => i.Id == id);
        if (invoice == null)
            throw AppException.Http(404, new { message = "Invoice not found." });
        await _doctors.EnsurePatientAsync(invoice.PatientId);

        return MapToDto(invoice, _currentUserService);
    }

    public async Task<OpInvoiceDto> CreateInvoice(CreateOpInvoiceRequest request)
    {
        var targetHospitalId = _currentUserService.HospitalId;
        if (!targetHospitalId.HasValue || targetHospitalId == Guid.Empty)
        {
            throw AppException.Http(400, new { message = "Active hospital context is required." });
        }

        if (request.Lines == null || request.Lines.Count == 0)
        {
            throw AppException.Http(400, new { message = "At least one billing line item is required." });
        }

        var patient = await _context.Patients.FirstOrDefaultAsync(p => p.Id == request.PatientId && p.HospitalId == targetHospitalId.Value)
            ?? throw AppException.Http(400, new { message = "Patient does not belong to the active hospital." });
        await _doctors.EnsurePatientAsync(patient.Id);
        if (string.IsNullOrWhiteSpace(request.DoctorName))
            throw AppException.Http(400, new { message = "Select the consulting doctor." });

        var invoiceDate = request.InvoiceDate?.ToUniversalTime() ?? DateTime.UtcNow;
        var invoiceYear = DateTime.UtcNow.Year;
        var invoiceNum = $"OP-{invoiceYear}-{await _numbers.NextAsync(targetHospitalId.Value, $"op-invoice:{invoiceYear}"):D5}";

        var (feeService, feeDue) = await RegistrationFee.GetAsync(_context, targetHospitalId.Value, patient.Phone);
        var requested = request.Lines.Where(l => feeService == null || l.ServiceId != feeService.Id).ToList();
        if (feeDue) requested.Insert(0, new OpInvoiceLineDto { ServiceId = feeService!.Id, Quantity = 1 });
        if (requested.Count == 0)
            throw AppException.Http(400, new { message = "At least one billing line item is required." });

        var (lines, subtotal) = await PriceLinesAsync(targetHospitalId.Value, requested);

        DiscountAuthority? authority = null;
        var discountAmount = request.DiscountAmount;
        decimal? discountPercent = null;
        if (request.DiscountAuthorityId.HasValue)
        {
            authority = await _context.DiscountAuthorities.FirstOrDefaultAsync(a => a.Id == request.DiscountAuthorityId.Value && a.HospitalId == targetHospitalId.Value && a.IsActive)
                ?? throw AppException.Http(400, new { message = "Select an active discount authority." });
        }
        if (request.DiscountPercent.HasValue || authority != null)
        {
            discountPercent = request.DiscountPercent ?? authority!.Percentage;
            if (discountPercent < 0 || discountPercent > 100 || discountPercent != Math.Round(discountPercent.Value, 2))
                throw AppException.Http(400, new { message = "Discount percentage must be between 0 and 100." });
            discountAmount = Math.Round(subtotal * discountPercent.Value / 100m, 2);
        }

        if (discountAmount < 0 || discountAmount > subtotal)
        {
            throw AppException.Http(400, new { message = "Discount cannot be negative or exceed gross subtotal." });
        }

        var member = await MemberDiscounts.CalculateAsync(_context, targetHospitalId.Value, request.PatientId, DateOnly.FromDateTime(DateTime.Now),
            lines.Select(x => (x.Category, x.LineTotal)));
        var discountReason = authority != null
            ? (string.IsNullOrWhiteSpace(request.DiscountReason) ? $"Authorised by {authority.Name} ({discountPercent:0.##}%)" : request.DiscountReason.Trim())
            : MemberDiscounts.Check(discountAmount, request.DiscountReason, member, _currentUserService.Has(Permissions.BillingDiscountOverride));

        var netTotal = subtotal - discountAmount;

        // Billing a booked appointment: the consultation fee already taken at booking is applied here, never collected again.
        Appointment? appointment = null;
        decimal bookingCredit = 0;
        if (request.AppointmentId.HasValue)
        {
            appointment = await _context.Appointments.FirstOrDefaultAsync(a => a.Id == request.AppointmentId.Value && a.HospitalId == targetHospitalId.Value)
                ?? throw AppException.Http(400, new { message = "The appointment was not found." });
            if (appointment.PatientId != request.PatientId)
                throw AppException.Http(400, new { message = "This appointment belongs to a different patient." });
            if (appointment.Status is "Cancelled" or "No Show")
                throw AppException.Http(400, new { message = $"This appointment is {appointment.Status.ToLowerInvariant()} and cannot be billed." });
            if (appointment.InvoiceId.HasValue)
                throw AppException.Http(409, new { message = "This appointment has already been billed." });
            if (appointment.PaymentReceived && appointment.ConsultationFee > 0) bookingCredit = Math.Min(appointment.ConsultationFee, netTotal);
        }

        // Advance held on the patient's earlier OP invoices (oldest first), applied before any cash is taken.
        var advanceSources = new List<(OpInvoice Source, decimal Amount)>();
        decimal advanceUsed = 0;
        if (request.ApplyAdvance)
        {
            var open = await _context.OpInvoices.Where(i => i.PatientId == request.PatientId && i.HospitalId == targetHospitalId.Value && i.AdvanceHeld > 0)
                .OrderBy(i => i.InvoiceDate).ToListAsync();
            foreach (var src in open)
            {
                var take = Math.Min(src.AdvanceHeld, netTotal - bookingCredit - advanceUsed);
                if (take <= 0) break;
                advanceSources.Add((src, take)); advanceUsed += take;
            }
        }
        bookingCredit += advanceUsed;

        var paid = request.TotalPaid;
        if (paid < 0 || paid > netTotal - bookingCredit)
            throw AppException.Http(400, new { message = "Payment must be between zero and the amount still to pay on the invoice." });
        var balance = netTotal - bookingCredit - paid;
        var status = balance <= 0 ? "Paid" : (paid + bookingCredit == 0 ? "Unpaid" : "PartiallyPaid");
        var mode = request.PaymentMode?.Trim() ?? string.Empty;
        if (paid > 0) ValidatePayment(mode, request.PaymentReference);

        var consultingDoctorId = await DoctorIdFromLinesAsync(targetHospitalId.Value, request.Lines)
            ?? await DoctorIdByNameAsync(targetHospitalId.Value, request.DoctorName);
        var invoice = new OpInvoice
        {
            Id = Guid.NewGuid(),
            HospitalId = targetHospitalId.Value,
            InvoiceNumber = invoiceNum,
            PatientId = request.PatientId,
            PatientName = patient.FullName,
            DoctorName = request.DoctorName.Split('·')[0].Trim(),
            DoctorId = consultingDoctorId,
            DiscountReason = discountReason,
            InvoiceDate = invoiceDate,
            GrossSubtotal = subtotal,
            DiscountAmount = discountAmount,
            DiscountAuthorityId = authority?.Id,
            DiscountAuthorityName = authority?.Name,
            DiscountPercent = discountPercent,
            AdvanceHeld = appointment is { PaymentReceived: true } ? Math.Max(0, appointment.ConsultationFee - (bookingCredit - advanceUsed)) : 0,
            NetTotal = netTotal,
            TotalPaid = paid + bookingCredit,
            BalanceDue = balance,
            PaymentStatus = status,
            PaymentMode = paid > 0 ? mode : (bookingCredit > 0 && appointment != null ? (string.IsNullOrWhiteSpace(appointment!.PaymentMode) ? "Cash" : appointment.PaymentMode) : "No payment"),
            PaymentReference = request.PaymentReference?.Trim(),
            Lines = lines
        };
        foreach (var (src, amt) in advanceSources)
        {
            src.AdvanceHeld -= amt;
            invoice.Payments.Add(await NewReceiptAsync(invoice, amt, DateOnly.FromDateTime(invoiceDate.ToLocalTime()), "Advance adjustment", "Advance from " + src.InvoiceNumber));
            _audit.Record("opinvoice.advance_applied", nameof(OpInvoice), src.Id.ToString(), new { From = src.InvoiceNumber, To = invoice.InvoiceNumber, Amount = amt });
        }
        if (bookingCredit - advanceUsed > 0)
            invoice.Payments.Add(await NewReceiptAsync(invoice, bookingCredit - advanceUsed, appointment!.AppointmentDate, string.IsNullOrWhiteSpace(appointment.PaymentMode) ? "Cash" : appointment.PaymentMode.Trim(),
                appointment.PaymentReference ?? $"Collected at booking {appointment.TokenNumber}"));
        if (paid > 0)
            invoice.Payments.Add(await NewReceiptAsync(invoice, paid, DateOnly.FromDateTime(invoiceDate.ToLocalTime()), mode, request.PaymentReference));

        _context.OpInvoices.Add(invoice);
        if (appointment != null)
        {
            appointment.InvoiceId = invoice.Id;
            appointment.Notes = (string.IsNullOrEmpty(appointment.Notes) ? "" : appointment.Notes + "\n") + $"{DateTime.Now:yyyy-MM-dd HH:mm} · Billed on {invoice.InvoiceNumber}" + (bookingCredit - advanceUsed > 0 ? $" · {bookingCredit - advanceUsed:0.00} collected at booking applied" + (invoice.AdvanceHeld > 0 ? $" · {invoice.AdvanceHeld:0.00} held as advance" : "") : "");
        }
        foreach (var l in lines) await DiagnosticOrdering.AddAsync(_context, _numbers, invoice.HospitalId, patient.Id, patient.FullName, invoice.DoctorName, "OP bill " + invoice.InvoiceNumber, invoice.Id, null, l.Category, l.ItemName, l.Quantity, DiagnosticOrdering.InitialStatus(invoice.PaymentStatus));
        _audit.Record("opinvoice.created", nameof(OpInvoice), invoice.Id.ToString(),
            new { invoice.InvoiceNumber, invoice.DoctorName, Items = lines.Count, Gross = subtotal, Discount = discountAmount, Percent = discountPercent, Authority = authority?.Name, Total = netTotal, Paid = paid, Mode = invoice.PaymentMode, invoice.DiscountReason });
        await _context.SaveChangesAsync();

        if (authority != null) await NotifyAuthorityAsync(authority, invoice, patient);
        return MapToDto(invoice, _currentUserService);
    }

    public async Task<decimal> GetAdvance(Guid patientId)
    {
        var hospitalId = _currentUserService.HospitalId ?? Guid.Empty;
        await _doctors.EnsurePatientAsync(patientId);
        return await _context.OpInvoices.Where(i => i.PatientId == patientId && i.HospitalId == hospitalId && i.AdvanceHeld > 0).SumAsync(i => (decimal?)i.AdvanceHeld) ?? 0;
    }

    public async Task<OpInvoiceDto> RefundAdvance(Guid id, RefundOpAdvanceRequest request)
    {
        var hospitalId = _currentUserService.HospitalId;
        if (!hospitalId.HasValue || hospitalId == Guid.Empty)
            throw AppException.Http(400, new { message = "Active hospital context is required." });
        var invoice = await _context.OpInvoices.Include(i => i.Lines).Include(i => i.Payments)
            .FirstOrDefaultAsync(i => i.Id == id && i.HospitalId == hospitalId.Value)
            ?? throw AppException.Http(404, new { message = "Invoice not found." });
        await _doctors.EnsurePatientAsync(invoice.PatientId);
        if (invoice.AdvanceHeld <= 0)
            throw AppException.Http(409, new { message = "There is no advance held on this invoice." });
        if (string.IsNullOrWhiteSpace(request.Reason))
            throw AppException.Http(400, new { message = "Enter a reason for the refund." });
        var amount = invoice.AdvanceHeld;
        invoice.AdvanceHeld = 0;
        _audit.Record("opinvoice.advance_refunded", nameof(OpInvoice), invoice.Id.ToString(), new { invoice.InvoiceNumber, Amount = amount, Reason = request.Reason.Trim() });
        await _context.SaveChangesAsync();
        return MapToDto(invoice, _currentUserService);
    }

    public async Task<OpInvoiceDto> AddLines(Guid id, AddOpInvoiceLinesRequest request)
    {
        var hospitalId = _currentUserService.HospitalId;
        if (!hospitalId.HasValue || hospitalId == Guid.Empty)
            throw AppException.Http(400, new { message = "Active hospital context is required." });
        if (request.Lines == null || request.Lines.Count == 0)
            throw AppException.Http(400, new { message = "Choose at least one service to add." });
        var invoice = await _context.OpInvoices.Include(i => i.Lines).Include(i => i.Payments)
            .FirstOrDefaultAsync(i => i.Id == id && i.HospitalId == hospitalId.Value)
            ?? throw AppException.Http(404, new { message = "Invoice not found." });
        await _doctors.EnsurePatientAsync(invoice.PatientId);

        var fee = await _context.BillableServices.FirstOrDefaultAsync(s => s.HospitalId == hospitalId.Value && s.IsRegistrationFee);
        if (fee != null && request.Lines.Any(l => l.ServiceId == fee.Id))
            throw AppException.Http(400, new { message = "The registration fee is added automatically to a patient's first bill; it cannot be added again." });
        var (added, addedTotal) = await PriceLinesAsync(hospitalId.Value, request.Lines);
        foreach (var l in added)
        {
            var same = l.ServiceId.HasValue ? invoice.Lines.FirstOrDefault(x => x.ServiceId == l.ServiceId && x.Price == l.Price) : null;
            if (same != null)
            {
                if (same.Quantity + l.Quantity > 99) throw AppException.Http(400, new { message = $"{same.ItemName} would exceed 99 units on this bill." });
                same.Quantity += l.Quantity; same.LineTotal = same.Price * same.Quantity;
            }
            else invoice.Lines.Add(l);
        }
        var before = invoice.NetTotal;
        invoice.GrossSubtotal += addedTotal;
        if (invoice.DiscountPercent.HasValue)
            invoice.DiscountAmount = Math.Round(invoice.GrossSubtotal * invoice.DiscountPercent.Value / 100m, 2);
        invoice.NetTotal = invoice.GrossSubtotal - invoice.DiscountAmount;
        invoice.BalanceDue = invoice.NetTotal - invoice.TotalPaid;
        invoice.PaymentStatus = invoice.BalanceDue <= 0 ? "Paid" : (invoice.TotalPaid == 0 ? "Unpaid" : "PartiallyPaid");
        var addedPatient = await _context.Patients.FirstOrDefaultAsync(p => p.Id == invoice.PatientId && p.HospitalId == hospitalId.Value);
        if (addedPatient != null)
            foreach (var l in added) await DiagnosticOrdering.AddAsync(_context, _numbers, invoice.HospitalId, addedPatient.Id, addedPatient.FullName, invoice.DoctorName, "OP bill " + invoice.InvoiceNumber, invoice.Id, null, l.Category, l.ItemName, l.Quantity, DiagnosticOrdering.InitialStatus(invoice.PaymentStatus));
        _audit.Record("opinvoice.services_added", nameof(OpInvoice), invoice.Id.ToString(),
            new { invoice.InvoiceNumber, Services = added.Select(x => $"{x.ItemName} × {x.Quantity}").ToList(), Added = addedTotal, TotalBefore = before, TotalAfter = invoice.NetTotal, invoice.DiscountPercent, Balance = invoice.BalanceDue });
        await _context.SaveChangesAsync();
        return MapToDto(invoice, _currentUserService);
    }

    /// <summary>The doctor a typed name refers to, or null when it matches none or more than one (payments then leave the bill unassigned).</summary>
    /// <summary>The doctor named on the consultation line, when that line carries an id of an active doctor of this hospital.</summary>
    private async Task<Guid?> DoctorIdFromLinesAsync(Guid hospitalId, List<OpInvoiceLineDto> lines)
    {
        var ids = lines.Where(l => l.ConsultationDoctorId.HasValue).Select(l => l.ConsultationDoctorId!.Value).Distinct().ToList();
        if (ids.Count != 1) return null;
        return await _context.Doctors.AsNoTracking().Where(d => d.Id == ids[0] && d.HospitalId == hospitalId).Select(d => (Guid?)d.Id).FirstOrDefaultAsync();
    }

    private async Task<Guid?> DoctorIdByNameAsync(Guid hospitalId, string typed)
    {
        static string Key(string? n) { var t = (n ?? "").Trim(); if (t.StartsWith("Dr.", StringComparison.OrdinalIgnoreCase)) t = t[3..]; else if (t.StartsWith("Dr ", StringComparison.OrdinalIgnoreCase)) t = t[3..]; return string.Join(' ', t.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant(); }
        // The bill form sends "Dr Name · Speciality"; only the name part identifies the doctor.
        var key = Key((typed ?? "").Split('·')[0]);
        var doctors = await _context.Doctors.AsNoTracking().Include(d => d.Employee).Where(d => d.HospitalId == hospitalId).ToListAsync();
        var matches = doctors.Where(d => d.Employee != null && Key($"{d.Employee.FirstName} {d.Employee.LastName}") == key).Select(d => d.Id).ToList();
        return matches.Count == 1 ? matches[0] : null;
    }

    private async Task<(List<OpInvoiceLine> Lines, decimal Subtotal)> PriceLinesAsync(Guid hospitalId, List<OpInvoiceLineDto> requested)
    {
        decimal subtotal = 0;
        var lines = new List<OpInvoiceLine>();
        var serviceIds = requested.Where(l => l.ServiceId.HasValue).Select(l => l.ServiceId!.Value).Distinct().ToList();
        var services = await _context.BillableServices.Where(x => x.HospitalId == hospitalId && serviceIds.Contains(x.Id) && x.IsActive).ToListAsync();
        foreach (var l in requested)
        {
            if (l.Quantity < 1 || l.Quantity > 99)
                throw AppException.Http(400, new { message = "Quantity must be 1 to 99." });
            string category, name;
            decimal price;
            Guid? serviceId = null;
            if (l.ServiceId.HasValue)
            {
                var service = services.FirstOrDefault(x => x.Id == l.ServiceId.Value)
                    ?? throw AppException.Http(400, new { message = "A service on this bill is not in the hospital's active service list." });
                (category, name, price, serviceId) = (service.Category, service.Name, service.Price, service.Id);
            }
            else if (l.ConsultationDoctorId.HasValue)
            {
                var doctor = await _context.Doctors.Include(d => d.Employee)
                    .FirstOrDefaultAsync(d => d.Id == l.ConsultationDoctorId.Value && d.HospitalId == hospitalId && d.IsActive)
                    ?? throw AppException.Http(400, new { message = "Select an active doctor for the consultation." });
                var fee = await _context.DoctorTariffSchedules.Where(t => t.DoctorId == doctor.Id && t.HospitalId == hospitalId && t.IsCurrent)
                    .OrderByDescending(t => t.EffectiveFromDate).Select(t => (decimal?)t.OpConsultationFee).FirstOrDefaultAsync() ?? 0;
                var doctorName = $"{doctor.Employee?.FirstName} {doctor.Employee?.LastName}".Trim();
                if (!doctorName.StartsWith("Dr", StringComparison.OrdinalIgnoreCase)) doctorName = "Dr. " + doctorName;
                (category, name, price) = ("Consultation", "Consultation fee — " + doctorName, fee);
            }
            else
            {
                throw AppException.Http(400, new { message = "Choose each item from the hospital's service list." });
            }
            var lineTotal = price * l.Quantity;
            subtotal += lineTotal;
            lines.Add(new OpInvoiceLine
            {
                Id = Guid.NewGuid(),
                ServiceId = serviceId,
                Category = category,
                ItemName = name,
                Price = price,
                Quantity = l.Quantity,
                LineTotal = lineTotal,
                IsPaid = l.IsPaid
            });
        }

        return (lines, subtotal);
    }

    private async Task NotifyAuthorityAsync(DiscountAuthority authority, OpInvoice invoice, Patient patient)
    {
        if (string.IsNullOrWhiteSpace(authority.Email)) return;
        try
        {
            var hospital = await _context.Hospitals.AsNoTracking().FirstOrDefaultAsync(h => h.Id == invoice.HospitalId);
            string E(string? v) => System.Net.WebUtility.HtmlEncode(v ?? "");
            var address = string.Join(", ", new[] { patient.AddressLine1, patient.City, patient.PostalCode }.Where(x => !string.IsNullOrWhiteSpace(x)));
            var rows = string.Concat(invoice.Lines.Select(l => $"<tr><td style='padding:4px 8px;border:1px solid #ddd'>{E(l.ItemName)}</td><td style='padding:4px 8px;border:1px solid #ddd;text-align:center'>{l.Quantity}</td><td style='padding:4px 8px;border:1px solid #ddd;text-align:right'>₹{l.LineTotal:N2}</td></tr>"));
            var html = $@"<div style='font-family:Arial,sans-serif;font-size:14px;color:#222'>
<p>Dear {E(authority.Name)},</p>
<p>A discount of <b>{invoice.DiscountPercent:0.##}%</b> (₹{invoice.DiscountAmount:N2}) was given at <b>{E(hospital?.Name)}</b> on your authority.</p>
<p><b>Patient:</b> {E(invoice.PatientName)} ({E(patient.Uhid)})<br/><b>Mobile:</b> {E(patient.Phone)}<br/><b>Address:</b> {E(address)}<br/><b>Doctor:</b> {E(invoice.DoctorName)}<br/><b>Invoice:</b> {E(invoice.InvoiceNumber)}</p>
<table style='border-collapse:collapse'><tr><th style='padding:4px 8px;border:1px solid #ddd'>Service</th><th style='padding:4px 8px;border:1px solid #ddd'>Qty</th><th style='padding:4px 8px;border:1px solid #ddd'>Amount</th></tr>{rows}</table>
<p>Gross ₹{invoice.GrossSubtotal:N2} − discount ₹{invoice.DiscountAmount:N2} = <b>net ₹{invoice.NetTotal:N2}</b></p></div>";
            var result = await _email.SendEmailAsync(authority.Email, $"Discount authorised: {invoice.InvoiceNumber} · {invoice.PatientName}", html);
            _audit.Record(result.Success ? "opinvoice.authority_emailed" : "opinvoice.authority_email_failed", nameof(OpInvoice), invoice.Id.ToString(),
                new { invoice.InvoiceNumber, Authority = authority.Name, To = authority.Email, Error = result.ErrorMessage });
            await _context.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Could not email discount authority for invoice {Invoice}", invoice.InvoiceNumber);
        }
    }

    public async Task<OpInvoiceDto> CollectPayment(Guid id, CollectOpPaymentRequest request)
    {
        var targetHospitalId = _currentUserService.HospitalId;
        var query = _context.OpInvoices.Include(i => i.Lines).Include(i => i.Payments).AsQueryable();

        if (targetHospitalId.HasValue && targetHospitalId != Guid.Empty)
            query = query.Where(i => i.HospitalId == targetHospitalId.Value);

        var invoice = await query.FirstOrDefaultAsync(i => i.Id == id);
        if (invoice == null)
            throw AppException.Http(404, new { message = "Invoice not found." });
        await _doctors.EnsurePatientAsync(invoice.PatientId);

        if (request.Amount <= 0)
            throw AppException.Http(400, new { message = "Payment amount must be greater than zero." });

        if (request.Amount > invoice.NetTotal - invoice.TotalPaid)
            throw AppException.Http(400, new { message = "Payment cannot exceed the outstanding balance." });

        var mode = request.PaymentMode?.Trim() ?? string.Empty;
        ValidatePayment(mode, request.PaymentReference);
        var today = DateOnly.FromDateTime(DateTime.Now);
        var paymentDate = request.PaymentDate ?? today;

        invoice.TotalPaid += request.Amount;
        invoice.BalanceDue = invoice.NetTotal - invoice.TotalPaid;
        invoice.PaymentStatus = invoice.BalanceDue <= 0 ? "Paid" : "PartiallyPaid";
        invoice.PaymentMode = mode;
        invoice.PaymentReference = string.IsNullOrWhiteSpace(request.PaymentReference) ? invoice.PaymentReference : request.PaymentReference.Trim();
        var receipt = await NewReceiptAsync(invoice, request.Amount, paymentDate, mode, request.PaymentReference);
        invoice.Payments.Add(receipt);
        if (invoice.PaymentStatus == "Paid") await DiagnosticOrdering.ReleaseAsync(_context, invoice.HospitalId, invoice.Id, invoice.InvoiceNumber, _currentUserService.Username);
        _audit.Record("opinvoice.payment", nameof(OpInvoice), invoice.Id.ToString(),
            new { receipt.ReceiptNumber, Amount = request.Amount, Mode = mode, Reference = receipt.PaymentReference, Date = paymentDate.ToString("yyyy-MM-dd"), BalanceBefore = invoice.BalanceDue + request.Amount, BalanceAfter = invoice.BalanceDue });
        await _context.SaveChangesAsync();
        return MapToDto(invoice, _currentUserService);
    }

    public static readonly string[] PaymentModes = { "Cash", "UPI", "Card", "Bank transfer" };

    private static void ValidatePayment(string mode, string? reference)
    {
        if (!PaymentModes.Contains(mode))
            throw AppException.Http(400, new { message = "Payment mode must be Cash, UPI, Card or Bank transfer." });
        if (mode != "Cash" && string.IsNullOrWhiteSpace(reference))
            throw AppException.Http(400, new { message = "Enter the transaction reference for non-cash payments." });
    }

    private async Task<OpInvoicePayment> NewReceiptAsync(OpInvoice invoice, decimal amount, DateOnly date, string mode, string? reference)
    {
        var year = date.Year;
        return new OpInvoicePayment
        {
            Id = Guid.NewGuid(),
            HospitalId = invoice.HospitalId,
            InvoiceId = invoice.Id,
            ReceiptNumber = $"OPR-{year}-{await _numbers.NextAsync(invoice.HospitalId, $"op-receipt:{year}"):D5}",
            PaymentDate = date,
            Amount = amount,
            PaymentMode = mode,
            PaymentReference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim()
        };
    }

    internal static OpInvoiceDto MapToDto(OpInvoice i, ICurrentUserService? user = null)
    {
        return new OpInvoiceDto
        {
            AllowedActions = user == null ? new() : RowActions.OpInvoice(i.BalanceDue, user),
            Id = i.Id,
            HospitalId = i.HospitalId,
            InvoiceNumber = i.InvoiceNumber,
            PatientId = i.PatientId,
            PatientName = i.PatientName,
            DoctorName = i.DoctorName,
            InvoiceDate = i.InvoiceDate,
            GrossSubtotal = i.GrossSubtotal,
            DiscountAmount = i.DiscountAmount,
            NetTotal = i.NetTotal,
            TotalPaid = i.TotalPaid,
            BalanceDue = i.BalanceDue,
            PaymentStatus = i.PaymentStatus,
            PaymentMode = i.PaymentMode,
            PaymentReference = i.PaymentReference,
            DiscountReason = i.DiscountReason,
            DiscountAuthorityId = i.DiscountAuthorityId,
            DiscountAuthorityName = i.DiscountAuthorityName,
            DiscountPercent = i.DiscountPercent,
            AdvanceHeld = i.AdvanceHeld,
            ReportIssued = i.ReportIssuedAtUtc != null, ReportIssuedAtUtc = i.ReportIssuedAtUtc,
            Payments = i.Payments.OrderBy(p => p.PaymentDate).ThenBy(p => p.ReceiptNumber).Select(p => new OpReceiptDto
            {
                Id = p.Id, ReceiptNumber = p.ReceiptNumber, PaymentDate = p.PaymentDate, Amount = p.Amount,
                PaymentMode = p.PaymentMode, PaymentReference = p.PaymentReference
            }).ToList(),
            Lines = i.Lines.Select(l => new OpInvoiceLineDto
            {
                ServiceId = l.ServiceId,
                Category = l.Category,
                ItemName = l.ItemName,
                Price = l.Price,
                Quantity = l.Quantity,
                LineTotal = l.LineTotal,
                IsPaid = l.IsPaid
            }).ToList()
        };
    }
}
