using HMS.Application.Common.Interfaces;
using HMS.Application.Common;
using HMS.Application.DTOs;
using HMS.Application.Security;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System;

namespace HMS.Application.Services;

public class BedsService
{
    private readonly IAppDbContext _context;
    private readonly ICurrentUserService _currentUserService;
    private readonly INumberSequence _numbers;
    private readonly IAuditLog _audit;
    private readonly IDoctorAccess _doctors;

    public BedsService(IAppDbContext context, ICurrentUserService currentUserService, INumberSequence numbers, IAuditLog audit, IDoctorAccess? doctors = null)
    {
        _doctors = doctors ?? NoDoctorAccess.Instance;
        _context = context;
        _currentUserService = currentUserService;
        _numbers = numbers;
        _audit = audit;
    }

    public static readonly string[] HistoryActions = { "bed.created", "bed.status_changed", "bed.occupied", "bed.released", "bed.transferred_in", "bed.transferred_out", "bed.cleaned" };

    // A doctor sees that a bed is occupied, but who is in it only for their own patients.
    private async Task HidePatients(List<BedDto> beds)
    {
        var mine = await _doctors.AssignedPatientIdsAsync();
        if (mine == null) return;
        var ids = beds.Where(b => b.CurrentPatientId.HasValue).Select(b => b.CurrentPatientId!.Value).Distinct().ToList();
        var allowed = (await mine.Where(id => ids.Contains(id)).ToListAsync()).ToHashSet();
        foreach (var b in beds.Where(b => b.CurrentPatientId.HasValue && !allowed.Contains(b.CurrentPatientId.Value)))
        {
            b.CurrentPatientId = null; b.CurrentPatientName = null; b.CurrentAdmissionId = null; b.CurrentAdmissionNumber = null;
        }
    }

    public async Task<BedPageDto> GetBedPage(BedListQuery q)
    {
        var hospitalId = _currentUserService.HospitalId;
        var page = Math.Max(q.Page, 1);
        var pageSize = Math.Clamp(q.PageSize, 1, 100);

        var all = _context.Beds.AsNoTracking().AsQueryable();
        if (hospitalId.HasValue && hospitalId != Guid.Empty) all = all.Where(b => b.HospitalId == hospitalId.Value);

        var counts = await all.GroupBy(b => b.Status).Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync();
        var statusCounts = new Dictionary<string, int>
        {
            ["Available"] = counts.Where(c => c.Status == "Available").Sum(c => c.Count),
            ["Occupied"] = counts.Where(c => c.Status == "Occupied").Sum(c => c.Count),
            ["Cleaning required"] = counts.Where(c => c.Status == "Cleaning required").Sum(c => c.Count),
            ["Out of service"] = counts.Where(c => c.Status == "Out of service").Sum(c => c.Count),
        };

        var filtered = all;
        var restricted = await _doctors.RestrictedDoctorIdAsync() != null;
        var term = q.Search?.Trim().ToLower();
        if (!string.IsNullOrEmpty(term))
            filtered = filtered.Where(b => b.BedNumber.ToLower().Contains(term) || b.Ward.Name.ToLower().Contains(term)
                || (b.RoomNumber != null && b.RoomNumber.ToLower().Contains(term))
                || (!restricted && b.CurrentPatient != null && b.CurrentPatient.FullName.ToLower().Contains(term)));
        if (q.WardId.HasValue && q.WardId != Guid.Empty) filtered = filtered.Where(b => b.WardId == q.WardId.Value);
        if (!string.IsNullOrWhiteSpace(q.Status)) { var status = q.Status.Trim().ToLower(); filtered = filtered.Where(b => b.Status.ToLower() == status); }
        var totalCount = await filtered.CountAsync();

        var desc = !string.Equals(q.SortOrder, "asc", StringComparison.OrdinalIgnoreCase);
        IOrderedQueryable<Bed> ordered = (q.SortBy?.ToLowerInvariant()) switch
        {
            "bed" => desc ? filtered.OrderByDescending(b => b.BedNumber) : filtered.OrderBy(b => b.BedNumber),
            "ward" => desc ? filtered.OrderByDescending(b => b.Ward.Name) : filtered.OrderBy(b => b.Ward.Name),
            "rate" => desc ? filtered.OrderByDescending(b => b.DailyRate) : filtered.OrderBy(b => b.DailyRate),
            "status" => desc ? filtered.OrderByDescending(b => b.Status) : filtered.OrderBy(b => b.Status),
            _ => desc ? filtered.OrderByDescending(b => b.CreatedAtUtc) : filtered.OrderBy(b => b.CreatedAtUtc),
        };
        var items = await ordered.ThenBy(b => b.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(b => new BedDto
            {
                Id = b.Id, HospitalId = b.HospitalId, WardId = b.WardId, RoomId = b.RoomId, WardName = b.Ward.Name, BedNumber = b.BedNumber,
                RoomNumber = b.RoomNumber, DailyRate = b.DailyRate, CleaningCharge = b.CleaningCharge, Status = b.Status,
                CurrentPatientId = b.CurrentPatientId, CurrentPatientName = b.CurrentPatient != null ? b.CurrentPatient.FullName : null,
                CurrentCleaningCycle = b.CurrentCleaningCycle, CreatedAtUtc = b.CreatedAtUtc,
                CurrentAdmissionId = _context.Admissions.Where(a => a.BedId == b.Id && a.Status == "Admitted").Select(a => (Guid?)a.Id).FirstOrDefault(),
                CurrentAdmissionNumber = _context.Admissions.Where(a => a.BedId == b.Id && a.Status == "Admitted").Select(a => a.AdmissionNumber).FirstOrDefault(),
            }).ToListAsync();

        await HidePatients(items);
        return new BedPageDto { Items = items, TotalCount = totalCount, TotalAll = counts.Sum(c => c.Count), StatusCounts = statusCounts, Page = page, PageSize = pageSize };
    }

    private sealed record HistoryDetails(string? by, string? Bed, string? Ward, decimal? Rate, string? From, string? To, string? Patient, string? Admission, string? Other, string? Reason);

    public async Task<PatientHistoryDto> GetHistory(Guid bedId)
    {
        var hospitalId = _currentUserService.HospitalId ?? throw AppException.Forbidden("A hospital account is required.");
        var bed = await _context.Beds.AsNoTracking().Where(b => b.Id == bedId && b.HospitalId == hospitalId)
            .Select(b => new { b.Id, b.CreatedAtUtc }).FirstOrDefaultAsync() ?? throw AppException.NotFound("Bed not found.");
        var id = bedId.ToString();
        var events = await _context.AuditEvents.AsNoTracking()
            .Where(e => e.HospitalId == hospitalId && e.EntityType == "Bed" && e.EntityId == id && HistoryActions.Contains(e.Action))
            .OrderByDescending(e => e.OccurredAtUtc).Take(500).ToListAsync();

        var userIds = events.Where(e => e.ActorUserId != null).Select(e => e.ActorUserId!.Value).Distinct().ToList();
        var names = await _context.Users.IgnoreQueryFilters().AsNoTracking().Where(u => userIds.Contains(u.Id))
            .Select(u => new { u.Id, Name = string.IsNullOrEmpty(u.FullName) ? u.Username : u.FullName + " (" + u.Username + ")" })
            .ToDictionaryAsync(u => u.Id, u => u.Name);
        string NameOf(Guid? userId, string? fallback) =>
            userId != null && names.TryGetValue(userId.Value, out var n) ? n : (string.IsNullOrWhiteSpace(fallback) ? "System" : fallback!);

        var opts = new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var entries = events.Select(e =>
        {
            HistoryDetails? d = null;
            try { d = e.DetailsJson == null ? null : System.Text.Json.JsonSerializer.Deserialize<HistoryDetails>(e.DetailsJson, opts); } catch { }
            var changes = new List<PatientFieldChangeDto>();
            string action;
            switch (e.Action)
            {
                case "bed.created":
                    action = "Bed created";
                    changes.Add(new() { Field = "Ward", From = "—", To = d?.Ward ?? "" });
                    changes.Add(new() { Field = "Daily rate", From = "—", To = "₹" + (d?.Rate ?? 0).ToString("0.00") });
                    break;
                case "bed.status_changed":
                    action = "Status changed";
                    changes.Add(new() { Field = "Status", From = d?.From ?? "—", To = d?.To ?? "" });
                    break;
                case "bed.occupied":
                    action = "Patient admitted";
                    changes.Add(new() { Field = "Patient", From = "—", To = (d?.Patient ?? "") + (string.IsNullOrEmpty(d?.Admission) ? "" : " · " + d!.Admission) });
                    changes.Add(new() { Field = "Status", From = d?.From ?? "Available", To = "Occupied" });
                    break;
                case "bed.released":
                    action = "Patient discharged";
                    changes.Add(new() { Field = "Patient", From = (d?.Patient ?? "") + (string.IsNullOrEmpty(d?.Admission) ? "" : " · " + d!.Admission), To = "—" });
                    changes.Add(new() { Field = "Status", From = "Occupied", To = "Cleaning required" });
                    break;
                case "bed.transferred_in":
                    action = "Patient transferred in";
                    changes.Add(new() { Field = "Patient", From = "From bed " + (d?.Other ?? "?"), To = (d?.Patient ?? "") + (string.IsNullOrEmpty(d?.Admission) ? "" : " · " + d!.Admission) });
                    changes.Add(new() { Field = "Status", From = "Available", To = "Occupied" });
                    break;
                case "bed.transferred_out":
                    action = "Patient transferred out";
                    changes.Add(new() { Field = "Patient", From = (d?.Patient ?? "") + (string.IsNullOrEmpty(d?.Admission) ? "" : " · " + d!.Admission), To = "To bed " + (d?.Other ?? "?") });
                    changes.Add(new() { Field = "Status", From = "Occupied", To = "Cleaning required" });
                    break;
                default:
                    action = "Cleaning approved";
                    changes.Add(new() { Field = "Status", From = "Cleaning required", To = "Available" });
                    break;
            }
            return new PatientHistoryEntryDto { AtUtc = e.OccurredAtUtc, By = NameOf(e.ActorUserId, d?.by), Action = action, Changes = changes };
        }).ToList();

        var created = events.FirstOrDefault(e => e.Action == "bed.created");
        return new PatientHistoryDto
        {
            RegisteredAtUtc = bed.CreatedAtUtc,
            RegisteredBy = created == null ? "System" : NameOf(created.ActorUserId, null),
            Entries = entries,
        };
    }

    public async Task<List<WardDto>> GetWards()
    {
        var targetHospitalId = _currentUserService.HospitalId;
        var query = _context.Wards
            .Include(w => w.Beds)
            .AsQueryable();

        if (targetHospitalId.HasValue && targetHospitalId != Guid.Empty)
        {
            query = query.Where(w => w.HospitalId == targetHospitalId.Value);
        }

        var wards = await query
            .OrderByDescending(w => w.CreatedAtUtc).ThenByDescending(w => w.WardCode)
            .Select(w => new WardDto
            {
                Id = w.Id,
                HospitalId = w.HospitalId,
                WardCode = w.WardCode,
                Name = w.Name,
                Floor = w.Floor,
                GenderType = w.GenderType,
                IsActive = w.IsActive,
                TotalBeds = w.Beds.Count,
                AvailableBeds = w.Beds.Count(b => b.Status == "Available")
            })
            .ToListAsync();

        return wards;
    }

    public async Task<WardDto> CreateWard(CreateWardRequest request)
    {
        if (_currentUserService.HospitalId == null)
            throw AppException.Http(400, new { message = "Hospital context is required." });

        var hospitalId = _currentUserService.HospitalId.Value;

        if (string.IsNullOrWhiteSpace(request.Name))
            throw AppException.Http(400, new { message = "Ward name is required." });

        string wardCode = request.WardCode?.Trim().ToUpper() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(wardCode))
        {
            wardCode = await _numbers.NextFreeCodeAsync(hospitalId, "ward", n => $"WRD-{n:D3}",
                c => _context.Wards.AnyAsync(w => w.HospitalId == hospitalId && w.WardCode == c));
        }

        var codeExists = await _context.Wards.AnyAsync(w => w.HospitalId == hospitalId && w.WardCode == wardCode);
        if (codeExists)
            throw AppException.Http(409, new { message = $"Ward code '{wardCode}' already exists." });

        var ward = new Ward
        {
            Id = Guid.NewGuid(),
            HospitalId = hospitalId,
            WardCode = wardCode,
            Name = request.Name.Trim(),
            Floor = !string.IsNullOrWhiteSpace(request.Floor) ? request.Floor.Trim() : "Ground",
            GenderType = !string.IsNullOrWhiteSpace(request.GenderType) ? request.GenderType.Trim() : "Unisex",
            IsActive = true
        };

        _context.Wards.Add(ward);
        await _context.SaveChangesAsync();

        return new WardDto
        {
            Id = ward.Id,
            HospitalId = ward.HospitalId,
            WardCode = ward.WardCode,
            Name = ward.Name,
            Floor = ward.Floor,
            GenderType = ward.GenderType,
            IsActive = ward.IsActive,
            TotalBeds = 0,
            AvailableBeds = 0
        };
    }

    public async Task<List<BedDto>> GetBeds(Guid? wardId = null)
    {
        var targetHospitalId = _currentUserService.HospitalId;
        var query = _context.Beds
            .Include(b => b.Ward)
            .Include(b => b.CurrentPatient)
            .AsQueryable();

        if (targetHospitalId.HasValue && targetHospitalId != Guid.Empty)
        {
            query = query.Where(b => b.HospitalId == targetHospitalId.Value);
        }

        if (wardId.HasValue && wardId != Guid.Empty)
        {
            query = query.Where(b => b.WardId == wardId.Value);
        }

        var beds = await query
            .OrderByDescending(b => b.CreatedAtUtc).ThenByDescending(b => b.BedNumber)
            .Select(b => new BedDto
            {
                Id = b.Id,
                HospitalId = b.HospitalId,
                WardId = b.WardId,
                WardName = b.Ward.Name,
                BedNumber = b.BedNumber,
                RoomNumber = b.RoomNumber,
                DailyRate = b.DailyRate,
                CleaningCharge = b.CleaningCharge,
                Status = b.Status,
                CurrentPatientId = b.CurrentPatientId,
                CurrentPatientName = b.CurrentPatient != null ? b.CurrentPatient.FullName : null,
                CurrentCleaningCycle = b.CurrentCleaningCycle
            })
            .ToListAsync();

        await HidePatients(beds);
        return beds;
    }

    public async Task<BedDto> CreateBed(CreateBedRequest request)
    {
        if (_currentUserService.HospitalId == null)
            throw AppException.Http(400, new { message = "Hospital context is required." });

        var hospitalId = _currentUserService.HospitalId.Value;

        if (string.IsNullOrWhiteSpace(request.BedNumber))
            throw AppException.Http(400, new { message = "Bed number is required." });

        var ward = await _context.Wards.FirstOrDefaultAsync(w => w.Id == request.WardId && w.HospitalId == hospitalId);
        if (ward == null)
            throw AppException.Http(400, new { message = "Selected ward does not exist." });

        string bedNumber = request.BedNumber.Trim().ToUpper();
        var exists = await _context.Beds.AnyAsync(b => b.HospitalId == hospitalId && b.BedNumber == bedNumber);
        if (exists)
            throw AppException.Http(409, new { message = $"Bed number '{bedNumber}' already exists in this hospital." });

        Guid? roomId = request.RoomId;
        Room? matchedRoom = null;
        if (!roomId.HasValue && !string.IsNullOrWhiteSpace(request.RoomNumber))
        {
            matchedRoom = await _context.Rooms.FirstOrDefaultAsync(r => r.HospitalId == hospitalId && r.RoomNumber == request.RoomNumber.Trim());
            if (matchedRoom != null) roomId = matchedRoom.Id;
        }
        else if (roomId.HasValue)
        {
            matchedRoom = await _context.Rooms.FirstOrDefaultAsync(r => r.HospitalId == hospitalId && r.Id == roomId.Value);
        }

        var dailyRate = request.DailyRate > 0 ? request.DailyRate : (matchedRoom?.DailyRate ?? 0m);

        var bed = new Bed
        {
            Id = Guid.NewGuid(),
            HospitalId = hospitalId,
            WardId = ward.Id,
            RoomId = roomId,
            BedNumber = bedNumber,
            RoomNumber = request.RoomNumber?.Trim(),
            DailyRate = dailyRate,
            CleaningCharge = request.CleaningCharge,
            Status = "Available",
            CurrentCleaningCycle = 0
        };

        _context.Beds.Add(bed);
        _audit.Record("bed.created", nameof(Bed), bed.Id.ToString(), new { by = _currentUserService.Username, Bed = bed.BedNumber, Ward = ward.Name, Rate = bed.DailyRate });
        await _context.SaveChangesAsync();

        return new BedDto
        {
            Id = bed.Id,
            HospitalId = bed.HospitalId,
            WardId = bed.WardId,
            RoomId = bed.RoomId,
            WardName = ward.Name,
            BedNumber = bed.BedNumber,
            RoomNumber = bed.RoomNumber,
            DailyRate = bed.DailyRate,
            CleaningCharge = bed.CleaningCharge,
            Status = bed.Status,
            CurrentPatientId = null,
            CurrentPatientName = null,
            CurrentCleaningCycle = 0
        };
    }

    public async Task<object?> UpdateStatus(Guid id, UpdateBedStatusRequest request)
    {
        var bed = await _context.Beds.FirstOrDefaultAsync(b => b.Id == id);
        if (bed == null)
            throw AppException.Http(404, new { message = "Bed not found." });

        var validStatuses = new[] { "Available", "Occupied", "Cleaning required", "Out of service" };
        if (!validStatuses.Contains(request.Status))
            throw AppException.Http(400, new { message = "Invalid bed status." });

        if (request.Status == "Available")
        {
            var activeAdmission = await _context.Admissions.AnyAsync(a => a.BedId == bed.Id && a.Status == "Admitted");
            if (activeAdmission)
            {
                throw AppException.Http(400, new { message = "Cannot mark bed as Available while patient admission is active." });
            }
            bed.CurrentPatientId = null;
        }
        else if (request.Status == "Occupied")
        {
            throw AppException.Http(400, new { message = "A bed becomes occupied only through an admission or transfer." });
        }
        else if (request.Status == "Out of service" && bed.Status == "Occupied")
        {
            throw AppException.Http(400, new { message = "Discharge or transfer the patient before taking this bed out of service." });
        }
        else if (request.Status == "Cleaning required")
        {
            bed.CurrentPatientId = null;
            bed.CurrentCleaningCycle++;
        }

        var previousStatus = bed.Status;
        bed.Status = request.Status;
        if (previousStatus != bed.Status)
            _audit.Record("bed.status_changed", nameof(Bed), bed.Id.ToString(), new { by = _currentUserService.Username, Bed = bed.BedNumber, From = previousStatus, To = bed.Status });
        if (bed.Status == "Cleaning required")
            await HousekeepingService.QueueBedCleaningAsync(_context, _numbers, bed);
        await _context.SaveChangesAsync();

        return new { message = $"Bed status updated to {bed.Status}.", status = bed.Status };
    }
}
