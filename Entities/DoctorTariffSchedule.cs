using System;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class DoctorTariffSchedule : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public Guid DoctorId { get; set; }
    public DateOnly EffectiveFromDate { get; set; }
    public DateOnly? EffectiveToDate { get; set; }
    public decimal OpConsultationFee { get; set; }
    public decimal IpVisitFee { get; set; }
    public decimal EmergencyFee { get; set; }
    public decimal HospitalOpSharePercentage { get; set; }
    public decimal HospitalIpSharePercentage { get; set; }
    public decimal HospitalDiagnosticSharePercentage { get; set; }
    public decimal HospitalPharmacySharePercentage { get; set; }
    // Optional doctor-share configuration (all nullable: not configured = null).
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
    public bool IsCurrent { get; set; }
    public string? RevisionNote { get; set; }

    public Hospital Hospital { get; set; } = null!;
    public Doctor Doctor { get; set; } = null!;
}
