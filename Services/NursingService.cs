using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HMS.Application.Common;
using HMS.Application.Common.Interfaces;
using HMS.Application.DTOs;
using HMS.Application.Security;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HMS.Application.Services;

public class NursingService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _user;
    private readonly INumberSequence _numbers;

    private readonly IDoctorAccess _doctors;

    public NursingService(IAppDbContext db, ICurrentUserService user, INumberSequence numbers, IDoctorAccess? doctors = null)
    {
        _db = db;
        _user = user;
        _numbers = numbers;
        _doctors = doctors ?? NoDoctorAccess.Instance;
    }

    /// <summary>Admissions a doctor may see (patients currently assigned to them for IP care); null for everyone else.</summary>
    private async Task<IQueryable<Guid>?> VisibleAdmissionIds()
    {
        var patients = await _doctors.AssignedPatientIdsAsync(PatientDoctorAssignment.Ip);
        return patients == null ? null : _db.Admissions.AsNoTracking().Where(a => patients.Contains(a.PatientId)).Select(a => a.Id);
    }

    private Guid HospitalId => _user.HospitalId ?? throw AppException.Http(403, new { message = "A hospital account is required." });

    private async Task<Admission> OpenAdmissionAsync(Guid admissionId)
    {
        var hospitalId = HospitalId;
        await _doctors.EnsureAdmissionAsync(admissionId);
        var admission = await _db.Admissions.Include(a => a.Patient).Include(a => a.Bed)
            .FirstOrDefaultAsync(a => a.Id == admissionId && a.HospitalId == hospitalId)
            ?? throw AppException.Http(404, new { message = "Admission not found." });
        if (admission.Status != "Admitted")
            throw AppException.Http(400, new { message = "Nursing records can be added only while the patient is admitted." });
        return admission;
    }

    private async Task<Employee> ActiveEmployeeAsync(Guid employeeId, string what)
    {
        var hospitalId = HospitalId;
        return await _db.Employees.FirstOrDefaultAsync(e => e.Id == employeeId && e.HospitalId == hospitalId && e.IsActive)
            ?? throw AppException.Http(400, new { message = $"Select an active {what} from Staff." });
    }

    private static string Name(Employee e) => $"{e.FirstName} {e.LastName}".Trim();

    public async Task<List<NursingEntryDto>> GetEntries(Guid? admissionId)
    {
        var hospitalId = HospitalId;
        var q = _db.NursingEntries.Where(e => e.HospitalId == hospitalId);
        var visible = await VisibleAdmissionIds();
        if (visible != null) q = q.Where(e => visible.Contains(e.AdmissionId));
        if (admissionId.HasValue) q = q.Where(e => e.AdmissionId == admissionId.Value);
        return await q.OrderByDescending(e => e.RecordedAtUtc).Select(e => new NursingEntryDto
        {
            Id = e.Id, AdmissionId = e.AdmissionId, NurseEmployeeId = e.NurseEmployeeId, NurseName = e.NurseName,
            Kind = e.Kind, Text = e.Text, RecordedAtUtc = e.RecordedAtUtc
        }).ToListAsync();
    }

    public async Task<NursingEntryPageDto> GetEntryPage(NursingEntryQuery q)
    {
        var hospitalId = HospitalId;
        var page = Math.Max(q.Page, 1); var size = Math.Clamp(q.PageSize, 1, 100);
        var query = _db.NursingEntries.AsNoTracking().Where(e => e.HospitalId == hospitalId);
        var visible = await VisibleAdmissionIds();
        if (visible != null) query = query.Where(e => visible.Contains(e.AdmissionId));
        if (q.AdmissionId.HasValue) query = query.Where(e => e.AdmissionId == q.AdmissionId.Value);
        if (q.From.HasValue) { var f = DateTime.SpecifyKind(q.From.Value.ToDateTime(TimeOnly.MinValue), DateTimeKind.Local).ToUniversalTime(); query = query.Where(e => e.RecordedAtUtc >= f); }
        if (q.To.HasValue) { var t = DateTime.SpecifyKind(q.To.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Local).ToUniversalTime(); query = query.Where(e => e.RecordedAtUtc < t); }
        var total = await query.CountAsync();
        var items = await query.OrderByDescending(e => e.RecordedAtUtc).ThenBy(e => e.Id).Skip((page - 1) * size).Take(size)
            .Select(e => new NursingEntryDto
            {
                Id = e.Id, AdmissionId = e.AdmissionId, NurseEmployeeId = e.NurseEmployeeId, NurseName = e.NurseName,
                Kind = e.Kind, Text = e.Text, RecordedAtUtc = e.RecordedAtUtc
            }).ToListAsync();
        return new NursingEntryPageDto { Items = items, TotalCount = total, Page = page, PageSize = size };
    }

    public async Task<NursingEntryDto> AddEntry(CreateNursingEntryRequest request)
    {
        var admission = await OpenAdmissionAsync(request.AdmissionId);
        var nurse = await ActiveEmployeeAsync(request.NurseEmployeeId, "nurse");
        var kind = (request.Kind ?? "").Trim();
        var text = (request.Text ?? "").Trim();
        if (kind.Length == 0 || kind.Length > 80 || text.Length == 0 || text.Length > 4000)
            throw AppException.Http(400, new { message = "Enter the entry type and text (up to 4000 characters)." });
        var entry = new NursingEntry
        {
            Id = Guid.NewGuid(), HospitalId = admission.HospitalId, AdmissionId = admission.Id, NurseEmployeeId = nurse.Id, NurseName = Name(nurse),
            RecordedByUserId = _user.UserId, Kind = kind, Text = text, RecordedAtUtc = DateTime.UtcNow
        };
        _db.NursingEntries.Add(entry);
        await _db.SaveChangesAsync();
        return (await GetEntries(admission.Id)).First(e => e.Id == entry.Id);
    }

    public async Task<List<CareTaskDto>> GetTasks(Guid? admissionId)
    {
        var hospitalId = HospitalId;
        var q = _db.CareTasks.Where(t => t.HospitalId == hospitalId);
        var visible = await VisibleAdmissionIds();
        if (visible != null) q = q.Where(t => visible.Contains(t.AdmissionId));
        if (admissionId.HasValue) q = q.Where(t => t.AdmissionId == admissionId.Value);
        return await q.OrderBy(t => t.Done).ThenBy(t => t.DueAtUtc).Select(t => new CareTaskDto
        {
            Id = t.Id, AdmissionId = t.AdmissionId, Name = t.Name, AssigneeEmployeeId = t.AssigneeEmployeeId, AssigneeName = t.AssigneeName,
            Priority = t.Priority, DueAtUtc = t.DueAtUtc, Done = t.Done
        }).ToListAsync();
    }

    public async Task<CareTaskPageDto> GetTaskPage(CareTaskQuery q)
    {
        var hospitalId = HospitalId;
        var page = Math.Max(q.Page, 1); var size = Math.Clamp(q.PageSize, 1, 100);
        var scope = _db.CareTasks.AsNoTracking().Where(t => t.HospitalId == hospitalId);
        var visible = await VisibleAdmissionIds();
        if (visible != null) scope = scope.Where(t => visible.Contains(t.AdmissionId));
        if (q.AdmissionId.HasValue) scope = scope.Where(t => t.AdmissionId == q.AdmissionId.Value);
        var openCount = await scope.CountAsync(t => !t.Done);
        var query = q.Done.HasValue ? scope.Where(t => t.Done == q.Done.Value) : scope;
        var total = q.Done == false ? openCount : await query.CountAsync();
        var items = await query.OrderBy(t => t.Done).ThenBy(t => t.DueAtUtc).ThenBy(t => t.Id).Skip((page - 1) * size).Take(size)
            .Select(t => new CareTaskDto
            {
                Id = t.Id, AdmissionId = t.AdmissionId, Name = t.Name, AssigneeEmployeeId = t.AssigneeEmployeeId, AssigneeName = t.AssigneeName,
                Priority = t.Priority, DueAtUtc = t.DueAtUtc, Done = t.Done
            }).ToListAsync();
        return new CareTaskPageDto { Items = items, TotalCount = total, OpenCount = openCount, Page = page, PageSize = size };
    }

    public async Task<CareTaskDto> AddTask(CreateCareTaskRequest request)
    {
        var admission = await OpenAdmissionAsync(request.AdmissionId);
        var assignee = await ActiveEmployeeAsync(request.AssigneeEmployeeId, "nurse");
        var name = (request.Name ?? "").Trim();
        if (name.Length == 0 || name.Length > 300)
            throw AppException.Http(400, new { message = "Enter the task (up to 300 characters)." });
        if (request.Priority is not ("Routine" or "Urgent" or "STAT"))
            throw AppException.Http(400, new { message = "Priority must be Routine, Urgent or STAT." });
        var task = new CareTask
        {
            Id = Guid.NewGuid(), HospitalId = admission.HospitalId, AdmissionId = admission.Id, Name = name, AssigneeEmployeeId = assignee.Id,
            AssigneeName = Name(assignee), Priority = request.Priority, DueAtUtc = request.DueAtUtc
        };
        _db.CareTasks.Add(task);
        await _db.SaveChangesAsync();
        return (await GetTasks(admission.Id)).First(t => t.Id == task.Id);
    }

    public async Task<CareTaskDto> CompleteTask(Guid taskId, CompleteCareTaskRequest request)
    {
        var hospitalId = HospitalId;
        var task = await _db.CareTasks.FirstOrDefaultAsync(t => t.Id == taskId && t.HospitalId == hospitalId)
            ?? throw AppException.Http(404, new { message = "Task not found." });
        await _doctors.EnsureAdmissionAsync(task.AdmissionId);
        if (task.Done) throw AppException.Http(409, new { message = "This task is already completed." });
        await OpenAdmissionAsync(task.AdmissionId);
        var nurse = await ActiveEmployeeAsync(request.NurseEmployeeId, "nurse");
        task.Done = true;
        task.CompletedAtUtc = DateTime.UtcNow;
        task.CompletedByUserId = _user.UserId;
        _db.NursingEntries.Add(new NursingEntry
        {
            Id = Guid.NewGuid(), HospitalId = hospitalId, AdmissionId = task.AdmissionId, NurseEmployeeId = nurse.Id, NurseName = Name(nurse),
            RecordedByUserId = _user.UserId, Kind = "Care task completed", Text = task.Name + " · Assigned to " + task.AssigneeName, RecordedAtUtc = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return (await GetTasks(task.AdmissionId)).First(t => t.Id == task.Id);
    }

    public async Task<List<NurseAssignmentDto>> GetAssignments()
    {
        var hospitalId = HospitalId;
        var visible = await VisibleAdmissionIds();
        return await _db.NurseAssignments.Where(a => a.HospitalId == hospitalId && (visible == null || visible.Contains(a.AdmissionId)))
            .Select(a => new NurseAssignmentDto { AdmissionId = a.AdmissionId, NurseEmployeeId = a.NurseEmployeeId, NurseName = a.NurseName }).ToListAsync();
    }

    public async Task<NurseAssignmentDto> AssignNurse(Guid admissionId, AssignNurseRequest request)
    {
        var admission = await OpenAdmissionAsync(admissionId);
        var nurse = await ActiveEmployeeAsync(request.NurseEmployeeId, "nurse");
        var row = await _db.NurseAssignments.FirstOrDefaultAsync(a => a.AdmissionId == admission.Id);
        if (row == null)
        {
            row = new NurseAssignment { Id = Guid.NewGuid(), HospitalId = admission.HospitalId, AdmissionId = admission.Id };
            _db.NurseAssignments.Add(row);
        }
        row.NurseEmployeeId = nurse.Id;
        row.NurseName = Name(nurse);
        await _db.SaveChangesAsync();
        return new NurseAssignmentDto { AdmissionId = row.AdmissionId, NurseEmployeeId = row.NurseEmployeeId, NurseName = row.NurseName };
    }

    private static readonly string[] Departments = { "Pharmacy" };

    public async Task<List<IndentDto>> GetIndents()
    {
        var hospitalId = HospitalId;
        var visible = await VisibleAdmissionIds();
        var rows = await _db.Indents.Where(i => i.HospitalId == hospitalId && (visible == null || visible.Contains(i.AdmissionId))).OrderByDescending(i => i.CreatedAtUtc).ToListAsync();
        var admissionIds = rows.Select(r => r.AdmissionId).Distinct().ToList();
        var admissions = await _db.Admissions.Include(a => a.Patient).Include(a => a.Bed)
            .Where(a => admissionIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id);
        return rows.Select(i => ToDto(i, admissions.GetValueOrDefault(i.AdmissionId))).ToList();
    }

    public async Task<IndentPageDto> GetIndentPage(IndentQuery q)
    {
        var hospitalId = HospitalId;
        var page = Math.Max(q.Page, 1);
        var pageSize = Math.Clamp(q.PageSize, 1, 100);

        var visible = await VisibleAdmissionIds();
        var baseQuery = from i in _db.Indents.AsNoTracking()
                        where i.HospitalId == hospitalId && (visible == null || visible.Contains(i.AdmissionId))
                        join a in _db.Admissions on i.AdmissionId equals a.Id
                        select new { Indent = i, Patient = a.Patient.FullName, Bed = a.Bed.BedNumber };
        if (!string.IsNullOrWhiteSpace(q.Department)) { var d = q.Department.Trim().ToLower(); baseQuery = baseQuery.Where(x => x.Indent.Department.ToLower() == d); }
        var totalAll = await baseQuery.CountAsync();

        var period = baseQuery;
        if (q.From.HasValue) { var from = DateTime.SpecifyKind(q.From.Value.ToDateTime(TimeOnly.MinValue), DateTimeKind.Local).ToUniversalTime(); period = period.Where(x => x.Indent.CreatedAtUtc >= from); }
        if (q.To.HasValue) { var to = DateTime.SpecifyKind(q.To.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Local).ToUniversalTime(); period = period.Where(x => x.Indent.CreatedAtUtc < to); }

        var counts = await period.GroupBy(x => x.Indent.Status).Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync();
        var statusCounts = new Dictionary<string, int>();
        foreach (var st in new[] { "Requested", "Accepted", "Completed", "Rejected", "Cancelled" }) statusCounts[st] = counts.Where(c => c.Status == st).Sum(c => c.Count);
        var urgentOpen = await period.CountAsync(x => x.Indent.Priority == "Urgent" && (x.Indent.Status == "Requested" || x.Indent.Status == "Accepted"));

        var filtered = period;
        var term = q.Search?.Trim().ToLower();
        if (!string.IsNullOrEmpty(term))
            filtered = filtered.Where(x => x.Indent.IndentNumber.ToLower().Contains(term) || x.Patient.ToLower().Contains(term) || x.Indent.Item.ToLower().Contains(term)
                || x.Bed.ToLower().Contains(term) || x.Indent.NurseName.ToLower().Contains(term));
        if (!string.IsNullOrWhiteSpace(q.Status)) { var st = q.Status.Trim().ToLower(); filtered = filtered.Where(x => x.Indent.Status.ToLower() == st); }
        if (!string.IsNullOrWhiteSpace(q.Priority)) { var pr = q.Priority.Trim().ToLower(); filtered = filtered.Where(x => x.Indent.Priority.ToLower() == pr); }
        var totalCount = await filtered.CountAsync();

        var desc = !string.Equals(q.SortOrder, "asc", StringComparison.OrdinalIgnoreCase);
        var ordered = (q.SortBy?.ToLowerInvariant()) switch
        {
            "number" => desc ? filtered.OrderByDescending(x => x.Indent.IndentNumber) : filtered.OrderBy(x => x.Indent.IndentNumber),
            "patient" => desc ? filtered.OrderByDescending(x => x.Patient) : filtered.OrderBy(x => x.Patient),
            "item" => desc ? filtered.OrderByDescending(x => x.Indent.Item) : filtered.OrderBy(x => x.Indent.Item),
            "priority" => desc ? filtered.OrderByDescending(x => x.Indent.Priority) : filtered.OrderBy(x => x.Indent.Priority),
            "status" => desc ? filtered.OrderByDescending(x => x.Indent.Status) : filtered.OrderBy(x => x.Indent.Status),
            _ => desc ? filtered.OrderByDescending(x => x.Indent.CreatedAtUtc) : filtered.OrderBy(x => x.Indent.CreatedAtUtc),
        };
        var rows = await ordered.ThenBy(x => x.Indent.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new IndentPageDto
        {
            Items = rows.Select(r => new IndentDto
            {
                Id = r.Indent.Id, IndentNumber = r.Indent.IndentNumber, AdmissionId = r.Indent.AdmissionId, PatientName = r.Patient, BedNumber = r.Bed,
                NurseName = r.Indent.NurseName, Department = r.Indent.Department, Item = r.Indent.Item, Quantity = r.Indent.Quantity, Priority = r.Indent.Priority,
                Reference = r.Indent.Reference, Note = r.Indent.Note, Status = r.Indent.Status,
                History = (r.Indent.History ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries).ToList(),
            }).ToList(),
            TotalCount = totalCount, TotalAll = totalAll, PeriodCount = counts.Sum(c => c.Count), StatusCounts = statusCounts, UrgentOpen = urgentOpen, Page = page, PageSize = pageSize,
        };
    }

    public async Task<IndentDto> CreateIndent(CreateIndentRequest request)
    {
        var admission = await OpenAdmissionAsync(request.AdmissionId);
        if (!Departments.Contains(request.Department) || request.Priority is not ("Routine" or "Urgent"))
            throw AppException.Http(400, new { message = "Select a valid department and priority." });
        if (string.IsNullOrWhiteSpace(request.NurseName) || string.IsNullOrWhiteSpace(request.Item) || string.IsNullOrWhiteSpace(request.Reference)
            || request.Quantity < 1 || request.Quantity > 999)
            throw AppException.Http(400, new { message = "Select the nurse and item; enter quantity 1–999 and a doctor order reference." });
        var item = request.Item.Trim();
        if (await _db.Indents.AnyAsync(i => i.AdmissionId == admission.Id && i.Department == request.Department && i.Item == item
                                            && (i.Status == "Requested" || i.Status == "Accepted")))
            throw AppException.Http(409, new { message = "An open indent already exists for this item. Review it before creating another." });
        var year = DateTime.Now.Year;
        var indent = new Indent
        {
            Id = Guid.NewGuid(), HospitalId = admission.HospitalId, AdmissionId = admission.Id,
            IndentNumber = $"IND-{year}-{await _numbers.NextAsync(admission.HospitalId, $"indent:{year}"):D5}",
            NurseName = request.NurseName.Trim(), RequestedByUserId = _user.UserId, Department = request.Department, Item = item,
            Quantity = request.Quantity, Priority = request.Priority, Reference = request.Reference.Trim(), Note = request.Note?.Trim(),
            Status = "Requested", History = Line(null, "Requested by " + request.NurseName.Trim())
        };
        _db.Indents.Add(indent);
        await _db.SaveChangesAsync();
        return ToDto(indent, admission);
    }

    public async Task<IndentDto> TransitionIndent(Guid id, IndentTransitionRequest request)
    {
        var hospitalId = HospitalId;
        var indent = await _db.Indents.FirstOrDefaultAsync(i => i.Id == id && i.HospitalId == hospitalId)
            ?? throw AppException.Http(404, new { message = "Indent not found." });
        await _doctors.EnsureAdmissionAsync(indent.AdmissionId);
        var allowed = new Dictionary<string, string[]>
        {
            ["Requested"] = new[] { "Accepted", "Rejected", "Cancelled" },
            ["Accepted"] = new[] { "Completed", "Rejected" },
        };
        if (!allowed.TryGetValue(indent.Status, out var next) || !next.Contains(request.Status))
            throw AppException.Http(409, new { code = "INVALID_TRANSITION", message = "This action is no longer available." });
        var needed = request.Status == "Cancelled" ? Permissions.NursingWrite
            : Permissions.PharmacyDispense;
        if (!_user.Has(needed))
            throw AppException.Http(403, new { code = "FORBIDDEN", message = "You do not have permission for this step." });
        var note = request.Note?.Trim() ?? "";
        if (request.Status != "Accepted" && note.Length == 0)
            throw AppException.Http(400, new { message = request.Status == "Completed" ? "Enter the dispensing reference." : "Enter a reason." });
        indent.Status = request.Status;
        indent.History = Line(indent.History, request.Status + (note.Length > 0 ? " · " + note : ""));
        await _db.SaveChangesAsync();
        var admission = await _db.Admissions.Include(a => a.Patient).Include(a => a.Bed).FirstOrDefaultAsync(a => a.Id == indent.AdmissionId);
        return ToDto(indent, admission);
    }

    private static IndentDto ToDto(Indent i, Admission? a) => new()
    {
        Id = i.Id, IndentNumber = i.IndentNumber, AdmissionId = i.AdmissionId, PatientName = a?.Patient?.FullName ?? "", BedNumber = a?.Bed?.BedNumber ?? "",
        NurseName = i.NurseName, Department = i.Department, Item = i.Item, Quantity = i.Quantity, Priority = i.Priority, Reference = i.Reference,
        Note = i.Note, Status = i.Status, History = (i.History ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries).ToList()
    };

    private static string Line(string? existing, string entry)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm} · {entry}";
        return string.IsNullOrWhiteSpace(existing) ? line : existing + "\n" + line;
    }
}
