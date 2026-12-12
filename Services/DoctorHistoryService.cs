using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using HMS.Application.Common;
using HMS.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HMS.Application.Services;

public class DoctorHistoryService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _user;

    public DoctorHistoryService(IAppDbContext db, ICurrentUserService user)
    {
        _db = db;
        _user = user;
    }

    private sealed record Details(string? by, List<PatientFieldChangeDto>? changes);

    public async Task<PatientHistoryDto> Get(Guid doctorId)
    {
        var hospitalId = _user.HospitalId ?? throw AppException.Forbidden("A hospital account is required.");
        var doctor = await _db.Doctors.AsNoTracking().Where(d => d.Id == doctorId)
            .Select(d => new { d.Id, d.CreatedAtUtc }).FirstOrDefaultAsync()
            ?? throw AppException.NotFound("Doctor not found.");
        var id = doctorId.ToString();
        var events = await _db.AuditEvents.AsNoTracking()
            .Where(e => e.HospitalId == hospitalId && e.EntityType == "Doctor" && e.EntityId == id && (e.Action == "doctor.created" || e.Action == "doctor.updated"))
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
            return new PatientHistoryEntryDto
            {
                AtUtc = e.OccurredAtUtc,
                By = NameOf(e.ActorUserId, d?.by),
                Action = e.Action == "doctor.created" ? "Added" : "Updated",
                Changes = d?.changes ?? new List<PatientFieldChangeDto>(),
            };
        }).ToList();

        var created = events.FirstOrDefault(e => e.Action == "doctor.created");
        return new PatientHistoryDto
        {
            RegisteredAtUtc = doctor.CreatedAtUtc,
            RegisteredBy = created == null ? "System" : NameOf(created.ActorUserId, null),
            Entries = entries,
        };
    }
}
