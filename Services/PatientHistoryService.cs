using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using HMS.Application.Common;
using HMS.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HMS.Application.Services;

public class PatientFieldChangeDto
{
    public string Field { get; set; } = "";
    public string From { get; set; } = "";
    public string To { get; set; } = "";
}

public class PatientHistoryEntryDto
{
    public DateTime AtUtc { get; set; }
    public string By { get; set; } = "";
    public string Action { get; set; } = "";
    public List<PatientFieldChangeDto> Changes { get; set; } = new();
}

public class PatientHistoryDto
{
    public DateTime RegisteredAtUtc { get; set; }
    public string RegisteredBy { get; set; } = "";
    public List<PatientHistoryEntryDto> Entries { get; set; } = new();
}

public class PatientHistoryService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _user;

    private readonly IDoctorAccess _doctors;

    public PatientHistoryService(IAppDbContext db, ICurrentUserService user, IDoctorAccess? doctors = null)
    {
        _db = db;
        _user = user;
        _doctors = doctors ?? NoDoctorAccess.Instance;
    }

    private sealed record Details(string? by, List<PatientFieldChangeDto>? changes);

    public async Task<PatientHistoryDto> Get(Guid patientId)
    {
        var hospitalId = _user.HospitalId ?? throw AppException.Forbidden("A hospital account is required.");
        await _doctors.EnsurePatientAsync(patientId);
        var patient = await _db.Patients.AsNoTracking().Where(p => p.Id == patientId)
            .Select(p => new { p.Id, p.CreatedAtUtc, p.CreatedBy }).FirstOrDefaultAsync()
            ?? throw AppException.NotFound("Patient not found.");
        var id = patientId.ToString();
        var events = await _db.AuditEvents.AsNoTracking()
            .Where(e => e.HospitalId == hospitalId && e.EntityType == "Patient" && e.EntityId == id && (e.Action == "patient.created" || e.Action == "patient.updated"))
            .OrderByDescending(e => e.OccurredAtUtc).Take(500).ToListAsync();

        var ids = events.Where(e => e.ActorUserId != null).Select(e => e.ActorUserId!.Value).ToList();
        if (Guid.TryParse(patient.CreatedBy, out var creatorId)) ids.Add(creatorId);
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
                Action = e.Action == "patient.created" ? "Registered" : "Updated",
                Changes = d?.changes ?? new List<PatientFieldChangeDto>(),
            };
        }).ToList();

        return new PatientHistoryDto
        {
            RegisteredAtUtc = patient.CreatedAtUtc,
            RegisteredBy = Guid.TryParse(patient.CreatedBy, out var cid) ? NameOf(cid, null) : NameOf(null, patient.CreatedBy),
            Entries = entries,
        };
    }
}
