using System;
using System.Collections.Generic;

namespace HMS.Application.DTOs;

/// <summary>Optional share configuration shared by requests and responses. Null means not configured.</summary>
public class DoctorShareConfigDto
{
    public decimal? OpConsultationDoctorAmount { get; set; }
    public decimal? OpConsultationHospitalAmount { get; set; }
    public decimal? IpConsultationDoctorAmount { get; set; }
    public decimal? IpConsultationHospitalAmount { get; set; }
    public decimal? OpServicesSharePercentage { get; set; }
    public decimal? IpServicesSharePercentage { get; set; }
    public decimal? OpRadiologySharePercentage { get; set; }
    public decimal? IpRadiologySharePercentage { get; set; }
    public decimal? OpLaboratorySharePercentage { get; set; }
    public decimal? IpLaboratorySharePercentage { get; set; }
    public decimal? OpPharmacySharePercentage { get; set; }
    public decimal? IpPharmacySharePercentage { get; set; }
}

public class CreateDoctorRequest : DoctorShareConfigDto
{
    public string? DoctorCode { get; set; }
    public Guid? EmployeeId { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? Gender { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Department { get; set; }

    public string Specialization { get; set; }
    public string Qualification { get; set; }
    public string MedicalCouncilRegNo { get; set; }
    public int SlotDurationMinutes { get; set; }

    public decimal OpConsultationFee { get; set; }
    public decimal IpVisitFee { get; set; }
    public decimal EmergencyFee { get; set; }
    public decimal HospitalOpSharePercentage { get; set; }
    public decimal HospitalIpSharePercentage { get; set; }
    public decimal HospitalDiagnosticSharePercentage { get; set; }
    public decimal HospitalPharmacySharePercentage { get; set; }

    public string? NationalId { get; set; }
    public string? PanNumber { get; set; }
    public string? BankName { get; set; }
    public string? BankAccountNumber { get; set; }
    public string? BankIfsc { get; set; }
    public string[]? LicenceFileKeys { get; set; }
    public string[]? CertificateFileKeys { get; set; }
    public string[]? BankDetailFileKeys { get; set; }
    public List<DoctorScheduleSlotDto>? Schedules { get; set; }
}

public class UpdateDoctorTariffRequest : DoctorShareConfigDto
{
    public DateOnly EffectiveFromDate { get; set; }
    public decimal OpConsultationFee { get; set; }
    public decimal IpVisitFee { get; set; }
    public decimal EmergencyFee { get; set; }
    public decimal HospitalOpSharePercentage { get; set; }
    public decimal HospitalIpSharePercentage { get; set; }
    public decimal HospitalDiagnosticSharePercentage { get; set; }
    public decimal HospitalPharmacySharePercentage { get; set; }
    public string? RevisionNote { get; set; }
}

public class DoctorScheduleSlotDto
{
    public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public int MaxTokens { get; set; }
    public string? RoomNumber { get; set; }
}

public class DoctorTariffScheduleDto : DoctorShareConfigDto
{
    public Guid Id { get; set; }
    public DateOnly EffectiveFromDate { get; set; }
    public DateOnly? EffectiveToDate { get; set; }
    public decimal OpConsultationFee { get; set; }
    public decimal IpVisitFee { get; set; }
    public decimal EmergencyFee { get; set; }
    public decimal HospitalOpSharePercentage { get; set; }
    public decimal HospitalIpSharePercentage { get; set; }
    public decimal HospitalDiagnosticSharePercentage { get; set; }
    public decimal HospitalPharmacySharePercentage { get; set; }
    public bool IsCurrent { get; set; }
    public string? RevisionNote { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public class DoctorDto : DoctorShareConfigDto
{
    public Guid Id { get; set; }
    public Guid HospitalId { get; set; }
    public Guid EmployeeId { get; set; }
    public string DoctorCode { get; set; }
    public string FullName { get; set; }
    public string Phone { get; set; }
    public string? Email { get; set; }
    public string Specialization { get; set; }
    public string Qualification { get; set; }
    public string MedicalCouncilRegNo { get; set; }
    public int SlotDurationMinutes { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public decimal CurrentOpConsultationFee { get; set; }
    public decimal CurrentIpVisitFee { get; set; }
    public decimal CurrentEmergencyFee { get; set; }
    public decimal CurrentHospitalOpSharePercentage { get; set; }
    public decimal CurrentHospitalIpSharePercentage { get; set; }
    public decimal CurrentHospitalDiagnosticSharePercentage { get; set; }
    public decimal CurrentHospitalPharmacySharePercentage { get; set; }

    public List<DoctorTariffScheduleDto> TariffHistory { get; set; } = new();
    public List<DoctorScheduleSlotDto> Schedules { get; set; } = new();
    public string? NationalId { get; set; }
    public string? PanNumber { get; set; }
    public string? BankName { get; set; }
    public string? BankAccountNumber { get; set; }
    public string? BankIfsc { get; set; }
    public string[] LicenceFileKeys { get; set; }
    public string[] CertificateFileKeys { get; set; } = System.Array.Empty<string>();
    public string[] BankDetailFileKeys { get; set; } = System.Array.Empty<string>();
}

public class UpdateDoctorRequest : CreateDoctorRequest
{
    public bool IsActive { get; set; }
}

public class DoctorListQuery
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public string? Search { get; set; }
    public string? Status { get; set; }
    public string? Specialization { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public string? SortBy { get; set; }
    public string? SortOrder { get; set; }
}

public class DoctorPageDto
{
    public List<DoctorDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int TotalAll { get; set; }
    public int PeriodCount { get; set; }
    public Dictionary<string, int> StatusCounts { get; set; } = new();
    public List<string> Specializations { get; set; } = new();
    public int Page { get; set; }
    public int PageSize { get; set; }
}
