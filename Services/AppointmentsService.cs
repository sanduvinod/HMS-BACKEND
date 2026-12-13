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

public class AppointmentsService
{
    private readonly IAppDbContext _context;
    private readonly ICurrentUserService _currentUserService;
    private readonly INumberSequence _numbers;
    private readonly IDoctorAccess _doctors;
    private readonly DoctorAssignmentsService? _assignments;

    public AppointmentsService(IAppDbContext context, ICurrentUserService currentUserService, INumberSequence numbers,
        IDoctorAccess? doctors = null, DoctorAssignmentsService? assignments = null)
    {
        _context = context;
        _currentUserService = currentUserService;
        _numbers = numbers;
        _doctors = doctors ?? NoDoctorAccess.Instance;
        _assignments = assignments;
    }

    /// <summary>A doctor sees only their own appointments for patients currently assigned to them for OP care.</summary>
    private async Task<IQueryable<Appointment>> Scoped()
    {
        var me = await _doctors.RestrictedDoctorIdAsync();
        var query = _context.Appointments.AsQueryable();
        if (me == null) return query;
        var ids = (await _doctors.AssignedPatientIdsAsync(PatientDoctorAssignment.Op))!;
        return query.Where(a => a.DoctorId == me.Value && ids.Contains(a.PatientId));
    }

    public async Task<List<AppointmentDto>> GetAppointments(DateOnly? date = null, Guid? doctorId = null)
    {
        var query = await Scoped();

        if (date.HasValue)
            query = query.Where(a => a.AppointmentDate == date.Value);

        if (doctorId.HasValue && doctorId.Value != Guid.Empty)
            query = query.Where(a => a.DoctorId == doctorId.Value);

        var list = await query
            .OrderByDescending(a => a.AppointmentTime)
            .Select(a => new AppointmentDto
            {
                Id = a.Id,
                HospitalId = a.HospitalId,
                TokenNumber = a.TokenNumber,
                PatientId = a.PatientId,
                PatientName = a.PatientName,
                PatientPhone = a.PatientPhone,
                PatientAge = a.PatientAge,
                PatientSex = a.PatientSex,
                DoctorId = a.DoctorId,
                DoctorName = a.DoctorName,
                AppointmentDate = a.AppointmentDate,
                AppointmentTime = a.AppointmentTime,
                ConsultationFee = a.ConsultationFee,
                PaymentReceived = a.PaymentReceived,
                InvoiceId = a.InvoiceId,
                PaymentMode = a.PaymentMode,
                PaymentReference = a.PaymentReference,
                Status = a.Status,
                Notes = a.Notes,
                CreatedAtUtc = a.CreatedAtUtc
            })
            .ToListAsync();

        return list;
    }

    private AppointmentDto Map(Appointment a) => ToDto(a);

    public async Task<AppointmentPageDto> GetAppointmentPage(AppointmentListQuery q)
    {
        var page = Math.Max(q.Page, 1);
        var pageSize = Math.Clamp(q.PageSize, 1, 100);

        var all = await Scoped();
        var scoped = all;
        if (q.DoctorId.HasValue && q.DoctorId.Value != Guid.Empty) scoped = scoped.Where(a => a.DoctorId == q.DoctorId.Value);
        var term = q.Search?.Trim().ToLower();
        if (!string.IsNullOrEmpty(term))
            scoped = scoped.Where(a => a.PatientName.ToLower().Contains(term) || a.PatientPhone.Contains(term)
                || a.TokenNumber.ToLower().Contains(term) || a.DoctorName.ToLower().Contains(term));
        if (q.From.HasValue) scoped = scoped.Where(a => a.AppointmentDate >= q.From.Value);
        if (q.To.HasValue) scoped = scoped.Where(a => a.AppointmentDate <= q.To.Value);

        var statusCounts = await scoped.GroupBy(a => a.Status).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        var periodCount = statusCounts.Values.Sum();

        var filtered = scoped;
        if (!string.IsNullOrWhiteSpace(q.Status)) { var st = q.Status.Trim(); filtered = filtered.Where(a => a.Status == st); }
        var totalCount = string.IsNullOrWhiteSpace(q.Status) ? periodCount : await filtered.CountAsync();
        var totalAll = await all.CountAsync();

        var desc = !string.Equals(q.SortOrder, "asc", StringComparison.OrdinalIgnoreCase);
        IOrderedQueryable<Appointment> ordered = (q.SortBy?.ToLowerInvariant()) switch
        {
            "patient" => desc ? filtered.OrderByDescending(a => a.PatientName) : filtered.OrderBy(a => a.PatientName),
            "doctor" => desc ? filtered.OrderByDescending(a => a.DoctorName) : filtered.OrderBy(a => a.DoctorName),
            "token" => desc ? filtered.OrderByDescending(a => a.TokenNumber) : filtered.OrderBy(a => a.TokenNumber),
            "status" => desc ? filtered.OrderByDescending(a => a.Status) : filtered.OrderBy(a => a.Status),
            _ => desc ? filtered.OrderByDescending(a => a.AppointmentDate).ThenByDescending(a => a.AppointmentTime)
                      : filtered.OrderBy(a => a.AppointmentDate).ThenBy(a => a.AppointmentTime),
        };
        var rows = await ordered.ThenBy(a => a.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        return new AppointmentPageDto
        {
            Items = rows.Select(ToDto).ToList(),
            TotalCount = totalCount,
            TotalAll = totalAll,
            PeriodCount = periodCount,
            StatusCounts = statusCounts,
            Page = page,
            PageSize = pageSize,
        };
    }

    public async Task<AppointmentDto> GetAppointment(Guid id)
    {
        var appt = await (await Scoped()).FirstOrDefaultAsync(a => a.Id == id)
            ?? throw AppException.Http(404, new { message = "Appointment not found" });
        return ToDto(appt);
    }

    /// <summary>
    /// Opening the OPD paper of a checked-in patient completes the visit, then returns the paper. A visit that is already completed just returns
    /// the paper again; one that has not been checked in yet is refused.
    /// </summary>
    public async Task<OpdPaperDto> OpenOpdPaper(Guid id)
    {
        var appt = await (await Scoped()).AsNoTracking().FirstOrDefaultAsync(a => a.Id == id)
            ?? throw AppException.Http(404, new { message = "Appointment not found" });
        if (appt.Status is "Checked in" or "In Consultation") await UpdateStatus(id, "Completed");
        else if (appt.Status != "Completed") throw AppException.Http(400, new { message = $"Check in the patient before opening the OPD paper (status: {appt.Status})." });
        return await GetOpdPaper(id);
    }

    /// <summary>
    /// The OPD consultation paper of a completed visit: doctor, patient, the vitals taken for this visit (the nurse's record first, then the
    /// doctor's consultation) and the consultation itself when one was saved. Everything comes from the database.
    /// </summary>
    public async Task<OpdPaperDto> GetOpdPaper(Guid id)
    {
        var appt = await (await Scoped()).AsNoTracking().FirstOrDefaultAsync(a => a.Id == id)
            ?? throw AppException.Http(404, new { message = "Appointment not found" });
        if (appt.Status != "Completed")
            throw AppException.Http(400, new { message = "The OPD paper is available once the consultation is completed." });
        var doctor = await _context.Doctors.AsNoTracking().FirstOrDefaultAsync(d => d.Id == appt.DoctorId);
        var patient = await _context.Patients.AsNoTracking().FirstOrDefaultAsync(p => p.Id == appt.PatientId);
        var emp = doctor == null ? null : await _context.Employees.AsNoTracking().Where(e => e.Id == doctor.EmployeeId).Select(e => new { e.FirstName, e.LastName }).FirstOrDefaultAsync();
        var doctorName = emp == null ? appt.DoctorName : $"Dr. {emp.FirstName} {emp.LastName}".Replace("Dr. Dr.", "Dr.").Trim();
        var vital = await _context.PatientVitals.AsNoTracking().Where(v => v.AppointmentId == id).OrderByDescending(v => v.RecordedAtUtc).FirstOrDefaultAsync();
        var consult = await _context.ClinicalConsultations.AsNoTracking().Where(c => c.AppointmentId == id && c.Kind == "OPD" || c.AppointmentId == id && c.Kind == null)
            .OrderByDescending(c => c.UpdatedAtUtc).FirstOrDefaultAsync()
            ?? await _context.ClinicalConsultations.AsNoTracking().Where(c => c.AppointmentId == id).OrderByDescending(c => c.UpdatedAtUtc).FirstOrDefaultAsync();

        var vitals = new OpdPaperVitalsDto
        {
            TemperatureC = vital?.TemperatureC ?? consult?.BodyTemperature, Pulse = vital?.PulseRate ?? consult?.PulseRate,
            Systolic = vital?.SystolicBp ?? consult?.BloodPressureSystolic, Diastolic = vital?.DiastolicBp ?? consult?.BloodPressureDiastolic,
            Spo2 = vital?.Spo2 ?? consult?.OxygenSaturation, HeightCm = vital?.HeightCm ?? consult?.HeightCm, WeightKg = vital?.WeightKg ?? consult?.WeightKg,
        };
        var medicines = new List<ClinicalMedicineDto>();
        if (!string.IsNullOrWhiteSpace(consult?.MedicinesJson))
        {
            try { medicines = System.Text.Json.JsonSerializer.Deserialize<List<ClinicalMedicineDto>>(consult!.MedicinesJson, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)) ?? new(); }
            catch (System.Text.Json.JsonException) { }
        }
        var address = patient == null ? null : string.Join(", ", new[] { patient.AddressLine1, patient.City, patient.PostalCode }.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!.Trim()));
        return new OpdPaperDto
        {
            AppointmentId = appt.Id, TokenNumber = appt.TokenNumber, AppointmentDate = appt.AppointmentDate, AppointmentTime = appt.AppointmentTime, Status = appt.Status,
            DoctorName = doctorName, DoctorQualification = doctor?.Qualification,
            DoctorSpecialization = doctor?.Specialization, DoctorRegistrationNo = doctor?.MedicalCouncilRegNo,
            Uhid = patient?.Uhid ?? string.Empty, PatientName = patient?.FullName ?? appt.PatientName, Phone = patient?.Phone ?? appt.PatientPhone,
            Gender = patient?.Gender, Dob = patient?.Dob, AgeYears = patient?.AgeYears, Address = string.IsNullOrWhiteSpace(address) ? null : address,
            Vitals = vitals, ChiefComplaint = consult?.ChiefComplaint, Diagnosis = consult?.Diagnosis, Advice = consult?.Advice, FollowUpDate = consult?.FollowUpDate, Medicines = medicines,
        };
    }

    public async Task<AppointmentDto> BookAppointment(BookAppointmentRequest request)
    {
        var targetHospitalId = _currentUserService.HospitalId;
        if (!targetHospitalId.HasValue || targetHospitalId == Guid.Empty)
        {
            throw AppException.Http(400, new { message = "Valid hospital context is required." });
        }

        if (!request.PatientId.HasValue || request.PatientId == Guid.Empty)
        {
            throw AppException.Http(400, new { message = "A valid PatientId is required to book an appointment." });
        }
        // A doctor can only book their own patients, under their own name.
        var restrictedDoctor = await _doctors.RestrictedDoctorIdAsync();
        if (restrictedDoctor != null)
        {
            await _doctors.EnsurePatientAsync(request.PatientId.Value);
            if (request.DoctorId != restrictedDoctor.Value)
                throw AppException.Forbidden("You can only book appointments under your own name.");
        }
        var patient = await _context.Patients.FirstOrDefaultAsync(p => p.Id == request.PatientId.Value && p.HospitalId == targetHospitalId.Value)
            ?? throw AppException.Http(404, new { message = "Patient record not found in the current hospital tenant." });

        var doctor = await _context.Doctors.Include(d => d.Employee)
            .FirstOrDefaultAsync(d => d.Id == request.DoctorId && d.HospitalId == targetHospitalId.Value)
            ?? throw AppException.Http(404, new { message = "Doctor not found in the current hospital tenant." });
        if (!doctor.IsActive)
            throw AppException.Http(400, new { message = "This doctor is not taking appointments." });

        string token = request.TokenNumber?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(token))
        {
            var tokenDay = request.AppointmentDate == default ? DateOnly.FromDateTime(DateTime.UtcNow) : request.AppointmentDate;
            token = $"TKN-{await _numbers.NextAsync(targetHospitalId.Value, $"token:{tokenDay:yyyyMMdd}"):D3}";
        }

        var apptDate = request.AppointmentDate == default ? DateOnly.FromDateTime(DateTime.UtcNow) : request.AppointmentDate;
        var apptTime = string.IsNullOrWhiteSpace(request.AppointmentTime) ? DateTime.Now.ToString("HH:mm") : request.AppointmentTime.Trim();
        ValidateTime(apptTime);
        await EnsureSlotFreeAsync(targetHospitalId.Value, null, doctor.Id, patient.Id, apptDate, apptTime);

        var fee = request.ConsultationFee;
        if (fee <= 0)
        {
            var tariff = await _context.DoctorTariffSchedules
                .Where(t => t.DoctorId == doctor.Id && t.HospitalId == targetHospitalId.Value)
                .OrderByDescending(t => t.EffectiveFromDate)
                .FirstOrDefaultAsync();
            if (tariff != null) fee = tariff.OpConsultationFee;
        }

        if (request.PaymentReceived && string.IsNullOrWhiteSpace(request.PaymentMode))
            throw AppException.Http(400, new { message = "Payment mode is required when payment is received." });

        var reference = request.PaymentReference?.Trim();
        if (reference is { Length: > 100 })
            throw AppException.Http(400, new { message = "Transaction number can be at most 100 characters." });
        var modeWithReference = request.PaymentMode?.Trim().ToLower() is "card" or "upi" or "bank transfer";
        if (!modeWithReference || string.IsNullOrEmpty(reference)) reference = null;

        var appt = new Appointment
        {
            Id = Guid.NewGuid(),
            HospitalId = targetHospitalId.Value,
            TokenNumber = token,
            PatientId = request.PatientId.Value,
            PatientName = patient.FullName,
            PatientPhone = patient.Phone,
            PatientAge = request.PatientAge,
            PatientSex = request.PatientSex,
            DoctorId = request.DoctorId,
            DoctorName = DoctorName(doctor),
            AppointmentDate = apptDate,
            AppointmentTime = apptTime,
            ConsultationFee = fee,
            PaymentReceived = request.PaymentReceived,
            PaymentMode = request.PaymentMode?.Trim() ?? string.Empty,
            PaymentReference = reference,
            Status = request.PaymentReceived ? "Checked in" : "Booked",
            Notes = History(null, "Booked" + (string.IsNullOrWhiteSpace(request.PaymentMode) ? "" : " · Payment mode: " + request.PaymentMode.Trim())
                                        + (string.IsNullOrWhiteSpace(request.Notes) ? "" : " · " + request.Notes.Trim())),
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };

        _context.Appointments.Add(appt);
        // The doctor a patient is booked with can see that patient (added in the same save).
        if (_assignments != null) await _assignments.EnsureAssigned(patient.Id, doctor.Id, PatientDoctorAssignment.Op, PatientDoctorAssignment.SourceAppointment);
        await _context.SaveChangesAsync();

        return new AppointmentDto
        {
            AllowedActions = RowActions.Appointment(appt, _currentUserService, false, DateOnly.FromDateTime(DateTime.Now)),
            Id = appt.Id,
            HospitalId = appt.HospitalId,
            TokenNumber = appt.TokenNumber,
            PatientId = appt.PatientId,
            PatientName = appt.PatientName,
            PatientPhone = appt.PatientPhone,
            PatientAge = appt.PatientAge,
            PatientSex = appt.PatientSex,
            DoctorId = appt.DoctorId,
            DoctorName = appt.DoctorName,
            AppointmentDate = appt.AppointmentDate,
            AppointmentTime = appt.AppointmentTime,
            ConsultationFee = appt.ConsultationFee,
            PaymentReceived = appt.PaymentReceived,
            InvoiceId = appt.InvoiceId,
            PaymentMode = appt.PaymentMode,
            PaymentReference = appt.PaymentReference,
            Status = appt.Status,
            Notes = appt.Notes,
            CreatedAtUtc = appt.CreatedAtUtc
        };
    }

    private static readonly Dictionary<string, string[]> Transitions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Booked"] = new[] { "Checked in", "Cancelled", "No Show" },
        ["Scheduled"] = new[] { "Checked in", "Cancelled", "No Show" },
        ["Checked in"] = new[] { "In Consultation", "Completed", "Cancelled" },
        ["Arrived"] = new[] { "In Consultation", "Completed", "Cancelled" },
        ["In Consultation"] = new[] { "Completed" },
    };

    public async Task<AppointmentDto> UpdateStatus(Guid id, string status, string? reason = null)
    {
        if (string.IsNullOrWhiteSpace(status))
            throw AppException.Http(400, new { message = "Status cannot be empty." });
        status = status.Trim();

        var appt = await (await Scoped()).FirstOrDefaultAsync(a => a.Id == id)
            ?? throw AppException.Http(404, new { message = "Appointment not found" });

        if (!Transitions.TryGetValue(appt.Status, out var next) || !next.Contains(status, StringComparer.OrdinalIgnoreCase))
            throw AppException.Http(409, new { code = "INVALID_TRANSITION", message = $"An appointment that is {appt.Status} cannot become {status}." });
        if (appt.InvoiceId.HasValue && (status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase) || status.Equals("No Show", StringComparison.OrdinalIgnoreCase)))
            throw AppException.Http(409, new { message = "This appointment has been billed. Cancel or refund the OP invoice instead." });
        if (status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(reason))
            throw AppException.Http(400, new { message = "Enter a cancellation reason." });
        if (status.Equals("Checked in", StringComparison.OrdinalIgnoreCase) && appt.AppointmentDate != DateOnly.FromDateTime(DateTime.Now))
            throw AppException.Http(400, new { message = "Check-in is available only on the appointment date." });

        appt.Status = next.First(x => x.Equals(status, StringComparison.OrdinalIgnoreCase));
        appt.Notes = History(appt.Notes, appt.Status + (string.IsNullOrWhiteSpace(reason) ? "" : " · " + reason.Trim()));
        appt.UpdatedAtUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return ToDto(appt);
    }

    public async Task<AppointmentDto> Reschedule(Guid id, RescheduleAppointmentRequest request)
    {
        var appt = await (await Scoped()).FirstOrDefaultAsync(a => a.Id == id)
            ?? throw AppException.Http(404, new { message = "Appointment not found" });
        var restrictedDoctor = await _doctors.RestrictedDoctorIdAsync();
        if (restrictedDoctor != null && request.DoctorId.HasValue && request.DoctorId.Value != restrictedDoctor.Value)
            throw AppException.Forbidden("You cannot move an appointment to another doctor.");
        if (appt.Status is not ("Booked" or "Scheduled"))
            throw AppException.Http(409, new { code = "INVALID_TRANSITION", message = "Only booked appointments can be rescheduled." });
        if (string.IsNullOrWhiteSpace(request.Reason))
            throw AppException.Http(400, new { message = "Enter a reason for rescheduling." });
        var time = (request.AppointmentTime ?? string.Empty).Trim();
        ValidateTime(time);
        var doctorId = request.DoctorId ?? appt.DoctorId;
        var doctor = await _context.Doctors.Include(d => d.Employee).FirstOrDefaultAsync(d => d.Id == doctorId && d.HospitalId == appt.HospitalId && d.IsActive)
            ?? throw AppException.Http(404, new { message = "Doctor not found or not taking appointments." });
        await EnsureSlotFreeAsync(appt.HospitalId, appt.Id, doctor.Id, appt.PatientId, request.AppointmentDate, time);

        appt.Notes = History(appt.Notes, $"Rescheduled from {appt.AppointmentDate:yyyy-MM-dd} {appt.AppointmentTime} · {request.Reason.Trim()}");
        appt.AppointmentDate = request.AppointmentDate;
        appt.AppointmentTime = time;
        appt.DoctorId = doctor.Id;
        appt.DoctorName = DoctorName(doctor);
        appt.UpdatedAtUtc = DateTime.UtcNow;
        if (_assignments != null) await _assignments.EnsureAssigned(appt.PatientId, doctor.Id, PatientDoctorAssignment.Op, PatientDoctorAssignment.SourceAppointment);
        await _context.SaveChangesAsync();
        return ToDto(appt);
    }

    private async Task EnsureSlotFreeAsync(Guid hospitalId, Guid? exceptId, Guid doctorId, Guid patientId, DateOnly date, string time)
    {
        var taken = await _context.Appointments.AnyAsync(a => a.HospitalId == hospitalId && a.Id != exceptId && a.AppointmentDate == date
            && a.AppointmentTime == time && a.Status != "Cancelled" && a.Status != "No Show" && (a.DoctorId == doctorId || a.PatientId == patientId));
        if (taken)
            throw AppException.Http(409, new { code = "SLOT_TAKEN", message = "That slot is already booked for this doctor or patient." });
    }

    private static void ValidateTime(string time)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(time, "^([01][0-9]|2[0-3]):[0-5][0-9]$"))
            throw AppException.Http(400, new { message = "Time must be HH:mm." });
    }

    private static string DoctorName(Doctor d) => d.Employee == null ? d.DoctorCode : $"{d.Employee.FirstName} {d.Employee.LastName}".Trim();

    private static string History(string? existing, string entry)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm} · {entry}";
        return string.IsNullOrWhiteSpace(existing) ? line : existing + "\n" + line;
    }

    private AppointmentDto ToDto(Appointment appt) => new()
    {
        AllowedActions = RowActions.Appointment(appt, _currentUserService, appt.InvoiceId.HasValue, DateOnly.FromDateTime(DateTime.Now)),
        Id = appt.Id, HospitalId = appt.HospitalId, TokenNumber = appt.TokenNumber, PatientId = appt.PatientId,
        PatientName = appt.PatientName, PatientPhone = appt.PatientPhone, PatientAge = appt.PatientAge, PatientSex = appt.PatientSex,
        DoctorId = appt.DoctorId, DoctorName = appt.DoctorName, AppointmentDate = appt.AppointmentDate, AppointmentTime = appt.AppointmentTime,
        ConsultationFee = appt.ConsultationFee, InvoiceId = appt.InvoiceId, PaymentReceived = appt.PaymentReceived, PaymentMode = appt.PaymentMode, PaymentReference = appt.PaymentReference,
        Status = appt.Status, Notes = appt.Notes, CreatedAtUtc = appt.CreatedAtUtc
    };
}
