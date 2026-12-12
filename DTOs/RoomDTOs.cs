using System;
using System.Collections.Generic;

namespace HMS.Application.DTOs;

public class CreateRoomRequest
{
    public Guid? WardId { get; set; }
    public string RoomNumber { get; set; }
    public string? FloorNumber { get; set; }
    public string? RoomType { get; set; }
    public bool IsAc { get; set; }
    public string? PricingTier { get; set; }
    public decimal DailyRate { get; set; }
    public Guid? AssignedDoctorId { get; set; }
    public int TotalBeds { get; set; }
}

public class RoomDto
{
    public Guid Id { get; set; }
    public Guid HospitalId { get; set; }
    public string RoomNumber { get; set; }
    public string FloorNumber { get; set; }
    public string RoomType { get; set; }
    public bool IsAc { get; set; }
    public string PricingTier { get; set; }
    public decimal DailyRate { get; set; }
    public Guid? AssignedDoctorId { get; set; }
    public string? AssignedDoctorName { get; set; }
    public int TotalBeds { get; set; }
    public int AvailableBeds { get; set; }
    public bool IsActive { get; set; }
}

public class RoomTierPricingDto
{
    public string TierName { get; set; }
    public bool IsAc { get; set; }
    public decimal SuggestedDailyRate { get; set; }
    public string Description { get; set; }
}

public class BulkCreateRoomsRequest
{
    public string FloorNumber { get; set; }
    public string RoomType { get; set; }
    public bool IsAc { get; set; }
    public string PricingTier { get; set; }
    public decimal DailyRate { get; set; }
    public int TotalBedsPerRoom { get; set; }

    public int? StartNumber { get; set; }
    public int? EndNumber { get; set; }
    public string? Prefix { get; set; }
    public string? Suffix { get; set; }

    public List<string>? CustomRoomNumbers { get; set; }
}

public class BulkCreateRoomsResultDto
{
    public int TotalRequested { get; set; }
    public int CreatedCount { get; set; }
    public int SkippedCount { get; set; }
    public List<RoomDto> CreatedRooms { get; set; } = new();
    public List<string> SkippedRoomNumbers { get; set; } = new();
    public string Message { get; set; }
}
