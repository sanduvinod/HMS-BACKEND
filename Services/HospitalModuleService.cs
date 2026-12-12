using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HMS.Application.Common;
using HMS.Application.Common.Interfaces;
using HMS.Application.Security;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HMS.Application.Services;

public sealed class ModuleInfoDto
{
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Section { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}

public sealed class ModuleHospitalDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public List<string> Released { get; set; } = new();
}

public sealed class ModuleOverviewDto
{
    public List<ModuleInfoDto> Modules { get; set; } = new();
    public List<ModuleHospitalDto> Hospitals { get; set; } = new();
}

public sealed class ReleaseModulesRequest
{
    public List<Guid> HospitalIds { get; set; } = new();
    public List<string> ModuleKeys { get; set; } = new();
    public bool Enable { get; set; } = true;
}

public sealed class HospitalModuleService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _user;
    private readonly IAuditLog _audit;
    private readonly IAccessChangeNotifier _changed;

    public HospitalModuleService(IAppDbContext db, ICurrentUserService user, IAuditLog audit, IAccessChangeNotifier changed)
    {
        _db = db; _user = user; _audit = audit; _changed = changed;
    }

    public static ModuleInfoDto Info(ModuleDefinition m) => new() { Key = m.Key, Name = m.Name, Section = m.Section, Description = m.Description };

    public async Task<ModuleOverviewDto> OverviewAsync(CancellationToken ct = default)
    {
        var hospitals = await _db.Hospitals.IgnoreQueryFilters().AsNoTracking().Where(h => !h.IsDeleted)
            .OrderBy(h => h.Name).Select(h => new ModuleHospitalDto { Id = h.Id, Code = h.Code, Name = h.Name, IsActive = h.IsActive }).ToListAsync(ct);
        var released = await _db.HospitalModules.AsNoTracking().Where(m => m.IsEnabled).Select(m => new { m.HospitalId, m.ModuleKey }).ToListAsync(ct);
        var byHospital = released.GroupBy(r => r.HospitalId).ToDictionary(g => g.Key, g => g.Select(x => x.ModuleKey).ToHashSet());
        foreach (var h in hospitals)
            h.Released = ModuleCatalog.Keys.Where(k => byHospital.TryGetValue(h.Id, out var set) && set.Contains(k)).ToList();
        return new ModuleOverviewDto { Modules = ModuleCatalog.All.Select(Info).ToList(), Hospitals = hospitals };
    }

    public async Task<ModuleOverviewDto> ReleaseAsync(ReleaseModulesRequest request, CancellationToken ct = default)
    {
        var hospitalIds = (request.HospitalIds ?? new()).Distinct().ToList();
        var keys = (request.ModuleKeys ?? new()).Select(k => (k ?? string.Empty).Trim()).Distinct(StringComparer.Ordinal).ToList();
        if (hospitalIds.Count == 0) throw AppException.Invalid("Select at least one hospital.");
        if (keys.Count == 0) throw AppException.Invalid("Select at least one module.");
        var unknown = keys.Where(k => !ModuleCatalog.Exists(k)).ToList();
        if (unknown.Count > 0) throw AppException.Invalid($"Unknown module(s): {string.Join(", ", unknown)}.");

        var found = await _db.Hospitals.IgnoreQueryFilters().Where(h => hospitalIds.Contains(h.Id) && !h.IsDeleted).Select(h => h.Id).ToListAsync(ct);
        if (found.Count != hospitalIds.Count) throw AppException.NotFound("One or more hospitals were not found.");

        var now = DateTime.UtcNow;
        var actor = _user.Username ?? "platform";
        var existing = await _db.HospitalModules.Where(m => hospitalIds.Contains(m.HospitalId) && keys.Contains(m.ModuleKey)).ToListAsync(ct);
        foreach (var hospitalId in hospitalIds)
        {
            var changed = new List<string>();
            foreach (var key in keys)
            {
                var row = existing.FirstOrDefault(r => r.HospitalId == hospitalId && r.ModuleKey == key);
                if (row == null)
                {
                    if (!request.Enable) continue;
                    _db.HospitalModules.Add(new HospitalModule { HospitalId = hospitalId, ModuleKey = key, IsEnabled = true, ChangedAtUtc = now, ChangedBy = actor });
                    changed.Add(key);
                }
                else if (row.IsEnabled != request.Enable)
                {
                    row.IsEnabled = request.Enable; row.ChangedAtUtc = now; row.ChangedBy = actor;
                    changed.Add(key);
                }
            }
            if (changed.Count > 0)
                _audit.Record(request.Enable ? "modules.released" : "modules.withdrawn", nameof(HospitalModule), hospitalId.ToString(),
                    new { modules = changed }, hospitalId);
        }
        await _db.SaveChangesAsync(ct);
        foreach (var hospitalId in hospitalIds) _changed.AccessChanged(hospitalId);
        return await OverviewAsync(ct);
    }

    public async Task ReleaseAllAsync(Guid hospitalId, CancellationToken ct = default)
    {
        var have = await _db.HospitalModules.Where(m => m.HospitalId == hospitalId).ToListAsync(ct);
        foreach (var key in ModuleCatalog.Keys)
        {
            var row = have.FirstOrDefault(r => r.ModuleKey == key);
            if (row == null) _db.HospitalModules.Add(new HospitalModule { HospitalId = hospitalId, ModuleKey = key, IsEnabled = true, ChangedBy = "system" });
            else if (!row.IsEnabled) { row.IsEnabled = true; row.ChangedAtUtc = DateTime.UtcNow; row.ChangedBy = "system"; }
        }
        await _db.SaveChangesAsync(ct);
    }
}
