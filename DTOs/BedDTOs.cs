using System;
using System.Collections.Generic;

namespace HMS.Application.DTOs;

public class CreateWardRequest
{
    public string? WardCode { get; set; }
    public required string Name { get; set; }
    public string? Floor { get; set; }
    public string? GenderType { get; set; }
}

public class WardDto
{
    public Guid Id { get; set; }
    public Guid HospitalId { get; set; }
    public string WardCode { get; set; }
    public string Name { get; set; }
    public string Floor { get; set; }
    public string GenderType { get; set; }
    public bool IsActive { get; set; }
    public int TotalBeds { get; set; }
    public int AvailableBeds { get; set; }
}

public class CreateBedRequest
{
    public Guid WardId { get; set; }
    public Guid? RoomId { get; set; }
    public required string BedNumber { get; set; }
    public string? RoomNumber { get; set; }
    public decimal DailyRate { get; set; }
    public decimal CleaningCharge { get; set; }
}

public class UpdateBedStatusRequest
{
    public required string Status { get; set; }
    public Guid? PatientId { get; set; }
}

public class BedDto
{
    public Guid Id { get; set; }
    public Guid HospitalId { get; set; }
    public Guid WardId { get; set; }
    public Guid? RoomId { get; set; }
    public string WardName { get; set; }
    public string BedNumber { get; set; }
    public string? RoomNumber { get; set; }
    public decimal DailyRate { get; set; }
    public decimal CleaningCharge { get; set; }
    public string Status { get; set; }
    public Guid? CurrentPatientId { get; set; }
    public string? CurrentPatientName { get; set; }
    public int CurrentCleaningCycle { get; set; }
    public Guid? CurrentAdmissionId { get; set; }
    public string? CurrentAdmissionNumber { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public class BedListQuery
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public string? Search { get; set; }
    public string? Status { get; set; }
    public Guid? WardId { get; set; }
    public string? SortBy { get; set; }
    public string? SortOrder { get; set; }
}

public class BedPageDto
{
    public List<BedDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int TotalAll { get; set; }
    public Dictionary<string, int> StatusCounts { get; set; } = new();
    public int Page { get; set; }
    public int PageSize { get; set; }
}
