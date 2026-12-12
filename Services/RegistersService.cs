using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using HMS.Application.Common;
using HMS.Application.Common.Interfaces;
using HMS.Application.DTOs;
using HMS.Application.Security;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HMS.Application.Services;

public class RegistersService
{
    public sealed record Field(string Key, string Type, bool Required);
    public sealed record Register(string Name, string ReadPermission, string ManagePermission, string[] Statuses, Field[] Fields);

    public static readonly IReadOnlyList<Register> Registers = new[]
    {
        new Register("MRD", Permissions.MrdRead, Permissions.MrdManage, new[] { "Pending", "Complete", "Released" }, new[]
        {
            new Field("patient", "patient", true), new Field("encounter", "text", true), new Field("type", "text", true), new Field("date", "date", true),
            new Field("reference", "text", true), new Field("owner", "employee", true), new Field("note", "textarea", false),
        }),
        new Register("Insurance / TPA", Permissions.InsuranceRead, Permissions.InsuranceManage, new[] { "Draft", "Submitted", "Query", "Approved", "Rejected", "Settled" }, new[]
        {
            new Field("patient", "patient", true), new Field("encounter", "text", true), new Field("insurer", "text", true), new Field("tpa", "text", false),
            new Field("policy", "text", true), new Field("reference", "text", true), new Field("requested", "number", true), new Field("approved", "number", false),
            new Field("due", "date", true), new Field("note", "textarea", false),
        }),
        new Register("Operation theatre", Permissions.TheatreRead, Permissions.TheatreManage, new[] { "Scheduled", "In progress", "Completed", "Cancelled" }, new[]
        {
            new Field("patient", "patient", true), new Field("procedure", "text", true), new Field("doctor", "doctor", true), new Field("room", "text", true),
            new Field("date", "date", true), new Field("start", "time", true), new Field("end", "time", true), new Field("anaesthetist", "text", true),
            new Field("reference", "text", true), new Field("note", "textarea", true),
        }),
        new Register("Equipment", Permissions.EquipmentRead, Permissions.EquipmentManage, new[] { "Available", "In use", "Maintenance", "Out of service" }, new[]
        {
            new Field("reference", "text", true), new Field("name", "text", true), new Field("serial", "text", false), new Field("floor", "text", true),
            new Field("vendor", "text", true), new Field("owner", "employee", true), new Field("date", "date", true), new Field("due", "date", true),
            new Field("note", "textarea", false),
        }),
    };

    private static readonly IReadOnlyDictionary<string, string[]> Transitions = new Dictionary<string, string[]>
    {
        ["Pending"] = new[] { "Complete" }, ["Complete"] = new[] { "Released" },
        ["Draft"] = new[] { "Submitted" }, ["Submitted"] = new[] { "Query", "Approved", "Rejected" }, ["Query"] = new[] { "Submitted", "Approved", "Rejected" },
        ["Approved"] = new[] { "Settled" },
        ["Scheduled"] = new[] { "In progress", "Cancelled" }, ["In progress"] = new[] { "Completed", "Cancelled" },
        ["Available"] = new[] { "In use", "Maintenance", "Out of service" }, ["In use"] = new[] { "Available", "Maintenance", "Out of service" },
        ["Maintenance"] = new[] { "Available", "Out of service" }, ["Out of service"] = new[] { "Maintenance" },
    };

    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _user;
    private readonly INumberSequence _numbers;
    private readonly IStorageService _storage;
    private readonly IDoctorAccess _doctors;

    public RegistersService(IAppDbContext db, ICurrentUserService user, INumberSequence numbers, IStorageService storage, IDoctorAccess? doctors = null)
    {
        _doctors = doctors ?? NoDoctorAccess.Instance;
        _db = db;
        _user = user;
        _numbers = numbers;
        _storage = storage;
    }

    private Guid HospitalId => _user.HospitalId ?? throw AppException.Http(403, new { message = "A hospital account is required." });
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    private Register RegisterFor(string module, bool manage)
    {
        var register = Registers.FirstOrDefault(r => r.Name == module) ?? throw AppException.Http(400, new { message = "Unknown register." });
        if (!_user.Has(manage ? register.ManagePermission : register.ReadPermission) && !(_user.Has(register.ManagePermission)))
            throw AppException.Http(403, new { code = "FORBIDDEN", message = "You do not have access to this register." });
        return register;
    }

    /// <summary>A doctor account sees only the patient records (MRD, insurance, theatre) of its assigned patients; the equipment register is not about a patient and is not filtered.</summary>
    private async Task<IQueryable<RegisterRecord>> ScopedAsync(IQueryable<RegisterRecord> q)
    {
        var mine = await _doctors.AssignedPatientIdsAsync();
        return mine == null ? q : q.Where(r => r.Module == "Equipment" || (r.PatientId != null && mine.Contains(r.PatientId.Value)));
    }

    public async Task<List<RegisterRecordDto>> GetRecords(string? module)
    {
        var hospitalId = HospitalId;
        var visible = Registers.Where(r => _user.Has(r.ReadPermission) || _user.Has(r.ManagePermission)).Select(r => r.Name).ToList();
        if (!string.IsNullOrEmpty(module))
        {
            RegisterFor(module, manage: false);
            visible = new List<string> { module };
        }
        var rows = await (await ScopedAsync(_db.RegisterRecords.Where(r => r.HospitalId == hospitalId && visible.Contains(r.Module)))).OrderByDescending(r => r.CreatedAtUtc).ToListAsync();
        return rows.Select(ToDto).ToList();
    }

    public async Task<RegisterPageDto> GetRecordPage(RegisterQuery q)
    {
        var hospitalId = HospitalId;
        var register = RegisterFor(q.Module ?? "", manage: false);
        var page = Math.Max(q.Page, 1);
        var pageSize = Math.Clamp(q.PageSize, 1, 100);

        var all = await ScopedAsync(_db.RegisterRecords.AsNoTracking().Where(r => r.HospitalId == hospitalId && r.Module == register.Name));
        var totalAll = await all.CountAsync();

        var period = all;
        if (q.From.HasValue) { var from = DateTime.SpecifyKind(q.From.Value.ToDateTime(TimeOnly.MinValue), DateTimeKind.Local).ToUniversalTime(); period = period.Where(r => r.CreatedAtUtc >= from); }
        if (q.To.HasValue) { var to = DateTime.SpecifyKind(q.To.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Local).ToUniversalTime(); period = period.Where(r => r.CreatedAtUtc < to); }
        var counts = await period.GroupBy(r => r.Status).Select(g => new { g.Key, N = g.Count() }).ToListAsync();
        var statusCounts = counts.ToDictionary(c => c.Key, c => c.N);

        var closed = new[] { "Cancelled", "Settled", "Rejected", "Released", "Completed" };
        var open = await all.Where(r => !closed.Contains(r.Status)).Select(r => r.FieldsJson).ToListAsync();
        var today = Today;
        var soon = today.AddDays(30);
        int todayCount = 0, dueSoon = 0;
        foreach (var json in open)
        {
            var f = JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? new();
            if (f.TryGetValue("date", out var d) && DateOnly.TryParse(d, out var day) && day == today) todayCount++;
            if (f.TryGetValue("due", out var du) && DateOnly.TryParse(du, out var dueDay) && dueDay <= soon) dueSoon++;
        }

        var filtered = period;
        var term = q.Search?.Trim().ToLower();
        if (!string.IsNullOrEmpty(term))
        {
            var candidates = await filtered.Select(r => new { r.Id, r.RecordNumber, r.FieldsJson }).Take(5000).ToListAsync();
            var parsed = candidates.Select(c => (c.Id, c.RecordNumber, c.FieldsJson, Fields: JsonSerializer.Deserialize<Dictionary<string, string>>(c.FieldsJson) ?? new())).ToList();
            var pids = parsed.Select(c => c.Fields.TryGetValue("patient", out var v) && Guid.TryParse(v, out var g) ? g : Guid.Empty).Where(g => g != Guid.Empty).Distinct().ToList();
            var pnames = pids.Count == 0 ? new Dictionary<Guid, string>()
                : await _db.Patients.AsNoTracking().Where(p => pids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => (p.FullName + " " + p.Uhid).ToLower());
            var matched = parsed.Where(c => c.RecordNumber.ToLower().Contains(term) || c.FieldsJson.ToLower().Contains(term)
                    || (c.Fields.TryGetValue("patient", out var pv) && Guid.TryParse(pv, out var pg) && pnames.TryGetValue(pg, out var pn) && pn.Contains(term)))
                .Select(c => c.Id).ToList();
            filtered = filtered.Where(r => matched.Contains(r.Id));
        }
        if (!string.IsNullOrWhiteSpace(q.Status)) { var s = q.Status.Trim(); filtered = filtered.Where(r => r.Status == s); }
        var totalCount = await filtered.CountAsync();

        var desc = !string.Equals(q.SortOrder, "asc", StringComparison.OrdinalIgnoreCase);
        IOrderedQueryable<RegisterRecord> ordered = (q.SortBy?.ToLowerInvariant()) switch
        {
            "number" => desc ? filtered.OrderByDescending(r => r.RecordNumber) : filtered.OrderBy(r => r.RecordNumber),
            "status" => desc ? filtered.OrderByDescending(r => r.Status) : filtered.OrderBy(r => r.Status),
            _ => desc ? filtered.OrderByDescending(r => r.CreatedAtUtc) : filtered.OrderBy(r => r.CreatedAtUtc),
        };
        var rows = await ordered.ThenBy(r => r.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        var fields = rows.Select(Read).ToList();
        static IEnumerable<Guid> Ids(IEnumerable<Dictionary<string, string>> list, string key) =>
            list.Select(f => f.TryGetValue(key, out var v) && Guid.TryParse(v, out var g) ? g : Guid.Empty).Where(g => g != Guid.Empty).Distinct();
        var patientKeys = Ids(fields, "patient").ToList();
        var doctorKeys = Ids(fields, "doctor").ToList();
        var patientNames = patientKeys.Count == 0 ? new Dictionary<Guid, string>()
            : await _db.Patients.AsNoTracking().Where(p => patientKeys.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.FullName);
        var doctorNames = doctorKeys.Count == 0 ? new Dictionary<Guid, string>()
            : (await _db.Doctors.AsNoTracking().Include(d => d.Employee).Where(d => doctorKeys.Contains(d.Id)).ToListAsync())
                .ToDictionary(d => d.Id, d => d.Employee == null ? d.DoctorCode : ("Dr. " + $"{d.Employee.FirstName} {d.Employee.LastName}".Trim().Replace("Dr. ", "")));

        string Name(Dictionary<string, string> f, string key, Dictionary<Guid, string> names) =>
            f.TryGetValue(key, out var v) && Guid.TryParse(v, out var g) && names.TryGetValue(g, out var n) ? n : "";
        string V(Dictionary<string, string> f, string key) => f.TryGetValue(key, out var v) ? v : "";

        var items = rows.Select((r, i) =>
        {
            var f = fields[i];
            var dto = ToRowDto(r, f);
            var patient = Name(f, "patient", patientNames);
            switch (register.Name)
            {
                case "Operation theatre":
                    dto.Title = V(f, "procedure");
                    dto.Subtitle = string.Join(" · ", new[] { patient, Name(f, "doctor", doctorNames) }.Where(x => x.Length > 0));
                    dto.Info = $"{V(f, "room")} · {V(f, "date")} {V(f, "start")}–{V(f, "end")}";
                    break;
                case "Equipment":
                    dto.Title = V(f, "name");
                    dto.Subtitle = $"{V(f, "reference")} · {V(f, "vendor")}";
                    dto.Info = $"{V(f, "floor")} · bought {V(f, "date")}";
                    break;
                case "Insurance / TPA":
                    dto.Title = patient;
                    dto.Subtitle = $"{V(f, "insurer")} · {V(f, "reference")}";
                    dto.Info = $"Requested ₹{V(f, "requested")}" + (V(f, "approved").Length > 0 ? $" · approved ₹{V(f, "approved")}" : "");
                    break;
                default:
                    dto.Title = patient;
                    dto.Subtitle = $"{V(f, "type")} · {V(f, "encounter")}";
                    dto.Info = $"{V(f, "reference")} · {V(f, "date")}";
                    break;
            }
            dto.DueDate = f.TryGetValue("due", out var due) && due.Length > 0 ? due : null;
            return dto;
        }).ToList();

        return new RegisterPageDto
        {
            Items = items, TotalCount = totalCount, TotalAll = totalAll, PeriodCount = statusCounts.Values.Sum(), StatusCounts = statusCounts,
            TodayCount = todayCount, DueSoon = dueSoon, Page = page, PageSize = pageSize,
        };
    }

    private static RegisterRowDto ToRowDto(RegisterRecord r, Dictionary<string, string> fields) => new()
    {
        Id = r.Id, RecordNumber = r.RecordNumber, Module = r.Module, Fields = fields, Status = r.Status, CreatedAtUtc = r.CreatedAtUtc,
        History = (r.History ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries).ToList(),
    };

    public async Task<RegisterRecordDto> Create(CreateRegisterRecordRequest request)
    {
        var hospitalId = HospitalId;
        var register = RegisterFor(request.Module, manage: true);
        var input = request.Fields ?? new Dictionary<string, string?>();
        var fields = new Dictionary<string, string>();
        foreach (var f in register.Fields)
        {
            var value = (input.TryGetValue(f.Key, out var v) ? v : null)?.Trim() ?? "";
            if (value.Length > (f.Type == "textarea" ? 2000 : 200)) throw AppException.Http(400, new { message = $"{Label(f)} is too long." });
            if (f.Required && value.Length == 0) throw AppException.Http(400, new { message = $"Complete {Label(f)}." });
            if (value.Length == 0) { fields[f.Key] = ""; continue; }
            switch (f.Type)
            {
                case "patient":
                    if (!Guid.TryParse(value, out var patientId) || !await _db.Patients.AnyAsync(p => p.Id == patientId && p.HospitalId == hospitalId))
                        throw AppException.Http(400, new { message = "Choose a registered patient." });
                    await _doctors.EnsurePatientAsync(patientId);
                    value = patientId.ToString();
                    break;
                case "employee":
                    if (!Guid.TryParse(value, out var employeeId) || !await _db.Employees.AnyAsync(e => e.Id == employeeId && e.HospitalId == hospitalId && e.IsActive))
                        throw AppException.Http(400, new { message = "Choose an active employee." });
                    value = employeeId.ToString();
                    break;
                case "doctor":
                    if (!Guid.TryParse(value, out var doctorId) || !await _db.Doctors.AnyAsync(d => d.Id == doctorId && d.HospitalId == hospitalId && d.IsActive))
                        throw AppException.Http(400, new { message = "Choose an active doctor." });
                    value = doctorId.ToString();
                    break;
                case "date":
                    if (!DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                        throw AppException.Http(400, new { message = $"Enter a valid {Label(f)}." });
                    break;
                case "time":
                    if (!Regex.IsMatch(value, "^([01][0-9]|2[0-3]):[0-5][0-9]$")) throw AppException.Http(400, new { message = "Choose a valid start and end time." });
                    break;
                case "number":
                    if (!decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var n) || n < 0 || n != Math.Round(n, 2))
                        throw AppException.Http(400, new { message = "Enter a non-negative amount with up to two decimals." });
                    value = n.ToString("0.##", CultureInfo.InvariantCulture);
                    break;
            }
            fields[f.Key] = value;
        }

        var existing = await _db.RegisterRecords.Where(r => r.HospitalId == hospitalId && r.Module == register.Name).ToListAsync();
        if (register.Name == "Insurance / TPA" && fields["approved"].Length > 0 && Amount(fields["approved"]) > Amount(fields["requested"]))
            throw AppException.Http(400, new { message = "Approved amount cannot exceed requested amount." });
        if (register.Name == "Operation theatre")
        {
            if (string.CompareOrdinal(fields["end"], fields["start"]) <= 0) throw AppException.Http(400, new { message = "Choose a valid start and end time." });
            var clash = existing.Select(r => (r.Status, F: Read(r))).Any(x => x.Status != "Cancelled" && x.F.GetValueOrDefault("date") == fields["date"]
                && (string.Equals(x.F.GetValueOrDefault("room"), fields["room"], StringComparison.OrdinalIgnoreCase) || x.F.GetValueOrDefault("doctor") == fields["doctor"] || x.F.GetValueOrDefault("patient") == fields["patient"])
                && string.CompareOrdinal(x.F.GetValueOrDefault("start"), fields["end"]) < 0 && string.CompareOrdinal(fields["start"], x.F.GetValueOrDefault("end")) < 0);
            if (clash) throw AppException.Http(409, new { message = "Theatre, surgeon or patient already booked during this time." });
        }
        if (register.Name == "Equipment" && existing.Any(r => string.Equals(Read(r).GetValueOrDefault("reference"), fields["reference"], StringComparison.OrdinalIgnoreCase)))
            throw AppException.Http(409, new { message = "Asset tag already exists." });

        var year = DateTime.Now.Year;
        var record = new RegisterRecord
        {
            Id = Guid.NewGuid(), HospitalId = hospitalId,
            RecordNumber = $"REG-{year}-{await _numbers.NextAsync(hospitalId, $"register:{year}"):D5}",
            Module = register.Name, FieldsJson = JsonSerializer.Serialize(fields), Status = register.Statuses[0], History = Line(null, "Created"),
            PatientId = fields.TryGetValue("patient", out var linked) && Guid.TryParse(linked, out var linkedId) ? linkedId : null,
        };
        _db.RegisterRecords.Add(record);
        await _db.SaveChangesAsync();
        return ToDto(record);
    }

    public async Task<RegisterRecordDto> ChangeStatus(Guid id, RegisterStatusRequest request)
    {
        var record = await RecordAsync(id, manage: true);
        var register = Registers.First(r => r.Name == record.Module);
        var note = (request.Note ?? "").Trim();
        if (note.Length == 0 || note.Length > 500 || !register.Statuses.Contains(request.Status))
            throw AppException.Http(400, new { message = "Select a status and enter a review / action note." });
        if (!Transitions.TryGetValue(record.Status, out var allowed) || !allowed.Contains(request.Status))
            throw AppException.Http(409, new { message = "This status transition is not allowed." });
        if (record.Module == "Insurance / TPA" && request.Status == "Approved")
        {
            var f = Read(record);
            var approved = f.GetValueOrDefault("approved") is { Length: > 0 } a ? Amount(a) : 0;
            if (approved <= 0 || approved > Amount(f.GetValueOrDefault("requested") ?? "0"))
                throw AppException.Http(400, new { message = "Enter a positive approved amount not exceeding the requested amount." });
        }
        record.Status = request.Status;
        record.History = Line(record.History, request.Status + " · " + note);
        await _db.SaveChangesAsync();
        return ToDto(record);
    }

    public async Task<List<EquipmentCheckDto>> GetChecks(Guid id)
    {
        var record = await RecordAsync(id, manage: false);
        return await _db.EquipmentChecks.Where(c => c.RegisterRecordId == record.Id && c.HospitalId == record.HospitalId)
            .OrderByDescending(c => c.CheckDate)
            .Select(c => new EquipmentCheckDto { Id = c.Id, RecordId = c.RegisterRecordId, CheckDate = c.CheckDate, Present = c.Present, Note = c.Note })
            .ToListAsync();
    }

    public async Task<EquipmentCheckDto> SaveCheck(Guid id, bool present, string? note, Stream photo, long length)
    {
        var record = await RecordAsync(id, manage: true);
        if (record.Module != "Equipment") throw AppException.Http(400, new { message = "Daily checks apply to equipment records." });
        var (buffer, kind) = await ImageFiles.ReadAsync(photo, length);
        await using var _ = buffer;
        var text = (note ?? "").Trim();
        if (text.Length > 500) text = text[..500];
        var today = Today;
        var stored = await _storage.UploadAsync(buffer, "check" + kind.Extension, kind.ContentType, $"h_{record.HospitalId}/equipment/{record.Id}");
        var check = await _db.EquipmentChecks.FirstOrDefaultAsync(c => c.RegisterRecordId == record.Id && c.HospitalId == record.HospitalId && c.CheckDate == today);
        var replaced = check?.PhotoKey;
        if (check == null)
        {
            check = new EquipmentCheck { Id = Guid.NewGuid(), HospitalId = record.HospitalId, RegisterRecordId = record.Id, CheckDate = today };
            _db.EquipmentChecks.Add(check);
        }
        check.Present = present;
        check.Note = text;
        check.PhotoKey = stored.FileKey;
        check.CheckedByUserId = _user.UserId;
        record.History = Line(record.History, "Photo verification · " + (present ? "Present" : "Missing") + (text.Length > 0 ? " · " + text : ""));
        await _db.SaveChangesAsync();
        if (replaced != null) await _storage.DeleteAsync(replaced);
        return new EquipmentCheckDto { Id = check.Id, RecordId = record.Id, CheckDate = check.CheckDate, Present = check.Present, Note = check.Note };
    }

    public async Task<HousekeepingPhotoContent> ReadCheckPhoto(Guid id, Guid checkId)
    {
        var record = await RecordAsync(id, manage: false);
        var check = await _db.EquipmentChecks.FirstOrDefaultAsync(c => c.Id == checkId && c.RegisterRecordId == record.Id && c.HospitalId == record.HospitalId)
            ?? throw AppException.Http(404, new { message = "Check not found." });
        if (!check.PhotoKey.StartsWith($"h_{record.HospitalId}/", StringComparison.Ordinal)) throw AppException.Http(404, new { message = "No photo is attached." });
        var stream = await _storage.OpenReadAsync(check.PhotoKey) ?? throw AppException.Http(404, new { message = "The photo file could not be found." });
        return new HousekeepingPhotoContent(stream, ImageFiles.ContentTypeOf(check.PhotoKey), check.CheckDate.ToString("yyyy-MM-dd"));
    }

    private async Task<RegisterRecord> RecordAsync(Guid id, bool manage)
    {
        var hospitalId = HospitalId;
        var record = await _db.RegisterRecords.FirstOrDefaultAsync(r => r.Id == id && r.HospitalId == hospitalId)
            ?? throw AppException.Http(404, new { message = "Record not found." });
        RegisterFor(record.Module, manage);
        if (record.PatientId.HasValue) await _doctors.EnsurePatientAsync(record.PatientId.Value);
        return record;
    }

    private static string Label(Field f) => f.Key switch
    {
        "encounter" => "Encounter / admission ID", "type" => "Document type", "date" => "Date", "reference" => "Reference", "owner" => "Responsible employee",
        "insurer" => "Insurer", "policy" => "Policy / member ID", "requested" => "Requested amount", "due" => "Follow-up / due date",
        "procedure" => "Procedure", "doctor" => "Surgeon", "room" => "Theatre / room", "start" => "Start", "end" => "End",
        "anaesthetist" => "Anaesthetist", "note" => "Notes", "name" => "Equipment name", "floor" => "Floor / department", "vendor" => "Vendor / service provider",
        "patient" => "Patient", _ => f.Key,
    };

    private static decimal Amount(string value) => decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var n) ? n : 0;

    private static Dictionary<string, string> Read(RegisterRecord r) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(r.FieldsJson) ?? new Dictionary<string, string>();

    private static string Line(string? existing, string entry)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd} · {entry}";
        return string.IsNullOrEmpty(existing) ? line : existing + "\n" + line;
    }

    private static RegisterRecordDto ToDto(RegisterRecord r) => new()
    {
        Id = r.Id, RecordNumber = r.RecordNumber, Module = r.Module, Fields = Read(r), Status = r.Status, CreatedAtUtc = r.CreatedAtUtc,
        History = (r.History ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries).ToList(),
    };
}
