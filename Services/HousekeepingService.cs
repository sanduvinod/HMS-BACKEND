using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HMS.Application.Common;
using HMS.Application.Common.Interfaces;
using HMS.Application.DTOs;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HMS.Application.Services;

public class HousekeepingService
{
    public static readonly IReadOnlyList<string> Checklist = new[]
    {
        "Waste removed and segregated",
        "Surfaces and touch points cleaned",
        "Floor cleaned and dry",
        "Linen replaced where applicable",
        "Supplies replenished and area checked",
    };
    public static readonly IReadOnlyList<string> Kinds = new[] { "Routine cleaning", "Discharge cleaning", "Spill cleanup" };
    public static readonly IReadOnlyList<string> Priorities = new[] { "Normal", "High" };
    public const string StaffDepartment = "Housekeeping";
    public const long MaxPhotoBytes = 5 * 1024 * 1024;

    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _user;
    private readonly INumberSequence _numbers;
    private readonly IStorageService _storage;

    private readonly IAuditLog _audit;

    public HousekeepingService(IAppDbContext db, ICurrentUserService user, INumberSequence numbers, IStorageService storage, IAuditLog audit)
    {
        _audit = audit;
        _db = db;
        _user = user;
        _numbers = numbers;
        _storage = storage;
    }

    private Guid HospitalId => _user.HospitalId ?? throw AppException.Http(403, new { message = "A hospital account is required." });

    public static async Task QueueBedCleaningAsync(IAppDbContext db, INumberSequence numbers, Bed bed)
    {
        var cycle = bed.CurrentCleaningCycle;
        if (await db.HousekeepingTasks.AnyAsync(t => t.HospitalId == bed.HospitalId && t.BedId == bed.Id && t.CleaningCycle == cycle))
            return;
        if (db.HousekeepingTasks.Local.Any(t => t.BedId == bed.Id && t.CleaningCycle == cycle))
            return;
        var ward = await db.Wards.Where(w => w.Id == bed.WardId && w.HospitalId == bed.HospitalId).Select(w => w.Name).FirstOrDefaultAsync();
        var year = DateTime.Now.Year;
        db.HousekeepingTasks.Add(new HousekeepingTask
        {
            Id = Guid.NewGuid(), HospitalId = bed.HospitalId,
            TaskNumber = $"HK-{year}-{await numbers.NextAsync(bed.HospitalId, $"housekeeping:{year}"):D5}",
            Area = string.IsNullOrWhiteSpace(ward) ? bed.BedNumber : $"{ward} · {bed.BedNumber}",
            Kind = "Discharge cleaning", Priority = "High", Status = "Open", Checks = Checklist.Select(_ => false).ToList(),
            AssigneeName = string.Empty,
            BedId = bed.Id, CleaningCycle = cycle, History = Line(null, "Created · bed needs cleaning (cycle " + cycle + ")"),
        });
    }

    public async Task<List<HousekeepingTaskDto>> GetTasks()
    {
        var hospitalId = HospitalId;
        var rows = await _db.HousekeepingTasks.Where(t => t.HospitalId == hospitalId).OrderByDescending(t => t.CreatedAtUtc).ToListAsync();
        var bedIds = rows.Where(t => t.BedId.HasValue).Select(t => t.BedId!.Value).Distinct().ToList();
        var beds = await _db.Beds.Where(b => b.HospitalId == hospitalId && bedIds.Contains(b.Id)).ToDictionaryAsync(b => b.Id, b => b.BedNumber);
        return rows.Select(t => ToDto(t, t.BedId.HasValue && beds.TryGetValue(t.BedId.Value, out var n) ? n : null)).ToList();
    }

    public async Task<HousekeepingPageDto> GetTaskPage(HousekeepingTaskQuery q)
    {
        var hospitalId = HospitalId;
        var page = Math.Max(q.Page, 1);
        var pageSize = Math.Clamp(q.PageSize, 1, 100);

        var all = _db.HousekeepingTasks.AsNoTracking().Where(t => t.HospitalId == hospitalId);
        var counts = await all.GroupBy(t => t.Status).Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync();
        var statusCounts = new Dictionary<string, int>();
        foreach (var s in new[] { "Open", "In progress", "Awaiting review", "Approved" })
            statusCounts[s] = counts.Where(c => c.Status == s).Sum(c => c.Count);
        var highPending = await all.CountAsync(t => t.Priority == "High" && t.Status != "Approved");

        var filtered = all;
        var term = q.Search?.Trim().ToLower();
        if (!string.IsNullOrEmpty(term))
            filtered = filtered.Where(t => t.TaskNumber.ToLower().Contains(term) || t.Area.ToLower().Contains(term) || t.AssigneeName.ToLower().Contains(term));
        if (!string.IsNullOrWhiteSpace(q.Status)) { var s = q.Status.Trim().ToLower(); filtered = filtered.Where(t => t.Status.ToLower() == s); }
        if (!string.IsNullOrWhiteSpace(q.Priority)) { var p = q.Priority.Trim().ToLower(); filtered = filtered.Where(t => t.Priority.ToLower() == p); }
        if (!string.IsNullOrWhiteSpace(q.Kind)) { var k = q.Kind.Trim().ToLower(); filtered = filtered.Where(t => t.Kind.ToLower() == k); }
        if (q.AssigneeId.HasValue && q.AssigneeId != Guid.Empty) filtered = filtered.Where(t => t.AssigneeEmployeeId == q.AssigneeId.Value);
        var totalCount = await filtered.CountAsync();

        var desc = !string.Equals(q.SortOrder, "asc", StringComparison.OrdinalIgnoreCase);
        IOrderedQueryable<HousekeepingTask> ordered = (q.SortBy?.ToLowerInvariant()) switch
        {
            "task" => desc ? filtered.OrderByDescending(t => t.TaskNumber) : filtered.OrderBy(t => t.TaskNumber),
            "area" => desc ? filtered.OrderByDescending(t => t.Area) : filtered.OrderBy(t => t.Area),
            "kind" => desc ? filtered.OrderByDescending(t => t.Kind) : filtered.OrderBy(t => t.Kind),
            "priority" => desc ? filtered.OrderByDescending(t => t.Priority) : filtered.OrderBy(t => t.Priority),
            "assignee" => desc ? filtered.OrderByDescending(t => t.AssigneeName) : filtered.OrderBy(t => t.AssigneeName),
            "status" => desc ? filtered.OrderByDescending(t => t.Status) : filtered.OrderBy(t => t.Status),
            _ => desc ? filtered.OrderByDescending(t => t.CreatedAtUtc) : filtered.OrderBy(t => t.CreatedAtUtc),
        };
        var rows = await ordered.ThenBy(t => t.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        var bedIds = rows.Where(t => t.BedId.HasValue).Select(t => t.BedId!.Value).Distinct().ToList();
        var beds = await _db.Beds.Where(b => b.HospitalId == hospitalId && bedIds.Contains(b.Id)).ToDictionaryAsync(b => b.Id, b => b.BedNumber);
        return new HousekeepingPageDto
        {
            Items = rows.Select(t => ToDto(t, t.BedId.HasValue && beds.TryGetValue(t.BedId.Value, out var n) ? n : null)).ToList(),
            TotalCount = totalCount, TotalAll = counts.Sum(c => c.Count), StatusCounts = statusCounts, HighPending = highPending, Page = page, PageSize = pageSize,
        };
    }

    public async Task<List<HousekeepingStaffDto>> GetStaff()
    {
        var hospitalId = HospitalId;
        return await _db.Employees.Where(e => e.HospitalId == hospitalId && e.IsActive && e.Department == StaffDepartment)
            .OrderBy(e => e.FirstName).ThenBy(e => e.LastName)
            .Select(e => new HousekeepingStaffDto { Id = e.Id, EmployeeCode = e.EmployeeCode, Name = (e.FirstName + " " + e.LastName).Trim() })
            .ToListAsync();
    }

    public async Task<HousekeepingTaskDto> Create(CreateHousekeepingTaskRequest request)
    {
        var hospitalId = HospitalId;
        var area = (request.Area ?? "").Trim();
        if (area.Length == 0 || area.Length > 120)
            throw AppException.Http(400, new { message = "Select a location (up to 120 characters)." });
        if (!Kinds.Contains(request.Kind)) throw AppException.Http(400, new { message = "Select a cleaning type." });
        if (!Priorities.Contains(request.Priority)) throw AppException.Http(400, new { message = "Select a priority." });
        var assignee = request.AssigneeEmployeeId.HasValue ? await StaffAsync(request.AssigneeEmployeeId.Value) : null;
        var year = DateTime.Now.Year;
        var task = new HousekeepingTask
        {
            Id = Guid.NewGuid(), HospitalId = hospitalId,
            TaskNumber = $"HK-{year}-{await _numbers.NextAsync(hospitalId, $"housekeeping:{year}"):D5}",
            Area = area, Kind = request.Kind, Priority = request.Priority,
            AssigneeEmployeeId = assignee?.Id, AssigneeName = assignee == null ? "" : Name(assignee),
            Status = "Open", Checks = Checklist.Select(_ => false).ToList(), History = Line(null, "Created"),
        };
        _db.HousekeepingTasks.Add(task);
        await _db.SaveChangesAsync();
        return ToDto(task, null);
    }

    public async Task<HousekeepingTaskDto> Assign(Guid id, AssignHousekeepingTaskRequest request)
    {
        var task = await TaskAsync(id);
        if (task.Status is not ("Open" or "In progress"))
            throw AppException.Http(409, new { message = "Staff can be changed only before the task is submitted." });
        if (task.Status == "In progress" && !request.AssigneeEmployeeId.HasValue)
            throw AppException.Http(400, new { message = "A task in progress needs an assigned staff member." });
        var assignee = request.AssigneeEmployeeId.HasValue ? await StaffAsync(request.AssigneeEmployeeId.Value) : null;
        if (task.AssigneeEmployeeId == assignee?.Id) return await DtoAsync(task);
        task.AssigneeEmployeeId = assignee?.Id;
        task.AssigneeName = assignee == null ? "" : Name(assignee);
        task.History = Line(task.History, assignee == null ? "Unassigned" : "Assigned to " + task.AssigneeName);
        await _db.SaveChangesAsync();
        return await DtoAsync(task);
    }

    public async Task<HousekeepingTaskDto> Start(Guid id)
    {
        var task = await TaskAsync(id);
        if (task.Status != "Open") throw AppException.Http(409, new { message = "Only an open task can be started." });
        if (!task.AssigneeEmployeeId.HasValue) throw AppException.Http(400, new { message = "Assign a staff member before starting." });
        await StaffAsync(task.AssigneeEmployeeId.Value);
        task.Status = "In progress";
        task.History = Line(task.History, "Cleaning started · " + task.AssigneeName);
        await _db.SaveChangesAsync();
        return await DtoAsync(task);
    }

    public async Task<HousekeepingTaskDto> UpdateChecks(Guid id, UpdateHousekeepingChecksRequest request)
    {
        var task = await InProgressAsync(id);
        if (request.Checks == null || request.Checks.Count != Checklist.Count)
            throw AppException.Http(400, new { message = $"Send one value for each of the {Checklist.Count} checklist items." });
        task.Checks = request.Checks.ToList();
        await _db.SaveChangesAsync();
        return await DtoAsync(task);
    }

    public async Task<HousekeepingTaskDto> AttachPhoto(Guid id, string kind, Stream content, long length, string fileName)
    {
        var before = Kind(kind);
        var task = await InProgressAsync(id);
        var (buffer, type) = await ImageFiles.ReadAsync(content, length);
        await using var _ = buffer;
        var safeName = Path.GetFileName(fileName ?? "").Trim();
        if (safeName.Length == 0 || safeName.Length > 120) safeName = kind + type.Extension;
        var stored = await _storage.UploadAsync(buffer, kind + type.Extension, type.ContentType, $"h_{task.HospitalId}/housekeeping/{task.Id}");
        var previous = before ? task.BeforePhotoKey : task.AfterPhotoKey;
        if (before) { task.BeforePhotoKey = stored.FileKey; task.BeforePhotoName = safeName; }
        else { task.AfterPhotoKey = stored.FileKey; task.AfterPhotoName = safeName; }
        task.History = Line(task.History, (before ? "Before" : "After") + " photo attached");
        await _db.SaveChangesAsync();
        if (previous != null) await _storage.DeleteAsync(previous);
        return await DtoAsync(task);
    }

    public async Task<HousekeepingTaskDto> RemovePhoto(Guid id, string kind)
    {
        var before = Kind(kind);
        var task = await InProgressAsync(id);
        var previous = before ? task.BeforePhotoKey : task.AfterPhotoKey;
        if (previous == null) return await DtoAsync(task);
        if (before) { task.BeforePhotoKey = null; task.BeforePhotoName = null; }
        else { task.AfterPhotoKey = null; task.AfterPhotoName = null; }
        task.History = Line(task.History, (before ? "Before" : "After") + " photo removed");
        await _db.SaveChangesAsync();
        await _storage.DeleteAsync(previous);
        return await DtoAsync(task);
    }

    public async Task<HousekeepingPhotoContent> ReadPhoto(Guid id, string kind)
    {
        var before = Kind(kind);
        var task = await TaskAsync(id);
        var key = before ? task.BeforePhotoKey : task.AfterPhotoKey;
        var name = (before ? task.BeforePhotoName : task.AfterPhotoName) ?? kind;
        if (key == null || !key.StartsWith($"h_{task.HospitalId}/", StringComparison.Ordinal))
            throw AppException.Http(404, new { message = "No photo is attached." });
        var stream = await _storage.OpenReadAsync(key) ?? throw AppException.Http(404, new { message = "The photo file could not be found." });
        return new HousekeepingPhotoContent(stream, ContentTypeOf(key), name);
    }

    public async Task<HousekeepingTaskDto> Submit(Guid id)
    {
        var task = await InProgressAsync(id);
        if (task.Checks.Count != Checklist.Count || !task.Checks.All(c => c) || task.BeforePhotoKey == null || task.AfterPhotoKey == null)
            throw AppException.Http(400, new { message = "Complete every checklist item and attach before and after photos." });
        task.Status = "Awaiting review";
        task.History = Line(task.History, "Submitted for supervisor review");
        await _db.SaveChangesAsync();
        return await DtoAsync(task);
    }

    public async Task<HousekeepingTaskDto> Review(Guid id, ReviewHousekeepingTaskRequest request)
    {
        var task = await TaskAsync(id);
        if (task.Status != "Awaiting review") throw AppException.Http(409, new { message = "This task is not awaiting review." });
        var note = (request.Note ?? "").Trim();
        if (note.Length == 0 || note.Length > 500) throw AppException.Http(400, new { message = "Enter a supervisor review note (up to 500 characters)." });

        if (request.Approved)
        {
            if (task.BedId.HasValue)
            {
                var bed = await _db.Beds.FirstOrDefaultAsync(b => b.Id == task.BedId.Value && b.HospitalId == task.HospitalId);
                var occupied = bed != null && await _db.Admissions.AnyAsync(a => a.BedId == bed.Id && a.Status == "Admitted");
                if (bed == null || bed.Status != "Cleaning required" || bed.CurrentCleaningCycle != task.CleaningCycle || occupied)
                    throw AppException.Http(409, new { message = "The bed is no longer awaiting this cleaning cycle. Approval was not applied." });
                _audit.Record("bed.cleaned", nameof(Bed), bed.Id.ToString(), new { by = _user.Username, Bed = bed.BedNumber });
                bed.Status = "Available";
                bed.CurrentPatientId = null;
            }
            task.Status = "Approved";
            task.ApprovedAtUtc = DateTime.UtcNow;
            task.History = Line(task.History, "Approved · " + note);
        }
        else
        {
            task.Status = "In progress";
            task.Checks = Checklist.Select(_ => false).ToList();
            task.AfterPhotoKey = null;
            task.AfterPhotoName = null;
            task.History = Line(task.History, "Returned for rework · " + note);
        }
        task.ReviewedByUserId = _user.UserId;
        await _db.SaveChangesAsync();
        return await DtoAsync(task);
    }

    private async Task<HousekeepingTask> TaskAsync(Guid id)
    {
        var hospitalId = HospitalId;
        return await _db.HousekeepingTasks.FirstOrDefaultAsync(t => t.Id == id && t.HospitalId == hospitalId)
            ?? throw AppException.Http(404, new { message = "Cleaning task not found." });
    }

    private async Task<HousekeepingTask> InProgressAsync(Guid id)
    {
        var task = await TaskAsync(id);
        if (task.Status != "In progress") throw AppException.Http(409, new { message = "The checklist and photos can be changed only while cleaning is in progress." });
        return task;
    }

    private async Task<Employee> StaffAsync(Guid employeeId)
    {
        var hospitalId = HospitalId;
        return await _db.Employees.FirstOrDefaultAsync(e => e.Id == employeeId && e.HospitalId == hospitalId && e.IsActive && e.Department == StaffDepartment)
            ?? throw AppException.Http(400, new { message = "Select an active member of the Housekeeping department." });
    }

    private async Task<HousekeepingTaskDto> DtoAsync(HousekeepingTask t)
    {
        string? bedNumber = null;
        if (t.BedId.HasValue)
            bedNumber = await _db.Beds.Where(b => b.Id == t.BedId.Value && b.HospitalId == t.HospitalId).Select(b => b.BedNumber).FirstOrDefaultAsync();
        return ToDto(t, bedNumber);
    }

    private static HousekeepingTaskDto ToDto(HousekeepingTask t, string? bedNumber) => new()
    {
        Id = t.Id, TaskNumber = t.TaskNumber, Area = t.Area, Kind = t.Kind, Priority = t.Priority,
        AssigneeEmployeeId = t.AssigneeEmployeeId, AssigneeName = t.AssigneeName, Status = t.Status,
        Checklist = Checklist.ToList(), Checks = t.Checks.ToList(),
        Before = t.BeforePhotoKey == null ? null : new HousekeepingPhotoDto { Name = t.BeforePhotoName ?? "before", ContentType = ContentTypeOf(t.BeforePhotoKey) },
        After = t.AfterPhotoKey == null ? null : new HousekeepingPhotoDto { Name = t.AfterPhotoName ?? "after", ContentType = ContentTypeOf(t.AfterPhotoKey) },
        BedId = t.BedId, BedNumber = bedNumber, CleaningCycle = t.CleaningCycle,
        History = (t.History ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries).ToList(),
        CreatedAtUtc = t.CreatedAtUtc,
    };

    private static bool Kind(string kind) => kind switch
    {
        "before" => true,
        "after" => false,
        _ => throw AppException.Http(404, new { message = "Photo kind must be before or after." }),
    };

    private static string Name(Employee e) => $"{e.FirstName} {e.LastName}".Trim();

    private static string ContentTypeOf(string key) => ImageFiles.ContentTypeOf(key);

    private static string Line(string? existing, string entry)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm} · {entry}";
        return string.IsNullOrEmpty(existing) ? line : existing + "\n" + line;
    }
}
