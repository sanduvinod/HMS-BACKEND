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

public class RoomsService
{
    private readonly IAppDbContext _context;
    private readonly ICurrentUserService _currentUserService;

    public RoomsService(IAppDbContext context, ICurrentUserService currentUserService)
    {
        _context = context;
        _currentUserService = currentUserService;
    }

    public List<RoomTierPricingDto> GetDefaultTiers()
    {
        var tiers = new List<RoomTierPricingDto>
        {
            new() { TierName = "Basic", IsAc = false, SuggestedDailyRate = 800.00m, Description = "Standard room, non-air conditioned" },
            new() { TierName = "Basic", IsAc = true, SuggestedDailyRate = 1200.00m, Description = "Standard room with air conditioning" },
            new() { TierName = "Premium", IsAc = false, SuggestedDailyRate = 1800.00m, Description = "Spacious semi-private room, non-AC" },
            new() { TierName = "Premium", IsAc = true, SuggestedDailyRate = 2500.00m, Description = "Spacious semi-private room with AC & TV" },
            new() { TierName = "Diamond", IsAc = true, SuggestedDailyRate = 4500.00m, Description = "Deluxe private suite with AC, sofa & attendant bed" },
            new() { TierName = "ICU", IsAc = true, SuggestedDailyRate = 6000.00m, Description = "Intensive Care Unit with continuous monitoring" },
            new() { TierName = "OperationTheatre", IsAc = true, SuggestedDailyRate = 10000.00m, Description = "Major Operation Theatre" }
        };
        return tiers;
    }

    public async Task<List<RoomDto>> GetRooms(
        string? roomType = null,
        string? floor = null,
        string? tier = null)
    {
        var targetHospitalId = _currentUserService.HospitalId;
        var query = _context.Rooms
            .Include(r => r.AssignedDoctor).ThenInclude(d => d!.Employee)
            .Include(r => r.Beds)
            .AsQueryable();

        if (targetHospitalId.HasValue && targetHospitalId != Guid.Empty)
        {
            query = query.Where(r => r.HospitalId == targetHospitalId.Value);
        }

        if (!string.IsNullOrWhiteSpace(roomType))
        {
            query = query.Where(r => r.RoomType.ToLower() == roomType.Trim().ToLower());
        }

        if (!string.IsNullOrWhiteSpace(floor))
        {
            query = query.Where(r => r.FloorNumber.ToLower() == floor.Trim().ToLower());
        }

        if (!string.IsNullOrWhiteSpace(tier))
        {
            query = query.Where(r => r.PricingTier.ToLower() == tier.Trim().ToLower());
        }

        var rooms = await query
            .OrderByDescending(r => r.CreatedAtUtc)
            .ThenByDescending(r => r.RoomNumber)
            .Select(r => new RoomDto
            {
                Id = r.Id,
                HospitalId = r.HospitalId,
                RoomNumber = r.RoomNumber,
                FloorNumber = r.FloorNumber,
                RoomType = r.RoomType,
                IsAc = r.IsAc,
                PricingTier = r.PricingTier,
                DailyRate = r.DailyRate,
                AssignedDoctorId = r.AssignedDoctorId,
                AssignedDoctorName = r.AssignedDoctor != null && r.AssignedDoctor.Employee != null
                    ? $"{r.AssignedDoctor.Employee.FirstName} {r.AssignedDoctor.Employee.LastName}".Trim()
                    : null,
                TotalBeds = r.Beds.Count > 0 ? r.Beds.Count : r.TotalBeds,
                AvailableBeds = r.Beds.Count(b => b.Status == "Available"),
                IsActive = r.IsActive
            })
            .ToListAsync();

        return rooms;
    }

    public async Task<RoomDto> CreateRoom(CreateRoomRequest request)
    {
        if (_currentUserService.HospitalId == null)
            throw AppException.Http(400, new { message = "Hospital context is required." });

        var hospitalId = _currentUserService.HospitalId.Value;

        if (string.IsNullOrWhiteSpace(request.RoomNumber))
            throw AppException.Http(400, new { message = "Room number is required." });

        string roomNumber = request.RoomNumber.Trim().ToUpper();
        var exists = await _context.Rooms.AnyAsync(r => r.HospitalId == hospitalId && r.RoomNumber == roomNumber);
        if (exists)
            throw AppException.Http(409, new { message = $"Room number '{roomNumber}' already exists in this hospital." });

        var room = new Room
        {
            Id = Guid.NewGuid(),
            HospitalId = hospitalId,
            RoomNumber = roomNumber,
            FloorNumber = string.IsNullOrWhiteSpace(request.FloorNumber) ? "Floor 1" : request.FloorNumber.Trim(),
            RoomType = string.IsNullOrWhiteSpace(request.RoomType) ? "Inpatient" : request.RoomType.Trim(),
            IsAc = request.IsAc,
            PricingTier = string.IsNullOrWhiteSpace(request.PricingTier) ? "Basic" : request.PricingTier.Trim(),
            DailyRate = request.DailyRate > 0 ? request.DailyRate : 1000.00m,
            AssignedDoctorId = request.AssignedDoctorId,
            TotalBeds = request.TotalBeds > 0 ? request.TotalBeds : 1,
            IsActive = true
        };

        _context.Rooms.Add(room);

        if (room.RoomType is "Inpatient" or "ICU" or "OperationTheatre")
        {
            Ward? targetWard = null;
            if (request.WardId.HasValue && request.WardId != Guid.Empty)
            {
                targetWard = await _context.Wards.FirstOrDefaultAsync(w => w.Id == request.WardId.Value && w.HospitalId == hospitalId);
            }
            if (targetWard == null)
            {
                targetWard = await _context.Wards.FirstOrDefaultAsync(w => w.HospitalId == hospitalId);
            }
            if (targetWard == null)
            {
                targetWard = new Ward
                {
                    Id = Guid.NewGuid(),
                    HospitalId = hospitalId,
                    WardCode = "WRD-001",
                    Name = room.RoomType == "ICU" ? "ICU Complex" : "General Inpatient",
                    Floor = room.FloorNumber,
                    GenderType = "Unisex",
                    IsActive = true
                };
                _context.Wards.Add(targetWard);
            }

            for (int i = 1; i <= room.TotalBeds; i++)
            {
                var suffix = room.TotalBeds > 1 ? $"-B{i}" : "";
                var bed = new Bed
                {
                    Id = Guid.NewGuid(),
                    HospitalId = hospitalId,
                    WardId = targetWard.Id,
                    RoomId = room.Id,
                    BedNumber = $"{room.RoomNumber}{suffix}",
                    RoomNumber = room.RoomNumber,
                    DailyRate = room.DailyRate,
                    CleaningCharge = 0.00m,
                    Status = "Available",
                    CurrentCleaningCycle = 0
                };
                _context.Beds.Add(bed);
            }
        }

        await _context.SaveChangesAsync();

        return new RoomDto
        {
            Id = room.Id,
            HospitalId = room.HospitalId,
            RoomNumber = room.RoomNumber,
            FloorNumber = room.FloorNumber,
            RoomType = room.RoomType,
            IsAc = room.IsAc,
            PricingTier = room.PricingTier,
            DailyRate = room.DailyRate,
            AssignedDoctorId = room.AssignedDoctorId,
            TotalBeds = room.TotalBeds,
            AvailableBeds = room.TotalBeds,
            IsActive = room.IsActive
        };
    }

    public async Task<BulkCreateRoomsResultDto> BulkCreateRooms(BulkCreateRoomsRequest request)
    {
        if (_currentUserService.HospitalId == null)
            throw AppException.Http(400, new { message = "Hospital context is required." });

        var hospitalId = _currentUserService.HospitalId.Value;

        var roomNumbers = new List<string>();

        if (request.StartNumber.HasValue && request.EndNumber.HasValue)
        {
            int start = Math.Min(request.StartNumber.Value, request.EndNumber.Value);
            int end = Math.Max(request.StartNumber.Value, request.EndNumber.Value);
            if (end - start > 100)
                throw AppException.Http(400, new { message = "Bulk room creation range cannot exceed 100 rooms per batch." });

            string prefix = request.Prefix?.Trim() ?? "";
            string suffix = request.Suffix?.Trim() ?? "";

            for (int i = start; i <= end; i++)
            {
                roomNumbers.Add($"{prefix}{i}{suffix}".Trim().ToUpper());
            }
        }

        if (request.CustomRoomNumbers != null && request.CustomRoomNumbers.Any())
        {
            foreach (var num in request.CustomRoomNumbers)
            {
                if (!string.IsNullOrWhiteSpace(num))
                {
                    var trimmed = num.Trim().ToUpper();
                    if (!roomNumbers.Contains(trimmed))
                    {
                        roomNumbers.Add(trimmed);
                    }
                }
            }
        }

        if (!roomNumbers.Any())
        {
            throw AppException.Http(400, new { message = "Please specify either a numeric range (StartNumber & EndNumber) or a list of room _numbers." });
        }

        var existingRoomNumbers = await _context.Rooms
            .Where(r => r.HospitalId == hospitalId && roomNumbers.Contains(r.RoomNumber))
            .Select(r => r.RoomNumber)
            .ToListAsync();

        var defaultWard = await _context.Wards.FirstOrDefaultAsync(w => w.HospitalId == hospitalId);
        if (defaultWard == null)
        {
            defaultWard = new Ward
            {
                Id = Guid.NewGuid(),
                HospitalId = hospitalId,
                WardCode = "WRD-001",
                Name = request.RoomType == "ICU" ? "ICU Complex" : "General Inpatient",
                Floor = request.FloorNumber,
                GenderType = "Unisex",
                IsActive = true
            };
            _context.Wards.Add(defaultWard);
        }

        var result = new BulkCreateRoomsResultDto
        {
            TotalRequested = roomNumbers.Count
        };

        foreach (var roomNum in roomNumbers)
        {
            if (existingRoomNumbers.Contains(roomNum))
            {
                result.SkippedCount++;
                result.SkippedRoomNumbers.Add(roomNum);
                continue;
            }

            var room = new Room
            {
                Id = Guid.NewGuid(),
                HospitalId = hospitalId,
                RoomNumber = roomNum,
                FloorNumber = string.IsNullOrWhiteSpace(request.FloorNumber) ? "Floor 1" : request.FloorNumber.Trim(),
                RoomType = string.IsNullOrWhiteSpace(request.RoomType) ? "Inpatient" : request.RoomType.Trim(),
                IsAc = request.IsAc,
                PricingTier = string.IsNullOrWhiteSpace(request.PricingTier) ? "Basic" : request.PricingTier.Trim(),
                DailyRate = request.DailyRate > 0 ? request.DailyRate : 1200.00m,
                TotalBeds = request.TotalBedsPerRoom > 0 ? request.TotalBedsPerRoom : 1,
                IsActive = true
            };

            _context.Rooms.Add(room);

            if (room.RoomType is "Inpatient" or "ICU" or "OperationTheatre")
            {
                for (int b = 1; b <= room.TotalBeds; b++)
                {
                    var suffix = room.TotalBeds > 1 ? $"-B{b}" : "";
                    var bed = new Bed
                    {
                        Id = Guid.NewGuid(),
                        HospitalId = hospitalId,
                        WardId = defaultWard.Id,
                        RoomId = room.Id,
                        BedNumber = $"{room.RoomNumber}{suffix}",
                        RoomNumber = room.RoomNumber,
                        DailyRate = room.DailyRate,
                        CleaningCharge = 0.00m,
                        Status = "Available",
                        CurrentCleaningCycle = 0
                    };
                    _context.Beds.Add(bed);
                }
            }

            result.CreatedCount++;
            result.CreatedRooms.Add(new RoomDto
            {
                Id = room.Id,
                HospitalId = hospitalId,
                RoomNumber = room.RoomNumber,
                FloorNumber = room.FloorNumber,
                RoomType = room.RoomType,
                IsAc = room.IsAc,
                PricingTier = room.PricingTier,
                DailyRate = room.DailyRate,
                TotalBeds = room.TotalBeds,
                AvailableBeds = room.TotalBeds,
                IsActive = room.IsActive
            });
        }

        await _context.SaveChangesAsync();
        result.Message = $"Successfully created {result.CreatedCount} rooms with beds. {result.SkippedCount} duplicate rooms skipped.";

        return result;
    }

    public async Task<RoomDto> UpdateRoom(Guid id, CreateRoomRequest request)
    {
        var room = await _context.Rooms.FirstOrDefaultAsync(r => r.Id == id);
        if (room == null) throw AppException.Http(404, new { message = "Room not found." });

        if (!string.IsNullOrWhiteSpace(request.RoomNumber)) room.RoomNumber = request.RoomNumber.Trim().ToUpper();
        if (!string.IsNullOrWhiteSpace(request.FloorNumber)) room.FloorNumber = request.FloorNumber.Trim();
        if (!string.IsNullOrWhiteSpace(request.RoomType)) room.RoomType = request.RoomType.Trim();
        room.IsAc = request.IsAc;
        if (!string.IsNullOrWhiteSpace(request.PricingTier)) room.PricingTier = request.PricingTier.Trim();
        if (request.DailyRate >= 0) room.DailyRate = request.DailyRate;
        room.AssignedDoctorId = request.AssignedDoctorId;
        room.TotalBeds = request.TotalBeds;
        room.UpdatedAtUtc = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        return new RoomDto
        {
            Id = room.Id,
            HospitalId = room.HospitalId,
            RoomNumber = room.RoomNumber,
            FloorNumber = room.FloorNumber,
            RoomType = room.RoomType,
            IsAc = room.IsAc,
            PricingTier = room.PricingTier,
            DailyRate = room.DailyRate,
            AssignedDoctorId = room.AssignedDoctorId,
            TotalBeds = room.TotalBeds,
            AvailableBeds = room.TotalBeds,
            IsActive = room.IsActive
        };
    }
}
