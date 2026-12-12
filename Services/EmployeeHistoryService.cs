using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using HMS.Application.Common;
using HMS.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HMS.Application.Services;

public class EmployeeHistoryService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _user;

    public EmployeeHistoryService(IAppDbContext db, ICurrentUserService user)
    {
        _db = db;
        _user = user;
    }

    private sealed record Details(string? by, string? reason, List<PatientFieldChangeDto>? changes);

    private static readonly string[] Actions = { "employee.created", "employee.updated", "employee.activated", "employee.deactivated" };

    public async Task<PatientHistoryDto> Get(Guid employeeId)
    {
        var hospitalId = _user.HospitalId ?? throw AppException.Forbidden("A hospital account is required.");
        var employee = await _db.Employees.AsNoTracking().Where(e => e.Id == employeeId)
            .Select(e => new { e.Id, e.CreatedAtUtc }).FirstOrDefaultAsync()
            ?? throw AppException.NotFound("Employee not found.");
        var id = employeeId.ToString();
        var events = await _db.AuditEvents.AsNoTracking()
            .Where(e => e.HospitalId == hospitalId && e.EntityType == "Employee" && e.EntityId == id && Actions.Contains(e.Action))
            .OrderByDescending(e => e.OccurredAtUtc).Take(500).ToListAsync();

        var ids = events.Where(e => e.ActorUserId != null).Select(e => e.ActorUserId!.Value).Distinct().ToList();
        var names = await _db.Users.IgnoreQueryFilters().AsNoTracking().Where(u => ids.Contains(u.Id))
            .Select(u => new { u.Id, Name = string.IsNullOrEmpty(u.FullName) ? u.Username : u.FullName + " (" + u.Username + ")" })
            .ToDictionaryAsync(u => u.Id, u => u.Name);
        string NameOf(Guid? userId, string? fallback) =>
            userId != null && names.TryGetValue(userId.Value, out var n) ? n : (string.IsNullOrWhiteSpace(fallback) ? "System" : fallback!);

        var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var entries = events.Select(e =>
        {
            Details? d = null;
            try { d = e.DetailsJson == null ? null : JsonSerializer.Deserialize<Details>(e.DetailsJson, opts); } catch { }
            var changes = d?.changes ?? new List<PatientFieldChangeDto>();
            var action = e.Action switch { "employee.created" => "Added", "employee.updated" => "Updated", "employee.activated" => "Activated", _ => "Deactivated" };
            if (e.Action is "employee.activated" or "employee.deactivated")
            {
                changes = new List<PatientFieldChangeDto>
                {
                    new() { Field = "Status", From = e.Action == "employee.activated" ? "Inactive" : "Active", To = e.Action == "employee.activated" ? "Active" : "Inactive" },
                };
                if (!string.IsNullOrWhiteSpace(d?.reason)) changes.Add(new() { Field = "Reason", From = "—", To = d!.reason!.Trim() });
            }
            return new PatientHistoryEntryDto { AtUtc = e.OccurredAtUtc, By = NameOf(e.ActorUserId, d?.by), Action = action, Changes = changes };
        }).ToList();

        var created = events.FirstOrDefault(e => e.Action == "employee.created");
        return new PatientHistoryDto
        {
            RegisteredAtUtc = employee.CreatedAtUtc,
            RegisteredBy = created == null ? "System" : NameOf(created.ActorUserId, null),
            Entries = entries,
        };
    }
}
