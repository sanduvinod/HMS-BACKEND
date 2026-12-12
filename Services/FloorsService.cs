using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HMS.Application.Common;
using HMS.Application.Common.Interfaces;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HMS.Application.Services;

public class FloorDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; }
    public bool ServesOutpatients { get; set; }
    public FloorDutyDto? CurrentDuty { get; set; }
}

public class FloorDutyDto
{
    public Guid Id { get; set; }
    public Guid FloorId { get; set; }
    public string FloorName { get; set; } = "";
    public Guid NurseEmployeeId { get; set; }
    public string NurseName { get; set; } = "";
    public DateTime StartedAtUtc { get; set; }
    public string? StartedByName { get; set; }
    public string? ReceivedNotes { get; set; }
    public DateTime? EndedAtUtc { get; set; }
    public string? EndedByName { get; set; }
    public string? HandoverNotes { get; set; }
    public string? PendingTasks { get; set; }
    public string? HandedOverToName { get; set; }
}

public class NurseOptionDto
{
    public Guid EmployeeId { get; set; }
    public string Name { get; set; } = "";
    public string Designation { get; set; } = "";
    public string? OnDutyFloor { get; set; }
}

public class SaveFloorRequest
{
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public bool ServesOutpatients { get; set; }
}

public class StartDutyRequest
{
    public Guid NurseEmployeeId { get; set; }
    public string? Notes { get; set; }
}

public class HandoverRequest
{
    public Guid? ToNurseEmployeeId { get; set; }
    public string? HandoverNotes { get; set; }
    public string? PendingTasks { get; set; }
}

public class FloorsService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _user;

    public FloorsService(IAppDbContext db, ICurrentUserService user)
    {
        _db = db;
        _user = user;
    }

    private Guid HospitalId => _user.HospitalId ?? throw AppException.Forbidden("A hospital account is required.");
    private string Actor => string.IsNullOrWhiteSpace(_user.Username) ? "system" : _user.Username!;

    private static FloorDutyDto ToDto(FloorDuty d) => new()
    {
        Id = d.Id, FloorId = d.FloorId, FloorName = d.FloorName, NurseEmployeeId = d.NurseEmployeeId, NurseName = d.NurseName,
        StartedAtUtc = d.StartedAtUtc, StartedByName = d.StartedByName, ReceivedNotes = d.ReceivedNotes, EndedAtUtc = d.EndedAtUtc,
        EndedByName = d.EndedByName, HandoverNotes = d.HandoverNotes, PendingTasks = d.PendingTasks, HandedOverToName = d.HandedOverToName,
    };

    private static string? Clean(string? v, int max) => string.IsNullOrWhiteSpace(v) ? null : (v.Trim().Length > max ? v.Trim()[..max] : v.Trim());

    public async Task<List<FloorDto>> ListFloors()
    {
        var floors = await _db.Floors.OrderBy(f => f.SortOrder).ThenBy(f => f.Name).ToListAsync();
        var open = await _db.FloorDuties.Where(d => d.EndedAtUtc == null).ToListAsync();
        return floors.Select(f => new FloorDto
        {
            Id = f.Id, Name = f.Name, Description = f.Description, SortOrder = f.SortOrder, IsActive = f.IsActive, ServesOutpatients = f.ServesOutpatients,
            CurrentDuty = open.Where(d => d.FloorId == f.Id).Select(ToDto).FirstOrDefault(),
        }).ToList();
    }

    public async Task<FloorDto> SaveFloor(Guid? id, SaveFloorRequest r)
    {
        var name = (r.Name ?? "").Trim();
        if (name.Length < 1 || name.Length > 100) throw AppException.Invalid("Enter a floor name (up to 100 characters).");
        var lower = name.ToLower();
        if (await _db.Floors.AnyAsync(f => f.Id != id && f.Name.ToLower() == lower))
            throw AppException.Conflict("FLOOR_EXISTS", "A floor with this name already exists.");
        Floor floor;
        if (id.HasValue)
        {
            floor = await _db.Floors.FirstOrDefaultAsync(f => f.Id == id) ?? throw AppException.NotFound("Floor not found.");
            if (!r.IsActive && floor.IsActive && await _db.FloorDuties.AnyAsync(d => d.FloorId == floor.Id && d.EndedAtUtc == null))
                throw AppException.Invalid("End or hand over the current nurse's duty before deactivating this floor.");
        }
        else
        {
            floor = new Floor { Id = Guid.NewGuid(), HospitalId = HospitalId };
            _db.Floors.Add(floor);
        }
        floor.Name = name;
        floor.Description = Clean(r.Description, 500);
        floor.SortOrder = r.SortOrder;
        floor.IsActive = r.IsActive;
        floor.ServesOutpatients = r.ServesOutpatients;
        await _db.SaveChangesAsync();
        return (await ListFloors()).Single(f => f.Id == floor.Id);
    }

    public async Task<List<NurseOptionDto>> ListNurses()
    {
        var staff = await _db.Employees
            .Where(e => e.IsActive && (e.Department.ToLower() == "nursing" || e.Designation.ToLower().Contains("nurse")))
            .OrderBy(e => e.FirstName).ThenBy(e => e.LastName)
            .Select(e => new { e.Id, e.FirstName, e.LastName, e.Designation }).ToListAsync();
        var onDuty = await _db.FloorDuties.Where(d => d.EndedAtUtc == null).Select(d => new { d.NurseEmployeeId, d.FloorName }).ToListAsync();
        return staff.Select(e => new NurseOptionDto
        {
            EmployeeId = e.Id, Name = $"{e.FirstName} {e.LastName}".Trim(), Designation = e.Designation,
            OnDutyFloor = onDuty.FirstOrDefault(d => d.NurseEmployeeId == e.Id)?.FloorName,
        }).ToList();
    }

    private async Task<Employee> Nurse(Guid employeeId)
    {
        var e = await _db.Employees.FirstOrDefaultAsync(x => x.Id == employeeId && x.IsActive)
            ?? throw AppException.NotFound("Nurse not found or inactive.");
        if (!string.Equals(e.Department, "Nursing", StringComparison.OrdinalIgnoreCase) && !e.Designation.Contains("nurse", StringComparison.OrdinalIgnoreCase))
            throw AppException.Invalid("Only nursing staff can take a floor.");
        return e;
    }

    private async Task<Floor> ActiveFloor(Guid floorId) =>
        await _db.Floors.FirstOrDefaultAsync(f => f.Id == floorId && f.IsActive) ?? throw AppException.NotFound("Floor not found or inactive.");

    public async Task<FloorDutyDto> StartDuty(Guid floorId, StartDutyRequest r)
    {
        var floor = await ActiveFloor(floorId);
        if (await _db.FloorDuties.AnyAsync(d => d.FloorId == floorId && d.EndedAtUtc == null))
            throw AppException.Conflict("FLOOR_TAKEN", "This floor already has a nurse on duty. Use Hand over instead.");
        var nurse = await Nurse(r.NurseEmployeeId);
        var duty = new FloorDuty
        {
            Id = Guid.NewGuid(), HospitalId = HospitalId, FloorId = floor.Id, FloorName = floor.Name, NurseEmployeeId = nurse.Id,
            NurseName = $"{nurse.FirstName} {nurse.LastName}".Trim(), StartedAtUtc = DateTime.UtcNow, StartedByName = Actor,
            ReceivedNotes = Clean(r.Notes, 2000),
        };
        _db.FloorDuties.Add(duty);
        await _db.SaveChangesAsync();
        return ToDto(duty);
    }

    public async Task<FloorDutyDto?> Handover(Guid floorId, HandoverRequest r)
    {
        var floor = await _db.Floors.FirstOrDefaultAsync(f => f.Id == floorId) ?? throw AppException.NotFound("Floor not found.");
        var current = await _db.FloorDuties.FirstOrDefaultAsync(d => d.FloorId == floorId && d.EndedAtUtc == null)
            ?? throw AppException.Invalid("Nobody is on duty for this floor.");
        var notes = Clean(r.HandoverNotes, 2000);
        var pending = Clean(r.PendingTasks, 2000);
        if (r.ToNurseEmployeeId.HasValue && notes == null)
            throw AppException.Invalid("Write handover notes for the incoming nurse.");
        if (r.ToNurseEmployeeId == current.NurseEmployeeId)
            throw AppException.Invalid("Choose a different nurse to hand over to.");

        var now = DateTime.UtcNow;
        current.EndedAtUtc = now;
        current.EndedByName = Actor;
        current.HandoverNotes = notes;
        current.PendingTasks = pending;

        FloorDuty? next = null;
        if (r.ToNurseEmployeeId.HasValue)
        {
            var nurse = await Nurse(r.ToNurseEmployeeId.Value);
            next = new FloorDuty
            {
                Id = Guid.NewGuid(), HospitalId = HospitalId, FloorId = floor.Id, FloorName = floor.Name, NurseEmployeeId = nurse.Id,
                NurseName = $"{nurse.FirstName} {nurse.LastName}".Trim(), StartedAtUtc = now, StartedByName = Actor,
                ReceivedNotes = string.Join("\n", new[] { notes, pending == null ? null : "Pending: " + pending }.Where(s => s != null)),
            };
            current.HandedOverToDutyId = next.Id;
            current.HandedOverToName = next.NurseName;
        }
        await _db.SaveChangesAsync();
        if (next != null)
        {
            _db.FloorDuties.Add(next);
            await _db.SaveChangesAsync();
        }
        return next == null ? null : ToDto(next);
    }

    public async Task<List<FloorDutyDto>> History(Guid? floorId, int take)
    {
        var q = _db.FloorDuties.AsQueryable();
        if (floorId.HasValue) q = q.Where(d => d.FloorId == floorId);
        var rows = await q.OrderByDescending(d => d.StartedAtUtc).Take(Math.Clamp(take, 1, 500)).ToListAsync();
        return rows.Select(ToDto).ToList();
    }
}
