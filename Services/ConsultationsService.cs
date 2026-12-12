using HMS.Application.Common.Interfaces;
using HMS.Application.Common;
using HMS.Application.DTOs;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System;

namespace HMS.Application.Services;

/// <summary>
/// Consultation notes and discharge summaries. Records start as drafts and are locked once
/// finalized: a finalized record can be read but never edited.
/// </summary>
public class ConsultationsService
{
    private readonly IAppDbContext _context;
    private readonly ICurrentUserService _currentUserService;
    private readonly IAuditLog _audit;
    private static readonly JsonSerializerOptions JsonWeb = new(JsonSerializerDefaults.Web);

    private readonly IDoctorAccess _doctors;

    public ConsultationsService(IAppDbContext context, ICurrentUserService currentUserService, IAuditLog audit, IDoctorAccess? doctors = null)
    {
        _context = context;
        _currentUserService = currentUserService;
        _audit = audit;
        _doctors = doctors ?? NoDoctorAccess.Instance;
    }

    /// <summary>
    /// What a doctor may read: records of patients currently assigned to them, plus records they wrote themselves
    /// (history stays with its original doctor after a reassignment). Everyone else is unrestricted.
    /// </summary>
    private async Task<IQueryable<ClinicalConsultation>> Readable(IQueryable<ClinicalConsultation> query)
    {
        var me = await _doctors.RestrictedDoctorIdAsync();
        if (me == null) return query;
        var ids = (await _doctors.AssignedPatientIdsAsync())!;
        return query.Where(c => c.DoctorId == me.Value || ids.Contains(c.PatientId));
    }

    /// <summary>Changing a record needs it to be the doctor's own and the patient to be currently assigned to them.</summary>
    private async Task EnsureCanWrite(Guid patientId, Guid recordDoctorId)
    {
        var me = await _doctors.RestrictedDoctorIdAsync();
        if (me == null) return;
        if (recordDoctorId != me.Value) throw AppException.Forbidden("You can only write records under your own name.");
        await _doctors.EnsurePatientAsync(patientId);
    }

    public async Task<List<ConsultationDto>> GetConsultations(Guid? patientId = null, Guid? doctorId = null)
    {
        var hospitalId = _currentUserService.HospitalId;
        var query = (await Readable(_context.ClinicalConsultations)).Where(c => c.HospitalId == hospitalId);
        if (patientId.HasValue && patientId != Guid.Empty) query = query.Where(c => c.PatientId == patientId.Value);
        if (doctorId.HasValue && doctorId != Guid.Empty) query = query.Where(c => c.DoctorId == doctorId.Value);
        var list = await query.OrderByDescending(c => c.CreatedAtUtc).ToListAsync();
        return list.Select(Map).ToList();
    }

    /// <summary>One page of records. Search, filters, dates, sorting and the dashboard counts are all worked out in the database.</summary>
    public async Task<ConsultationPageDto> GetConsultationPage(ConsultationQuery q)
    {
        var hospitalId = _currentUserService.HospitalId;
        var page = Math.Max(q.Page, 1);
        var pageSize = Math.Clamp(q.PageSize, 1, 100);

        var all = (await Readable(_context.ClinicalConsultations.AsNoTracking())).Where(c => c.HospitalId == hospitalId);
        if (q.PatientId.HasValue && q.PatientId != Guid.Empty) all = all.Where(c => c.PatientId == q.PatientId.Value);
        var totalAll = await all.CountAsync();

        var period = all;
        if (q.From.HasValue) period = period.Where(c => c.ConsultationDate >= q.From.Value);
        if (q.To.HasValue) period = period.Where(c => c.ConsultationDate <= q.To.Value);

        var statusCounts = (await period.GroupBy(c => c.Status).Select(g => new { g.Key, N = g.Count() }).ToListAsync()).ToDictionary(x => x.Key, x => x.N);
        var kindCounts = (await period.GroupBy(c => c.Kind).Select(g => new { g.Key, N = g.Count() }).ToListAsync()).ToDictionary(x => x.Key, x => x.N);

        var filtered = period;
        var term = q.Search?.Trim().ToLower();
        if (!string.IsNullOrEmpty(term))
        {
            // The screen shows ids as CN-1A2B3C4D / DS-1A2B3C4D (first 8 characters of the id).
            var idPart = term.StartsWith("cn-") || term.StartsWith("ds-") ? term[3..] : term;
            filtered = filtered.Where(c => c.PatientName.ToLower().Contains(term) || c.DoctorName.ToLower().Contains(term)
                || c.Diagnosis.ToLower().Contains(term) || c.ChiefComplaint.ToLower().Contains(term) || c.Id.ToString().StartsWith(idPart));
        }
        if (!string.IsNullOrWhiteSpace(q.Kind)) { var k = q.Kind.Trim(); filtered = filtered.Where(c => c.Kind == k); }
        if (!string.IsNullOrWhiteSpace(q.Status)) { var s = q.Status.Trim(); filtered = filtered.Where(c => c.Status == s); }
        if (q.DoctorId.HasValue && q.DoctorId != Guid.Empty) filtered = filtered.Where(c => c.DoctorId == q.DoctorId.Value);
        var totalCount = await filtered.CountAsync();

        var desc = !string.Equals(q.SortOrder, "asc", StringComparison.OrdinalIgnoreCase);
        IOrderedQueryable<ClinicalConsultation> ordered = (q.SortBy?.ToLowerInvariant()) switch
        {
            "patient" => desc ? filtered.OrderByDescending(c => c.PatientName) : filtered.OrderBy(c => c.PatientName),
            "kind" => desc ? filtered.OrderByDescending(c => c.Kind) : filtered.OrderBy(c => c.Kind),
            "doctor" => desc ? filtered.OrderByDescending(c => c.DoctorName) : filtered.OrderBy(c => c.DoctorName),
            "status" => desc ? filtered.OrderByDescending(c => c.Status) : filtered.OrderBy(c => c.Status),
            _ => desc ? filtered.OrderByDescending(c => c.CreatedAtUtc) : filtered.OrderBy(c => c.CreatedAtUtc),
        };
        var rows = await ordered.ThenBy(c => c.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new ConsultationPageDto
        {
            Items = rows.Select(Map).ToList(), TotalCount = totalCount, TotalAll = totalAll, PeriodCount = statusCounts.Values.Sum(),
            StatusCounts = statusCounts, KindCounts = kindCounts, Page = page, PageSize = pageSize,
        };
    }

    /// <summary>One record (used to refresh the open record after a change).</summary>
    public async Task<ConsultationDto> GetConsultation(Guid id)
    {
        var hospitalId = _currentUserService.HospitalId;
        var c = await (await Readable(_context.ClinicalConsultations.AsNoTracking())).FirstOrDefaultAsync(x => x.Id == id && x.HospitalId == hospitalId)
            ?? throw AppException.Http(404, new { message = "Consultation not found." });
        return Map(c);
    }

    public async Task<ConsultationDto> SaveConsultation(SaveConsultationRequest request)
    {
        var hospitalId = _currentUserService.HospitalId
            ?? throw AppException.Http(400, new { message = "Valid hospital context is required." });

        var kind = (request.Kind ?? "Consultation").Trim();
        if (kind is not ("Consultation" or "Discharge summary"))
            throw AppException.Http(400, new { message = "Kind must be Consultation or Discharge summary." });
        var status = string.IsNullOrWhiteSpace(request.Status) ? "Finalized" : request.Status.Trim();
        if (status is not ("Draft" or "Finalized"))
            throw AppException.Http(400, new { message = "Status must be Draft or Finalized." });

        // The doctor is the signed-in doctor, never whoever the browser names.
        await EnsureCanWrite(request.PatientId, request.DoctorId);
        // Names come from the stored records, not from the browser.
        var patient = await _context.Patients.FirstOrDefaultAsync(p => p.Id == request.PatientId && p.HospitalId == hospitalId)
            ?? throw AppException.Http(400, new { message = "Patient not found in this hospital." });
        var doctor = await _context.Doctors.Include(d => d.Employee).FirstOrDefaultAsync(d => d.Id == request.DoctorId && d.HospitalId == hospitalId && d.IsActive)
            ?? throw AppException.Http(400, new { message = "Select an active doctor of this hospital." });

        Guid? admissionId = null;
        if (kind == "Discharge summary")
        {
            var admission = await _context.Admissions.FirstOrDefaultAsync(a => a.Id == request.AdmissionId && a.HospitalId == hospitalId)
                ?? throw AppException.Http(400, new { message = "Select the discharged admission for this summary." });
            if (admission.Status != "Discharged" || admission.PatientId != patient.Id)
                throw AppException.Http(400, new { message = "A discharge summary needs a discharged admission of this patient." });
            if (await _context.ClinicalConsultations.AnyAsync(c => c.AdmissionId == admission.Id && c.Kind == "Discharge summary"))
                throw AppException.Http(409, new { message = "A summary already exists for this admission. Open it from the list." });
            admissionId = admission.Id;
        }

        if (request.AppointmentId.HasValue &&
            await _context.ClinicalConsultations.AnyAsync(c => c.AppointmentId == request.AppointmentId.Value && c.Status == "Finalized"))
            throw AppException.Http(409, new { message = "Consultation already finalized for this appointment." });

        var c = new ClinicalConsultation
        {
            Id = Guid.NewGuid(), HospitalId = hospitalId, AppointmentId = request.AppointmentId, Kind = kind, AdmissionId = admissionId,
            PatientId = patient.Id, PatientName = patient.FullName, DoctorId = doctor.Id, DoctorName = DoctorName(doctor),
            ConsultationDate = DateOnly.FromDateTime(DateTime.Now), TokenNumber = request.TokenNumber?.Trim(),
            Status = "Draft", CreatedAtUtc = DateTime.UtcNow, UpdatedAtUtc = DateTime.UtcNow
        };
        Apply(c, request);
        _context.ClinicalConsultations.Add(c);
        if (status == "Finalized") await FinalizeAsync(c);
        _audit.Record("clinical.created", nameof(ClinicalConsultation), c.Id.ToString(), new { c.Kind, c.Status });
        await _context.SaveChangesAsync();
        return Map(c);
    }

    /// <summary>Saves a draft. Finalized records are locked.</summary>
    public async Task<ConsultationDto> UpdateConsultation(Guid id, SaveConsultationRequest request)
    {
        var c = await (await Readable(_context.ClinicalConsultations)).FirstOrDefaultAsync(x => x.Id == id)
            ?? throw AppException.Http(404, new { message = "Consultation not found." });
        await EnsureCanWrite(c.PatientId, c.DoctorId);
        if (c.Status == "Finalized")
            throw AppException.Http(409, new { code = "RECORD_LOCKED", message = "This record is finalized and can no longer be edited." });
        Apply(c, request);
        if (string.Equals(request.Status?.Trim(), "Finalized", StringComparison.Ordinal)) await FinalizeAsync(c);
        c.UpdatedAtUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return Map(c);
    }

    /// <summary>Checks completeness, then locks the record.</summary>
    public async Task<ConsultationDto> Finalize(Guid id)
    {
        var c = await (await Readable(_context.ClinicalConsultations)).FirstOrDefaultAsync(x => x.Id == id)
            ?? throw AppException.Http(404, new { message = "Consultation not found." });
        await EnsureCanWrite(c.PatientId, c.DoctorId);
        if (c.Status == "Finalized")
            throw AppException.Http(409, new { code = "RECORD_LOCKED", message = "This record is already finalized." });
        await FinalizeAsync(c);
        await _context.SaveChangesAsync();
        return Map(c);
    }

    private async Task FinalizeAsync(ClinicalConsultation c)
    {
        if (string.IsNullOrWhiteSpace(c.ChiefComplaint) || string.IsNullOrWhiteSpace(c.Diagnosis) || string.IsNullOrWhiteSpace(c.Advice) || string.IsNullOrWhiteSpace(c.Allergies))
            throw AppException.Http(400, new { message = "Complete complaint/reason, diagnosis, allergy review and advice." });
        if (c.Kind == "Discharge summary" && (string.IsNullOrWhiteSpace(c.HospitalCourse) || string.IsNullOrWhiteSpace(c.DischargeCondition)))
            throw AppException.Http(400, new { message = "Complete the hospital course and discharge condition." });
        var medicines = ReadMedicines(c.MedicinesJson);
        if (medicines.Any(m => new[] { m.Name, m.Dose, m.Route, m.Frequency, m.Duration }.Any(string.IsNullOrWhiteSpace)))
            throw AppException.Http(400, new { message = "Complete medicine, dose, route, frequency and duration, or remove the empty row." });
        if (c.FollowUpDate.HasValue && c.FollowUpDate < c.ConsultationDate)
            throw AppException.Http(400, new { message = "Choose a follow-up date on or after the record date." });

        c.Status = "Finalized";
        c.FinalizedAtUtc = DateTime.UtcNow;
        c.FinalizedBy = _currentUserService.Username;
        _audit.Record("clinical.finalized", nameof(ClinicalConsultation), c.Id.ToString(), new { c.Kind });
        // Completing a consultation never closes the appointment: the doctor closes it as a separate, explicit step.
    }

    private static void Apply(ClinicalConsultation c, SaveConsultationRequest r)
    {
        static string? T(string? v) => v?.Trim();
        c.ChiefComplaint = T(r.ChiefComplaint) ?? "";
        c.History = T(r.History);
        c.Allergies = T(r.Allergies);
        c.Examination = T(r.Examination);
        c.BloodPressureSystolic = r.BloodPressureSystolic;
        c.BloodPressureDiastolic = r.BloodPressureDiastolic;
        c.PulseRate = r.PulseRate;
        c.BodyTemperature = r.BodyTemperature;
        c.RespiratoryRate = r.RespiratoryRate;
        c.OxygenSaturation = r.OxygenSaturation;
        c.WeightKg = r.WeightKg;
        c.HeightCm = r.HeightCm;
        c.Bmi = r.Bmi;
        c.Diagnosis = T(r.Diagnosis) ?? "";
        c.Advice = T(r.Advice);
        c.FollowUpDate = r.FollowUpDate;
        c.IsAdmittedToIp = r.IsAdmittedToIp;
        c.HospitalCourse = T(r.HospitalCourse);
        c.DischargeCondition = T(r.DischargeCondition);
        c.MedicinesJson = r.Medicines != null
            ? JsonSerializer.Serialize(r.Medicines.Select(m => new ClinicalMedicineDto
            {
                Name = (m.Name ?? "").Trim(), Dose = (m.Dose ?? "").Trim(), Route = (m.Route ?? "").Trim(),
                Frequency = (m.Frequency ?? "").Trim(), Duration = (m.Duration ?? "").Trim(), Instructions = (m.Instructions ?? "").Trim()
            }).ToList(), JsonWeb)
            : "[]";
    }

    private static List<ClinicalMedicineDto> ReadMedicines(string? json)
    {
        try { return JsonSerializer.Deserialize<List<ClinicalMedicineDto>>(json ?? "[]", JsonWeb) ?? new(); }
        catch (JsonException) { return new(); }
    }

    private static string DoctorName(Doctor d)
    {
        if (d.Employee == null) return d.DoctorCode;
        var name = $"{d.Employee.FirstName} {d.Employee.LastName}".Trim();
        return name.StartsWith("Dr", StringComparison.OrdinalIgnoreCase) ? name : "Dr. " + name;
    }

    private static ConsultationDto Map(ClinicalConsultation c) => new()
    {
        Id = c.Id, HospitalId = c.HospitalId, AppointmentId = c.AppointmentId, PatientId = c.PatientId, PatientName = c.PatientName,
        DoctorId = c.DoctorId, DoctorName = c.DoctorName, ConsultationDate = c.ConsultationDate, TokenNumber = c.TokenNumber,
        ChiefComplaint = c.ChiefComplaint, History = c.History, Allergies = c.Allergies, Examination = c.Examination,
        BloodPressureSystolic = c.BloodPressureSystolic, BloodPressureDiastolic = c.BloodPressureDiastolic, PulseRate = c.PulseRate,
        BodyTemperature = c.BodyTemperature, RespiratoryRate = c.RespiratoryRate, OxygenSaturation = c.OxygenSaturation,
        WeightKg = c.WeightKg, HeightCm = c.HeightCm, Bmi = c.Bmi, Diagnosis = c.Diagnosis, Advice = c.Advice, FollowUpDate = c.FollowUpDate,
        IsAdmittedToIp = c.IsAdmittedToIp, Status = c.Status, CreatedAtUtc = c.CreatedAtUtc,
        Kind = c.Kind, AdmissionId = c.AdmissionId, HospitalCourse = c.HospitalCourse, DischargeCondition = c.DischargeCondition,
        Medicines = ReadMedicines(c.MedicinesJson), FinalizedAtUtc = c.FinalizedAtUtc, FinalizedBy = c.FinalizedBy
    };
}
