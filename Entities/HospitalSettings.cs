using System;
using System.Collections.Generic;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class HospitalListItem : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string Kind { get; set; }
    public string Name { get; set; }
    public string? Department { get; set; }
    public string? Module { get; set; }
    public List<string> Modules { get; set; } = new();
    public int SortOrder { get; set; }
}

public class ReferralDoctor : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string Name { get; set; }
    public string Phone { get; set; }
    public string Kind { get; set; }
    public decimal Value { get; set; }
    public string Notes { get; set; }
    public bool IsActive { get; set; }
    public decimal? OpConsultationSharePercentage { get; set; }
    public decimal? OpConsultationAmount { get; set; }
    public decimal? OpHospitalSharePercentage { get; set; }
    public decimal? OpHospitalAmount { get; set; }
    public decimal? IpConsultationSharePercentage { get; set; }
    public decimal? IpConsultationAmount { get; set; }
    public decimal? IpHospitalSharePercentage { get; set; }
    public decimal? IpHospitalAmount { get; set; }
    public decimal? OpServicesSharePercentage { get; set; }
    public decimal? IpServicesSharePercentage { get; set; }
    public decimal? OpRadiologySharePercentage { get; set; }
    public decimal? IpRadiologySharePercentage { get; set; }
    public decimal? OpLaboratorySharePercentage { get; set; }
    public decimal? IpLaboratorySharePercentage { get; set; }
    public decimal? OpPharmacySharePercentage { get; set; }
    public decimal? IpPharmacySharePercentage { get; set; }
    public string? AadhaarNumber { get; set; }
    public string? PanNumber { get; set; }
    public string? BankName { get; set; }
    public string? BankAccountNumber { get; set; }
    public string? BankIfsc { get; set; }
    public string[] CertificateFileKeys { get; set; } = Array.Empty<string>();
    public string[] BankDetailFileKeys { get; set; } = Array.Empty<string>();
}
