using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using HMS.Application.Common;
using HMS.Application.Common.Interfaces;
using HMS.Application.DTOs;
using HMS.Application.Security;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HMS.Application.Services;

/// <summary>
/// The doctor's day: dashboard, patient list, the full clinical record of one visit, orders to the departments, and the
/// two explicit lifecycle steps (complete the consultation, then close the appointment). It reuses the existing records
/// (appointments, consultations, prescriptions, diagnostic orders, OP invoices, admission charges) and the existing services
/// that own them; nothing here duplicates billing or worklist rules.
/// </summary>
public class DoctorWorkspaceService
{
    private static readonly string[] OpenStatuses = { "Booked", "Scheduled", "Arrived", "Checked in", "In Consultation" };
    private static readonly string[] WaitingStatuses = { "Arrived", "Checked in" };
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _user;
    private readonly IAuditLog _audit;
    private readonly IDoctorAccess _access;
    private readonly ConsultationsService _consultations;
    private readonly AdmissionsService _admissions;
    private readonly OpBillingService _opBilling;
    private readonly PrescriptionsService _prescriptions;

    public DoctorWorkspaceService(IAppDbContext db, ICurrentUserService user, IAuditLog audit, IDoctorAccess access, ConsultationsService consultations,
        AdmissionsService admissions, OpBillingService opBilling, PrescriptionsService prescriptions)
    {
        _db = db; _user = user; _audit = audit; _access = access; _consultations = consultations; _admissions = admissions;
        _opBilling = opBilling; _prescriptions = prescriptions;
    }

    private Guid HospitalId => _user.HospitalId ?? throw AppException.Http(403, new { message = "A hospital account is required." });
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);
    private static DateTime DayStartUtc => DateTime.Today.ToUniversalTime();
    private static string DoctorLabel(string first, string last)
    {
        var n = $"{first} {last}".Trim();
        return n.StartsWith("Dr", StringComparison.OrdinalIgnoreCase) ? n : "Dr. " + n;
    }

    // ───────────────────────────── identity and scope ─────────────────────────────

    public async Task<WorkspaceMeDto> Me()
    {
        var hid = HospitalId;
        var uid = _user.UserId;
        var own = uid == null ? null : await _db.Doctors.AsNoTracking().Where(d => d.HospitalId == hid && d.Employee.UserId == uid)
            .Select(d => new { d.Id, d.Employee.FirstName, d.Employee.LastName }).FirstOrDefaultAsync();
        return new WorkspaceMeDto
        {
            DoctorId = own?.Id, DoctorName = own == null ? null : DoctorLabel(own.FirstName, own.LastName),
            Restricted = await _access.RestrictedDoctorIdAsync() != null, CanOrderMedicines = _user.Has(Permissions.PrescriptionsCreate),
        };
    }

    /// <summary>A restricted doctor is always limited to their own patients; anyone else may narrow to one doctor.</summary>
    private async Task<Guid?> ScopeAsync(Guid? requested) => await _access.RestrictedDoctorIdAsync() ?? requested;

    // ───────────────────────────── encounter rows ─────────────────────────────

    private static bool Critical(PatientVital v) =>
        v.Spo2 is < 92 || v.TemperatureC is >= 39.5m or < 35m || v.PulseRate is > 130 or < 45 || v.SystolicBp is >= 180 or < 90 || v.RespiratoryRate is >= 30;

    private static WorkspaceVitalsDto Map(PatientVital v) => new()
    {
        RecordedAtUtc = v.RecordedAtUtc, NurseName = v.NurseName, TemperatureC = v.TemperatureC, PulseRate = v.PulseRate, RespiratoryRate = v.RespiratoryRate,
        SystolicBp = v.SystolicBp, DiastolicBp = v.DiastolicBp, Spo2 = v.Spo2, WeightKg = v.WeightKg, HeightCm = v.HeightCm, BloodSugar = v.BloodSugar,
        Notes = v.Notes, Critical = Critical(v),
    };

    /// <summary>
    /// Today's encounters of the scope: appointments of the day and admitted patients; or exactly one given encounter (any date or state).
    /// The doctor of an encounter is the nursing hand-off doctor when there is one, otherwise the booked / admitting doctor.
    /// </summary>
    private async Task<List<WorkspaceRowDto>> LoadRowsAsync(Guid? doctorId, Guid? appointmentId = null, Guid? admissionId = null)
    {
        var hid = HospitalId;
        var today = Today;
        var single = appointmentId != null || admissionId != null;

        var appts = _db.Appointments.AsNoTracking().Where(a => a.HospitalId == hid);
        var adms = _db.Admissions.AsNoTracking().Where(a => a.HospitalId == hid);
        if (single)
        {
            appts = appointmentId != null ? appts.Where(a => a.Id == appointmentId) : appts.Where(a => false);
            adms = admissionId != null ? adms.Where(a => a.Id == admissionId) : adms.Where(a => false);
        }
        else
        {
            appts = appts.Where(a => a.AppointmentDate == today && a.Status != "Cancelled" && a.Status != "No Show");
            adms = adms.Where(a => a.Status == "Admitted");
        }

        var mine = await _access.AssignedPatientIdsAsync();
        if (mine != null) { appts = appts.Where(a => mine.Contains(a.PatientId)); adms = adms.Where(a => mine.Contains(a.PatientId)); }
        if (doctorId != null)
        {
            var d = doctorId.Value;
            var handedAppts = _db.PatientAssignments.Where(x => x.DoctorId == d && x.AppointmentId != null).Select(x => x.AppointmentId!.Value);
            var handedAdms = _db.PatientAssignments.Where(x => x.DoctorId == d && x.AdmissionId != null).Select(x => x.AdmissionId!.Value);
            appts = appts.Where(a => a.DoctorId == d || handedAppts.Contains(a.Id));
            adms = adms.Where(a => a.DoctorId == d || handedAdms.Contains(a.Id));
        }

        var apptRows = await appts.Select(a => new { a.Id, a.PatientId, a.TokenNumber, a.AppointmentTime, a.Status, a.DoctorId, a.DoctorName }).ToListAsync();
        var admRows = await adms.Select(a => new
        {
            a.Id, a.PatientId, a.AdmissionNumber, a.DoctorId, a.Status, DocFirst = a.Doctor.Employee.FirstName, DocLast = a.Doctor.Employee.LastName,
            Bed = a.Bed.BedNumber, a.AdmissionReason,
        }).ToListAsync();

        var apptIds = apptRows.Select(a => a.Id).ToList();
        var admIds = admRows.Select(a => a.Id).ToList();
        var patientIds = apptRows.Select(a => a.PatientId).Concat(admRows.Select(a => a.PatientId)).Distinct().ToList();

        var patients = await _db.Patients.AsNoTracking().Where(p => patientIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Uhid, p.FullName, p.AgeYears, p.Dob, p.Gender }).ToDictionaryAsync(p => p.Id);
        var assigns = await _db.PatientAssignments.AsNoTracking()
            .Where(x => (x.AppointmentId != null && apptIds.Contains(x.AppointmentId.Value)) || (x.AdmissionId != null && admIds.Contains(x.AdmissionId.Value))).ToListAsync();
        var byAppt = assigns.Where(x => x.AppointmentId != null).GroupBy(x => x.AppointmentId!.Value).ToDictionary(g => g.Key, g => g.First());
        var byAdm = assigns.Where(x => x.AdmissionId != null).GroupBy(x => x.AdmissionId!.Value).ToDictionary(g => g.Key, g => g.First());
        var ipNurses = await _db.NurseAssignments.AsNoTracking().Where(n => admIds.Contains(n.AdmissionId)).ToListAsync();

        var cons = await _db.ClinicalConsultations.AsNoTracking()
            .Where(c => c.HospitalId == hid && c.Kind == "Consultation"
                && ((c.AppointmentId != null && apptIds.Contains(c.AppointmentId.Value)) || (c.AdmissionId != null && admIds.Contains(c.AdmissionId.Value) && (single || c.ConsultationDate == today))))
            .Select(c => new { c.AppointmentId, c.AdmissionId, c.Status }).ToListAsync();

        var vit = await _db.PatientVitals.AsNoTracking()
            .Where(v => patientIds.Contains(v.PatientId) && v.RecordedAtUtc == _db.PatientVitals.Where(x => x.PatientId == v.PatientId).Max(x => x.RecordedAtUtc)).ToListAsync();
        var latest = vit.GroupBy(v => v.PatientId).ToDictionary(g => g.Key, g => g.First());

        string StatusOf(IEnumerable<string> statuses) => statuses.Any(s => s == "Finalized") ? "Completed" : statuses.Any() ? "Draft" : "None";

        var rows = new List<WorkspaceRowDto>();
        foreach (var a in apptRows)
        {
            var pa = byAppt.GetValueOrDefault(a.Id);
            var effective = pa?.DoctorId ?? a.DoctorId;
            if (doctorId != null && effective != doctorId) continue;
            var p = patients.GetValueOrDefault(a.PatientId);
            if (p == null) continue;
            latest.TryGetValue(a.PatientId, out var lv);
            var open = OpenStatuses.Contains(a.Status);
            rows.Add(new WorkspaceRowDto
            {
                CareType = "OP", PatientId = a.PatientId, PatientName = p.FullName, Uhid = p.Uhid, AgeYears = p.AgeYears, Gender = p.Gender,
                AppointmentId = a.Id, AppointmentNumber = a.TokenNumber, AppointmentTime = a.AppointmentTime, AppointmentStatus = a.Status,
                DoctorId = effective, DoctorName = pa?.DoctorName ?? a.DoctorName, NurseName = pa?.NurseName,
                ConsultationStatus = StatusOf(cons.Where(c => c.AppointmentId == a.Id).Select(c => c.Status)),
                State = open ? "Open" : "Closed", LatestVitals = lv == null ? null : Map(lv), Priority = lv != null && Critical(lv) && open ? "Urgent" : "Routine",
            });
        }
        foreach (var a in admRows)
        {
            var pa = byAdm.GetValueOrDefault(a.Id);
            var effective = pa?.DoctorId ?? a.DoctorId;
            if (doctorId != null && effective != doctorId) continue;
            var p = patients.GetValueOrDefault(a.PatientId);
            if (p == null) continue;
            latest.TryGetValue(a.PatientId, out var lv);
            var status = StatusOf(cons.Where(c => c.AdmissionId == a.Id).Select(c => c.Status));
            var admitted = a.Status == "Admitted";
            rows.Add(new WorkspaceRowDto
            {
                CareType = "IP", PatientId = a.PatientId, PatientName = p.FullName, Uhid = p.Uhid, AgeYears = p.AgeYears, Gender = p.Gender,
                AdmissionId = a.Id, AdmissionNumber = a.AdmissionNumber, Bed = a.Bed, DoctorId = effective,
                DoctorName = pa?.DoctorName ?? DoctorLabel(a.DocFirst, a.DocLast), NurseName = pa?.NurseName ?? ipNurses.FirstOrDefault(n => n.AdmissionId == a.Id)?.NurseName,
                ConsultationStatus = status, State = admitted ? "Open" : "Closed", LatestVitals = lv == null ? null : Map(lv),
                Priority = !admitted ? "Routine" : lv != null && Critical(lv) ? "Urgent" : status != "Completed" ? "Attention" : "Routine",
            });
        }
        return rows;
    }

    private static int Rank(WorkspaceRowDto r) =>
        r.Priority == "Urgent" ? 0 : r.State == "Closed" ? 6 : r.AppointmentStatus == "In Consultation" ? 1 : r.CareType == "IP" ? 3 : WaitingStatuses.Contains(r.AppointmentStatus ?? "") ? 2 : 4;

    // ───────────────────────────── dashboard and list ─────────────────────────────

    public async Task<WorkspaceDashboardDto> GetDashboard(Guid? doctorId)
    {
        var scope = await ScopeAsync(doctorId);
        var rows = await LoadRowsAsync(scope);
        var hid = HospitalId;
        var today = Today;
        var treated = _db.ClinicalConsultations.AsNoTracking().Where(c => c.HospitalId == hid && c.ConsultationDate == today && c.Status == "Finalized" && c.Kind == "Consultation");
        if (scope != null) { var d = scope.Value; treated = treated.Where(c => c.DoctorId == d); }
        var treatedToday = await treated.Select(c => c.PatientId).Distinct().CountAsync();

        var op = rows.Where(r => r.CareType == "OP").ToList();
        var ip = rows.Where(r => r.CareType == "IP").ToList();
        var open = rows.Where(r => r.State == "Open").ToList();
        return new WorkspaceDashboardDto
        {
            Date = today,
            Kpis = new WorkspaceKpiDto
            {
                TotalAppointments = op.Count, IpPatients = ip.Count, Open = open.Count, Closed = rows.Count(r => r.State == "Closed"),
                TreatedToday = treatedToday, PendingConsultations = open.Count(r => r.ConsultationStatus != "Completed"),
            },
            Overview = new WorkspaceStatusOverviewDto
            {
                Scheduled = op.Count(r => r.AppointmentStatus is "Booked" or "Scheduled"),
                OpWaiting = op.Count(r => WaitingStatuses.Contains(r.AppointmentStatus ?? "")),
                InConsultation = op.Count(r => r.AppointmentStatus == "In Consultation"),
                Treated = treatedToday,
                Pending = open.Count(r => r.ConsultationStatus != "Completed"),
                Closed = op.Count(r => r.State == "Closed"),
                IpNeedingAttention = ip.Count(r => r.Priority is "Urgent" or "Attention"),
            },
        };
    }

    public async Task<WorkspaceListDto> GetList(WorkspaceListQuery q)
    {
        var rows = await LoadRowsAsync(await ScopeAsync(q.DoctorId));
        var counts = new Dictionary<string, int>
        {
            ["All"] = rows.Count, ["OP"] = rows.Count(r => r.CareType == "OP"), ["IP"] = rows.Count(r => r.CareType == "IP"),
            ["Open"] = rows.Count(r => r.State == "Open"), ["Closed"] = rows.Count(r => r.State == "Closed"),
        };
        IEnumerable<WorkspaceRowDto> f = (q.Filter ?? "All") switch
        {
            "OP" => rows.Where(r => r.CareType == "OP"),
            "IP" => rows.Where(r => r.CareType == "IP"),
            "Open" => rows.Where(r => r.State == "Open"),
            "Closed" => rows.Where(r => r.State == "Closed"),
            _ => rows,
        };
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            f = f.Where(r => r.PatientName.Contains(s, StringComparison.OrdinalIgnoreCase) || r.Uhid.Contains(s, StringComparison.OrdinalIgnoreCase)
                || (r.AppointmentNumber ?? "").Contains(s, StringComparison.OrdinalIgnoreCase) || (r.AdmissionNumber ?? "").Contains(s, StringComparison.OrdinalIgnoreCase));
        }
        var list = f.OrderBy(Rank).ThenBy(r => r.AppointmentTime ?? "zz").ThenBy(r => r.PatientName).ToList();
        var page = Math.Max(1, q.Page); var size = Math.Clamp(q.PageSize, 5, 100);
        return new WorkspaceListDto { Items = list.Skip((page - 1) * size).Take(size).ToList(), Total = list.Count, Page = page, PageSize = size, Counts = counts };
    }

    // ───────────────────────────── the clinical record ─────────────────────────────

    private async Task<WorkspaceRowDto> EncounterAsync(WorkspaceEncounterRef r)
    {
        if ((r.AppointmentId == null) == (r.AdmissionId == null)) throw AppException.Invalid("Open the patient from an appointment or an admission.");
        await _access.EnsurePatientAsync(r.PatientId);
        var scope = await _access.RestrictedDoctorIdAsync();
        var row = (await LoadRowsAsync(scope, r.AppointmentId, r.AdmissionId)).FirstOrDefault(x => x.PatientId == r.PatientId)
            ?? throw AppException.NotFound("Record not found.");
        return row;
    }

    private static bool CanOrder(WorkspaceRowDto e) => e.State == "Open";

    public async Task<WorkspaceRecordDto> GetRecord(WorkspaceEncounterRef r)
    {
        var hid = HospitalId;
        var e = await EncounterAsync(r);
        var p = await _db.Patients.AsNoTracking().FirstAsync(x => x.Id == r.PatientId);
        var admission = e.AdmissionId == null ? null : await _db.Admissions.AsNoTracking().FirstOrDefaultAsync(a => a.Id == e.AdmissionId);

        var current = await _db.ClinicalConsultations.AsNoTracking()
            .Where(c => c.Kind == "Consultation" && (e.AppointmentId != null ? c.AppointmentId == e.AppointmentId : c.AdmissionId == e.AdmissionId && c.ConsultationDate == Today))
            .OrderByDescending(c => c.Status == "Finalized").ThenByDescending(c => c.CreatedAtUtc).Select(c => (Guid?)c.Id).FirstOrDefaultAsync();

        var vitals = await _db.PatientVitals.AsNoTracking().Where(v => v.PatientId == p.Id).OrderByDescending(v => v.RecordedAtUtc).Take(30).ToListAsync();
        var notes = e.AdmissionId == null ? new List<WorkspaceNoteDto>() : await _db.NursingEntries.AsNoTracking().Where(n => n.AdmissionId == e.AdmissionId)
            .OrderByDescending(n => n.RecordedAtUtc).Take(40).Select(n => new WorkspaceNoteDto { Kind = n.Kind, Text = n.Text, NurseName = n.NurseName, RecordedAtUtc = n.RecordedAtUtc }).ToListAsync();

        var previous = (await _db.ClinicalConsultations.AsNoTracking().Where(c => c.PatientId == p.Id && (current == null || c.Id != current))
            .OrderByDescending(c => c.ConsultationDate).ThenByDescending(c => c.CreatedAtUtc).Take(20).ToListAsync())
            .Select(c => new WorkspaceConsultationSummaryDto
            {
                Id = c.Id, ConsultationDate = c.ConsultationDate, DoctorName = c.DoctorName, Kind = c.Kind, Status = c.Status, ChiefComplaint = c.ChiefComplaint,
                Diagnosis = c.Diagnosis, Advice = c.Advice, MedicineCount = Medicines(c.MedicinesJson).Count,
            }).ToList();

        var orders = (await _db.DiagnosticOrders.AsNoTracking().Where(o => o.PatientId == p.Id).OrderByDescending(o => o.CreatedAtUtc).Take(60).ToListAsync())
            .Select(o => new WorkspaceOrderRowDto
            {
                Id = o.Id, OrderNumber = o.OrderNumber, Department = o.Department, TestName = o.TestName, Status = o.Status, Priority = o.Priority, Source = o.Source,
                DoctorName = o.DoctorName, CreatedAtUtc = o.CreatedAtUtc, ReleasedAtUtc = o.ReleasedAtUtc,
                Findings = o.Status == "Completed" ? o.Findings : null, Impression = o.Status == "Completed" ? o.Impression : null,
                Results = o.Status == "Completed"
                    ? DiagnosticJson.List<DiagnosticResultLine>(o.ResultsJson).Where(l => !string.IsNullOrWhiteSpace(l.Value))
                        .Select(l => new WorkspaceResultLineDto { Name = l.Name, Value = l.Value, Unit = l.Unit, Range = l.Range }).ToList()
                    : new(),
            }).ToList();

        var rx = await _db.Prescriptions.AsNoTracking().Include(x => x.Items).Where(x => x.PatientId == p.Id).OrderByDescending(x => x.CreatedAtUtc).Take(15).ToListAsync();
        var services = new List<WorkspaceServiceLineDto>();
        var invoices = await _db.OpInvoices.AsNoTracking().Include(i => i.Lines).Where(i => i.PatientId == p.Id).OrderByDescending(i => i.InvoiceDate).Take(6).ToListAsync();
        foreach (var i in invoices)
            services.AddRange(i.Lines.Select(l => new WorkspaceServiceLineDto { Source = "OP " + i.InvoiceNumber, Category = l.Category, Name = l.ItemName, Quantity = l.Quantity, Total = l.LineTotal, At = i.InvoiceDate, Paid = i.PaymentStatus == "Paid" }));
        if (e.AdmissionId != null)
            services.AddRange((await _db.AdmissionCharges.AsNoTracking().Where(c => c.AdmissionId == e.AdmissionId && !c.IsAuto).OrderByDescending(c => c.CreatedAtUtc).Take(60).ToListAsync())
                .Select(c => new WorkspaceServiceLineDto { Source = "IP " + e.AdmissionNumber, Category = c.Category, Name = c.Description, Quantity = c.Quantity, Total = c.TotalPrice, At = c.CreatedAtUtc, Paid = false }));

        return new WorkspaceRecordDto
        {
            Patient = new WorkspacePatientDto
            {
                Id = p.Id, Uhid = p.Uhid, FullName = p.FullName, Dob = p.Dob, AgeYears = p.AgeYears, Gender = p.Gender, BloodGroup = p.BloodGroup, Phone = p.Phone, Email = p.Email,
                Address = string.Join(", ", new[] { p.AddressLine1, p.City, p.PostalCode }.Where(x => !string.IsNullOrWhiteSpace(x))),
                EmergencyContact = string.Join(" · ", new[] { p.EmergencyContactName, p.EmergencyContactPhone }.Where(x => !string.IsNullOrWhiteSpace(x))),
            },
            Encounter = e, AdmissionReason = admission?.AdmissionReason,
            Consultation = current == null ? null : await _consultations.GetConsultation(current.Value),
            LatestVitals = vitals.Count > 0 ? Map(vitals[0]) : null, VitalsHistory = vitals.Select(Map).ToList(), NursingNotes = notes,
            PreviousConsultations = previous, DiagnosticOrders = orders,
            Prescriptions = rx.Select(x => new WorkspacePrescriptionDto
            {
                Id = x.Id, PrescriptionNumber = x.PrescriptionNumber, PrescriptionDate = x.PrescriptionDate, DoctorName = x.DoctorName, Status = x.Status,
                Items = x.Items.Select(i => new WorkspaceMedicineDto { MedicineName = i.MedicineName, Dose = i.Dose, Route = i.Route, Frequency = i.Frequency, Duration = i.Duration, Quantity = i.Quantity, Instructions = i.Instructions }).ToList(),
            }).ToList(),
            Services = services.OrderByDescending(s => s.At).ToList(),
            CanOrder = CanOrder(e),
            CanStart = e.CareType == "OP" && WaitingStatuses.Contains(e.AppointmentStatus ?? ""),
            CanClose = e.CareType == "OP" && e.State == "Open" && e.ConsultationStatus == "Completed" && e.AppointmentStatus != "Booked" && e.AppointmentStatus != "Scheduled",
        };
    }

    private static List<ClinicalMedicineDto> Medicines(string? json)
    {
        try { return JsonSerializer.Deserialize<List<ClinicalMedicineDto>>(json ?? "[]", Json) ?? new(); } catch (JsonException) { return new(); }
    }

    // ───────────────────────────── catalogues for the order cart ─────────────────────────────

    public async Task<List<WorkspaceCatalogItemDto>> Catalog(string? q, string? category)
    {
        var hid = HospitalId;
        var query = _db.BillableServices.AsNoTracking().Where(s => s.HospitalId == hid && s.IsActive && !s.IsRegistrationFee);
        if (!string.IsNullOrWhiteSpace(category)) { var c = category.Trim(); query = query.Where(s => s.Category == c); }
        if (!string.IsNullOrWhiteSpace(q)) { var t = q.Trim().ToLower(); query = query.Where(s => s.Name.ToLower().Contains(t)); }
        return await query.OrderBy(s => s.Category).ThenBy(s => s.Name).Take(40).Select(s => new WorkspaceCatalogItemDto { Id = s.Id, Name = s.Name, Category = s.Category, Price = s.Price }).ToListAsync();
    }

    public async Task<List<string>> Categories()
    {
        var hid = HospitalId;
        return await _db.BillableServices.AsNoTracking().Where(s => s.HospitalId == hid && s.IsActive && !s.IsRegistrationFee).Select(s => s.Category).Distinct().OrderBy(c => c).ToListAsync();
    }

    public async Task<List<object>> MedicineSearch(string? q)
    {
        var hid = HospitalId;
        var query = _db.Medicines.AsNoTracking().Where(m => m.HospitalId == hid);
        if (!string.IsNullOrWhiteSpace(q)) { var t = q.Trim().ToLower(); query = query.Where(m => m.Name.ToLower().Contains(t) || (m.GenericName != null && m.GenericName.ToLower().Contains(t))); }
        var rows = await query.OrderBy(m => m.Name).Take(20).Select(m => new { m.Name, m.Form, m.UnitPrice }).ToListAsync();
        return rows.Cast<object>().ToList();
    }

    // ───────────────────────────── consultation save, start, close ─────────────────────────────

    private async Task<(Doctor Doctor, string Name)> DoctorAsync(Guid doctorId)
    {
        var d = await _db.Doctors.Include(x => x.Employee).FirstOrDefaultAsync(x => x.Id == doctorId && x.HospitalId == HospitalId)
            ?? throw AppException.Invalid("The doctor of this visit was not found.");
        return (d, d.Employee == null ? d.DoctorCode : DoctorLabel(d.Employee.FirstName, d.Employee.LastName));
    }

    /// <summary>The consultation of this visit, created as a draft the first time anything is saved or ordered.</summary>
    private async Task<ClinicalConsultation> EnsureConsultationAsync(WorkspaceRowDto e, Patient patient)
    {
        var hid = HospitalId;
        var today = Today;
        var existing = await _db.ClinicalConsultations
            .Where(c => c.Kind == "Consultation" && (e.AppointmentId != null ? c.AppointmentId == e.AppointmentId : c.AdmissionId == e.AdmissionId && c.ConsultationDate == today))
            .OrderByDescending(c => c.Status == "Finalized").ThenByDescending(c => c.CreatedAtUtc).FirstOrDefaultAsync();
        if (existing != null) return existing;
        var (_, doctorName) = await DoctorAsync(e.DoctorId);
        var c = new ClinicalConsultation
        {
            Id = Guid.NewGuid(), HospitalId = hid, AppointmentId = e.AppointmentId, AdmissionId = e.AdmissionId, PatientId = patient.Id, PatientName = patient.FullName,
            DoctorId = e.DoctorId, DoctorName = doctorName, ConsultationDate = today, TokenNumber = e.AppointmentNumber, Kind = "Consultation", Status = "Draft",
            ChiefComplaint = "", Diagnosis = "", MedicinesJson = "[]", CreatedAtUtc = DateTime.UtcNow, UpdatedAtUtc = DateTime.UtcNow,
        };
        _db.ClinicalConsultations.Add(c);
        _audit.Record("doctorworkspace.consultation_started", nameof(ClinicalConsultation), c.Id.ToString(), new { c.PatientName, e.CareType, e.AppointmentNumber, e.AdmissionNumber });
        return c;
    }

    /// <summary>Moves a checked-in patient to "In Consultation" and opens the draft. Never closes anything.</summary>
    public async Task<WorkspaceRecordDto> Start(WorkspaceEncounterRef r)
    {
        var e = await EncounterAsync(r);
        var patient = await _db.Patients.FirstAsync(p => p.Id == r.PatientId);
        if (e.CareType == "OP")
        {
            if (e.State != "Open") throw AppException.Conflict("APPOINTMENT_CLOSED", "This appointment is closed.");
            if (e.AppointmentStatus is "Booked" or "Scheduled") throw AppException.Conflict("NOT_CHECKED_IN", "The patient is not checked in yet. Check the patient in at the front desk first.");
            var appt = await _db.Appointments.FirstAsync(a => a.Id == e.AppointmentId);
            if (appt.Status is "Checked in" or "Arrived")
            {
                appt.Status = "In Consultation"; appt.UpdatedAtUtc = DateTime.UtcNow;
                _audit.Record("doctorworkspace.consultation_opened", nameof(Appointment), appt.Id.ToString(), new { appt.TokenNumber, appt.PatientName });
            }
        }
        await EnsureConsultationAsync(e, patient);
        await _db.SaveChangesAsync();
        return await GetRecord(r);
    }

    /// <summary>Saves the clinical notes, diagnosis and advice of the visit as a draft (creating it when needed). Completing is a separate step.</summary>
    public async Task<ConsultationDto> SaveConsultation(SaveWorkspaceConsultationRequest r)
    {
        var e = await EncounterAsync(r);
        if (e.State != "Open") throw AppException.Conflict("ENCOUNTER_CLOSED", e.CareType == "OP" ? "This appointment is closed." : "This admission is no longer active.");
        var patient = await _db.Patients.FirstAsync(p => p.Id == r.PatientId);
        var c = await EnsureConsultationAsync(e, patient);
        await _db.SaveChangesAsync();
        var req = r.Consultation ?? new SaveConsultationRequest();
        req.PatientId = patient.Id; req.DoctorId = e.DoctorId; req.AppointmentId = e.AppointmentId; req.AdmissionId = e.AdmissionId; req.Status = "Draft"; req.Kind = "Consultation";
        // Medicines are prescribed through the order cart (so pharmacy gets them); notes keep what was already prescribed.
        req.Medicines = Medicines(c.MedicinesJson);
        return await _consultations.UpdateConsultation(c.Id, req);
    }

    /// <summary>Step one of the lifecycle: checks and locks the consultation. The appointment stays open.</summary>
    public async Task<WorkspaceRecordDto> Complete(WorkspaceEncounterRef r)
    {
        var e = await EncounterAsync(r);
        if (e.State != "Open") throw AppException.Conflict("ENCOUNTER_CLOSED", "This visit is already closed.");
        var c = await _db.ClinicalConsultations.Where(x => x.Kind == "Consultation" && (e.AppointmentId != null ? x.AppointmentId == e.AppointmentId : x.AdmissionId == e.AdmissionId && x.ConsultationDate == Today))
            .OrderByDescending(x => x.CreatedAtUtc).FirstOrDefaultAsync() ?? throw AppException.Conflict("NO_CONSULTATION", "Save the clinical notes before completing the consultation.");
        if (c.Status == "Finalized") throw AppException.Conflict("RECORD_LOCKED", "The consultation is already completed.");
        await _consultations.Finalize(c.Id);
        _audit.Record("doctorworkspace.consultation_completed", nameof(ClinicalConsultation), c.Id.ToString(), new { c.PatientName, e.CareType });
        return await GetRecord(r);
    }

    /// <summary>Step two for OP: closes the appointment. Needs a completed consultation; keeps all history.</summary>
    public async Task<WorkspaceRecordDto> Close(WorkspaceEncounterRef r)
    {
        if (r.AppointmentId == null) throw AppException.Invalid("Only an outpatient appointment is closed here. An admitted patient stays open until discharge.");
        var e = await EncounterAsync(r);
        if (e.State != "Open") throw AppException.Conflict("APPOINTMENT_CLOSED", "This appointment is already closed.");
        if (e.AppointmentStatus is "Booked" or "Scheduled") throw AppException.Conflict("NOT_CHECKED_IN", "The patient is not checked in.");
        if (e.ConsultationStatus != "Completed") throw AppException.Conflict("CONSULTATION_NOT_COMPLETED", "Complete the consultation before closing the appointment.");
        var appt = await _db.Appointments.FirstAsync(a => a.Id == e.AppointmentId);
        appt.Status = "Completed"; appt.UpdatedAtUtc = DateTime.UtcNow;
        appt.Notes = (string.IsNullOrEmpty(appt.Notes) ? "" : appt.Notes + "\n") + $"{DateTime.Now:yyyy-MM-dd HH:mm} · Closed by {_user.Username}";
        _audit.Record("doctorworkspace.appointment_closed", nameof(Appointment), appt.Id.ToString(), new { appt.TokenNumber, appt.PatientName });
        await _db.SaveChangesAsync();
        return await GetRecord(r);
    }

    // ───────────────────────────── orders ─────────────────────────────

    public async Task<DoctorOrderResultDto> SubmitOrders(SubmitDoctorOrdersRequest r)
    {
        var hid = HospitalId;
        if (r.RequestKey == Guid.Empty) throw AppException.Invalid("The request key is missing. Reload and try again.");
        var prior = await _db.DoctorOrderBatches.AsNoTracking().FirstOrDefaultAsync(b => b.RequestKey == r.RequestKey);
        if (prior != null) return Replay(prior, r.PatientId);

        var services = (r.Services ?? new()).GroupBy(s => s.ServiceId).Select(g => new WorkspaceServiceItem { ServiceId = g.Key, Quantity = g.Sum(x => x.Quantity) }).ToList();
        var medicines = (r.Medicines ?? new()).Where(m => !string.IsNullOrWhiteSpace(m.MedicineName)).ToList();
        if (services.Count == 0 && medicines.Count == 0) throw AppException.Invalid("Add at least one service, test or medicine to order.");
        if (services.Any(s => s.Quantity < 1 || s.Quantity > 99)) throw AppException.Invalid("Quantity must be 1 to 99.");
        if (medicines.Count > 0 && !_user.Has(Permissions.PrescriptionsCreate)) throw AppException.Forbidden("You do not have permission to prescribe medicines.");
        var priority = string.Equals(r.Priority, "Urgent", StringComparison.OrdinalIgnoreCase) ? "Urgent" : "Routine";

        var e = await EncounterAsync(r);
        if (!CanOrder(e)) throw AppException.Conflict("ENCOUNTER_CLOSED", e.CareType == "OP" ? "This appointment is closed. Orders can no longer be added." : "This patient is no longer admitted.");
        if (e.CareType == "OP" && e.AppointmentStatus is "Booked" or "Scheduled")
            throw AppException.Conflict("NOT_CHECKED_IN", "The patient is not checked in yet.");
        var patient = await _db.Patients.AsNoTracking().FirstAsync(p => p.Id == r.PatientId);

        var ids = services.Select(s => s.ServiceId).ToList();
        var catalog = await _db.BillableServices.AsNoTracking().Where(s => s.HospitalId == hid && ids.Contains(s.Id) && s.IsActive && !s.IsRegistrationFee).ToListAsync();
        if (catalog.Count != ids.Count) throw AppException.Invalid("A selected service is not in the hospital's active service list.");

        if (!r.AllowRepeat) await EnsureNotRepeatedAsync(e, patient.Id, catalog, medicines);

        var (_, doctorName) = await DoctorAsync(e.DoctorId);
        var batchId = Guid.NewGuid();
        var started = DateTime.UtcNow.AddSeconds(-2);
        var result = new DoctorOrderResultDto { BatchId = batchId, RequestKey = r.RequestKey, CareType = e.CareType };

        var strategy = _db.Database.CreateExecutionStrategy();
        var attempt = 0;
        try
        {
            await strategy.ExecuteAsync(async () =>
            {
            if (attempt++ > 0) { (_db as Microsoft.EntityFrameworkCore.DbContext)?.ChangeTracker.Clear(); result.Lines.Clear(); result.InvoiceNumber = null; result.PrescriptionNumber = null; }
            await using var tx = await _db.Database.BeginTransactionAsync();
            var consultation = await EnsureConsultationAsync(e, patient);
            await _db.SaveChangesAsync();
            result.ConsultationId = consultation.Id;

            Guid? invoiceId = null; string? invoiceNumber = null;
            if (catalog.Count > 0)
            {
                if (e.CareType == "IP")
                {
                    foreach (var s in services)
                    {
                        var svc = catalog.First(x => x.Id == s.ServiceId);
                        await _admissions.AddCharge(e.AdmissionId!.Value, new AddAdmissionChargeRequest { Category = svc.Category, Description = svc.Name, UnitPrice = svc.Price, Quantity = s.Quantity });
                    }
                }
                else
                {
                    var appt = await _db.Appointments.AsNoTracking().FirstAsync(a => a.Id == e.AppointmentId);
                    var lines = services.Select(s => new OpInvoiceLineDto { ServiceId = s.ServiceId, Quantity = s.Quantity }).ToList();
                    if (appt.InvoiceId.HasValue && await _db.OpInvoices.AnyAsync(i => i.Id == appt.InvoiceId))
                    {
                        var inv = await _opBilling.AddLines(appt.InvoiceId.Value, new AddOpInvoiceLinesRequest { Lines = lines });
                        invoiceId = inv.Id; invoiceNumber = inv.InvoiceNumber;
                    }
                    else
                    {
                        // The visit's first bill: the consultation fee line lets the fee taken at booking be applied as usual.
                        lines.Insert(0, new OpInvoiceLineDto { ConsultationDoctorId = e.DoctorId, Quantity = 1 });
                        var inv = await _opBilling.CreateInvoice(new CreateOpInvoiceRequest { PatientId = patient.Id, PatientName = patient.FullName, DoctorName = doctorName, AppointmentId = appt.Id, Lines = lines });
                        invoiceId = inv.Id; invoiceNumber = inv.InvoiceNumber;
                    }
                    result.InvoiceNumber = invoiceNumber;
                }
            }

            var created = catalog.Count == 0 ? new List<DiagnosticOrder>() : await _db.DiagnosticOrders
                .Where(o => o.HospitalId == hid && o.PatientId == patient.Id && o.CreatedAtUtc >= started && o.OrderBatchId == null
                    && (e.CareType == "IP" ? o.AdmissionId == e.AdmissionId : o.InvoiceId == invoiceId)).ToListAsync();
            foreach (var o in created) { o.DoctorId = e.DoctorId; o.ConsultationId = consultation.Id; o.OrderBatchId = batchId; o.Priority = priority; o.DoctorName = doctorName; }

            foreach (var s in services)
            {
                var svc = catalog.First(x => x.Id == s.ServiceId);
                var orders = created.Where(o => string.Equals(o.TestName, svc.Name, StringComparison.OrdinalIgnoreCase)).ToList();
                if (orders.Count > 0)
                    foreach (var o in orders) result.Lines.Add(new DoctorOrderLineDto { Kind = o.Department, Name = o.TestName, Quantity = 1, Status = o.Status, Reference = o.OrderNumber });
                else
                    result.Lines.Add(new DoctorOrderLineDto { Kind = e.CareType == "IP" ? "IP service" : "OP service", Name = svc.Name, Quantity = s.Quantity, Status = e.CareType == "IP" ? "Charged" : "On invoice", Reference = invoiceNumber ?? e.AdmissionNumber });
            }
            result.HeldForPayment = created.Count(o => o.Status == DiagnosticOrdering.AwaitingPayment);

            if (medicines.Count > 0)
            {
                var rx = await _prescriptions.CreatePrescription(new CreatePrescriptionRequest
                {
                    PatientId = patient.Id, PatientName = patient.FullName, DoctorId = e.DoctorId, DoctorName = doctorName, ConsultationId = consultation.Id,
                    AdmissionId = e.CareType == "IP" ? e.AdmissionId : null, Items = medicines,
                });
                result.PrescriptionNumber = rx.PrescriptionNumber;
                foreach (var m in medicines) result.Lines.Add(new DoctorOrderLineDto { Kind = "Pharmacy", Name = m.MedicineName.Trim(), Quantity = Math.Max(1, m.Quantity), Status = "Prescribed", Reference = rx.PrescriptionNumber });
                var list = Medicines(consultation.MedicinesJson);
                list.AddRange(medicines.Select(m => new ClinicalMedicineDto
                {
                    Name = m.MedicineName.Trim(), Dose = m.Dose?.Trim(), Route = string.IsNullOrWhiteSpace(m.Route) ? "Oral" : m.Route.Trim(),
                    Frequency = string.IsNullOrWhiteSpace(m.Frequency) ? "1-0-1" : m.Frequency.Trim(), Duration = string.IsNullOrWhiteSpace(m.Duration) ? "5 days" : m.Duration.Trim(), Instructions = m.Instructions?.Trim(),
                }));
                var tracked = await _db.ClinicalConsultations.FirstAsync(c => c.Id == consultation.Id);
                if (tracked.Status != "Finalized") tracked.MedicinesJson = JsonSerializer.Serialize(list, Json);
            }

            Notify(e, patient, doctorName, created, result, invoiceNumber);
            _db.DoctorOrderBatches.Add(new DoctorOrderBatch
            {
                Id = batchId, HospitalId = hid, RequestKey = r.RequestKey, PatientId = patient.Id, DoctorId = e.DoctorId, AppointmentId = e.AppointmentId, AdmissionId = e.AdmissionId,
                ConsultationId = consultation.Id, CareType = e.CareType, SummaryJson = JsonSerializer.Serialize(result, Json),
            });
            _audit.Record("doctorworkspace.orders_submitted", nameof(DoctorOrderBatch), batchId.ToString(),
                new { patient.FullName, e.CareType, Doctor = doctorName, Lines = result.Lines.Select(l => $"{l.Kind}: {l.Name} × {l.Quantity}").ToList(), result.HeldForPayment });
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            });
        }
        catch (DbUpdateException)
        {
            var again = await _db.DoctorOrderBatches.AsNoTracking().FirstOrDefaultAsync(b => b.RequestKey == r.RequestKey);
            if (again != null) return Replay(again, r.PatientId);
            throw;
        }
        return result;
    }

    private static DoctorOrderResultDto Replay(DoctorOrderBatch b, Guid patientId)
    {
        if (b.PatientId != patientId) throw AppException.Conflict("REQUEST_KEY_REUSED", "This request key belongs to another patient. Reload and try again.");
        var stored = JsonSerializer.Deserialize<DoctorOrderResultDto>(b.SummaryJson, Json) ?? new DoctorOrderResultDto();
        stored.Replayed = true;
        return stored;
    }

    private async Task EnsureNotRepeatedAsync(WorkspaceRowDto e, Guid patientId, List<BillableService> catalog, List<PrescriptionItemDto> medicines)
    {
        var dup = new List<string>();
        var names = catalog.Select(c => c.Name).ToList();
        if (names.Count > 0)
        {
            var dayStart = DayStartUtc;
            dup.AddRange(await _db.DiagnosticOrders.AsNoTracking().Where(o => o.PatientId == patientId && o.CreatedAtUtc >= dayStart && o.Status != "Cancelled" && names.Contains(o.TestName)).Select(o => o.TestName).ToListAsync());
            if (e.CareType == "OP")
            {
                var invoiceId = await _db.Appointments.AsNoTracking().Where(a => a.Id == e.AppointmentId).Select(a => a.InvoiceId).FirstOrDefaultAsync();
                if (invoiceId != null)
                {
                    var svcIds = catalog.Select(c => c.Id).ToList();
                    dup.AddRange(await _db.OpInvoices.AsNoTracking().Where(i => i.Id == invoiceId).SelectMany(i => i.Lines).Where(l => l.ServiceId != null && svcIds.Contains(l.ServiceId.Value)).Select(l => l.ItemName).ToListAsync());
                }
            }
            else
            {
                var day = Today;
                dup.AddRange(await _db.AdmissionCharges.AsNoTracking().Where(c => c.AdmissionId == e.AdmissionId && !c.IsAuto && c.ChargeDate == day && names.Contains(c.Description)).Select(c => c.Description).ToListAsync());
            }
        }
        if (medicines.Count > 0)
        {
            var day = Today;
            var med = medicines.Select(m => m.MedicineName.Trim().ToLower()).ToList();
            dup.AddRange(await _db.Prescriptions.AsNoTracking().Where(x => x.PatientId == patientId && x.PrescriptionDate == day && x.Status != "Cancelled")
                .SelectMany(x => x.Items).Where(i => med.Contains(i.MedicineName.ToLower())).Select(i => i.MedicineName).ToListAsync());
        }
        if (dup.Count > 0)
            throw AppException.Conflict("DUPLICATE_ORDER", $"Already ordered for this patient today: {string.Join(", ", dup.Distinct(StringComparer.OrdinalIgnoreCase).Take(6))}. Confirm to order again.");
    }

    /// <summary>Extra notices that the automatic change notifications do not cover (tests announce themselves to the laboratory or radiology when they become workable).</summary>
    private void Notify(WorkspaceRowDto e, Patient patient, string doctorName, List<DiagnosticOrder> created, DoctorOrderResultDto result, string? invoiceNumber)
    {
        var hid = HospitalId;
        var actor = _user.Username ?? doctorName;
        if (e.CareType == "OP" && invoiceNumber != null)
            DepartmentNotices.Add(_db, hid, "billing", "OP billing", $"Services ordered by {doctorName}",
                $"{patient.FullName} ({patient.Uhid}) · invoice {invoiceNumber}" + (result.HeldForPayment > 0 ? $" · {result.HeldForPayment} test(s) wait for payment" : ""), "OpInvoice", invoiceNumber, "/billing", actor);
        if (e.CareType == "IP" && result.Lines.Any(l => l.Kind == "IP service" || l.Kind is "Laboratory" or "Radiology"))
            DepartmentNotices.Add(_db, hid, "inpatient-billing", "IP billing", $"Charges added by {doctorName}",
                $"{patient.FullName} ({patient.Uhid}) · {e.AdmissionNumber}", "Admission", e.AdmissionId.ToString(), "/inpatient-billing", actor);
        if (result.PrescriptionNumber != null)
            DepartmentNotices.Add(_db, hid, "pharmacy", "Pharmacy", $"New prescription from {doctorName}",
                $"{patient.FullName} ({patient.Uhid}) · {result.PrescriptionNumber}", "Prescription", result.PrescriptionNumber, "/pharmacy", actor);
    }
}
