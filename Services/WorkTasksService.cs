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

public class WorkTasksService
{
    private static readonly IReadOnlyDictionary<string, string[]> Transitions = new Dictionary<string, string[]>
    {
        ["Assigned"] = new[] { "In progress", "Cancelled" },
        ["In progress"] = new[] { "Completed", "Blocked", "Cancelled" },
        ["Blocked"] = new[] { "In progress", "Cancelled" },
    };

    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _user;
    private readonly INumberSequence _numbers;

    public WorkTasksService(IAppDbContext db, ICurrentUserService user, INumberSequence numbers)
    {
        _db = db;
        _user = user;
        _numbers = numbers;
    }

    private Guid HospitalId => _user.HospitalId ?? throw AppException.Http(403, new { message = "A hospital account is required." });
    private bool CanManage => _user.Has(Permissions.WorkTasksManage);

    private async Task<Guid?> OwnEmployeeIdAsync()
    {
        var hospitalId = HospitalId;
        if (!_user.UserId.HasValue) return null;
        return await _db.Employees.Where(e => e.HospitalId == hospitalId && e.UserId == _user.UserId && e.IsActive).Select(e => (Guid?)e.Id).FirstOrDefaultAsync();
    }

    public async Task<WorkTaskScopeDto> GetScope() => new() { CanManage = CanManage, OwnEmployeeId = await OwnEmployeeIdAsync() };

    public async Task<List<WorkTaskDto>> GetTasks()
    {
        var hospitalId = HospitalId;
        var q = _db.WorkTasks.Where(t => t.HospitalId == hospitalId);
        if (!CanManage)
        {
            var own = await OwnEmployeeIdAsync();
            if (!own.HasValue) return new List<WorkTaskDto>();
            q = q.Where(t => t.EmployeeId == own.Value);
        }
        var rows = await q.OrderByDescending(t => t.CreatedAtUtc).ToListAsync();
        return rows.Select(ToDto).ToList();
    }

    public async Task<OperationsPageDto<WorkTaskDto>> GetTaskPage(int page, int pageSize)
    {
        var hospitalId = HospitalId;
        page = Math.Max(page, 1); pageSize = Math.Clamp(pageSize, 1, 100);
        var q = _db.WorkTasks.AsNoTracking().Where(t => t.HospitalId == hospitalId);
        if (!CanManage)
        {
            var own = await OwnEmployeeIdAsync();
            if (!own.HasValue) return new OperationsPageDto<WorkTaskDto> { Page = page, PageSize = pageSize };
            q = q.Where(t => t.EmployeeId == own.Value);
        }
        var total = await q.CountAsync();
        var rows = await q.OrderByDescending(t => t.CreatedAtUtc).ThenBy(t => t.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new OperationsPageDto<WorkTaskDto> { Items = rows.Select(ToDto).ToList(), TotalCount = total, Page = page, PageSize = pageSize };
    }

    public async Task<WorkTaskDto> Create(CreateWorkTaskRequest r)
    {
        var hospitalId = HospitalId;
        var title = (r.Title ?? "").Trim();
        var employee = await _db.Employees.FirstOrDefaultAsync(e => e.Id == r.EmployeeId && e.HospitalId == hospitalId && e.IsActive);
        if (employee == null || title.Length == 0 || title.Length > 200 || r.DueDate == default)
            throw AppException.Http(400, new { message = "Enter task, active employee and valid due date." });
        if (!FinanceService.Priorities.Contains(r.Priority)) throw AppException.Http(400, new { message = "Select a priority." });
        var floor = (r.Floor ?? "").Trim();
        if (floor.Length == 0) floor = "Unassigned";
        var year = DateTime.Now.Year;
        var task = new WorkTask
        {
            Id = Guid.NewGuid(), HospitalId = hospitalId,
            TaskNumber = $"WORK-{year}-{await _numbers.NextAsync(hospitalId, $"work-task:{year}"):D5}",
            Title = title, EmployeeId = employee.Id, EmployeeName = $"{employee.FirstName} {employee.LastName}".Trim(),
            Floor = floor.Length > 100 ? floor[..100] : floor, DueDate = r.DueDate, Priority = r.Priority,
            Note = Limit(r.Note, 1000), Status = "Assigned", History = Line(null, "Assigned"),
        };
        _db.WorkTasks.Add(task);
        await _db.SaveChangesAsync();
        return ToDto(task);
    }

    public async Task<WorkTaskDto> Move(Guid id, WorkTaskStatusRequest r)
    {
        var hospitalId = HospitalId;
        var task = await _db.WorkTasks.FirstOrDefaultAsync(t => t.Id == id && t.HospitalId == hospitalId)
            ?? throw AppException.Http(404, new { message = "Task not found." });
        if (!CanManage && task.EmployeeId != await OwnEmployeeIdAsync())
            throw AppException.Http(403, new { message = "This task belongs to another employee." });
        if (!Transitions.TryGetValue(task.Status, out var allowed) || !allowed.Contains(r.Status))
            throw AppException.Http(409, new { message = "Task transition not allowed." });
        var note = (r.Note ?? "").Trim();
        if (r.Status is "Blocked" or "Cancelled" && note.Length == 0) throw AppException.Http(400, new { message = "Enter a reason." });
        task.Status = r.Status;
        task.History = Line(task.History, r.Status + (note.Length > 0 ? " · " + Limit(note, 500) : ""));
        await _db.SaveChangesAsync();
        return ToDto(task);
    }

    private static string Limit(string? value, int max)
    {
        var v = (value ?? "").Trim();
        return v.Length > max ? v[..max] : v;
    }

    private static string Line(string? existing, string entry)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd} · {entry}";
        return string.IsNullOrEmpty(existing) ? line : existing + "\n" + line;
    }

    private static WorkTaskDto ToDto(WorkTask t) => new()
    {
        Id = t.Id, TaskNumber = t.TaskNumber, Title = t.Title, EmployeeId = t.EmployeeId, EmployeeName = t.EmployeeName, Floor = t.Floor,
        DueDate = t.DueDate, Priority = t.Priority, Status = t.Status, Note = t.Note, CreatedAtUtc = t.CreatedAtUtc,
        History = (t.History ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries).ToList(),
    };
}
