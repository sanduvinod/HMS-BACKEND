using System;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class ClinicalConsultation : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public Guid? AppointmentId { get; set; }
    public Guid PatientId { get; set; }
    public string PatientName { get; set; }
    public Guid DoctorId { get; set; }
    public string DoctorName { get; set; }
    public DateOnly ConsultationDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public string? TokenNumber { get; set; }
    public string ChiefComplaint { get; set; }
    public string? History { get; set; }
    public string? Allergies { get; set; }
    public string? Examination { get; set; }
    public int? BloodPressureSystolic { get; set; }
    public int? BloodPressureDiastolic { get; set; }
    public int? PulseRate { get; set; }
    public decimal? BodyTemperature { get; set; }
    public int? RespiratoryRate { get; set; }
    public int? OxygenSaturation { get; set; }
    public decimal? WeightKg { get; set; }
    public decimal? HeightCm { get; set; }
    public decimal? Bmi { get; set; }
    public string Diagnosis { get; set; }
    public string? Advice { get; set; }
    public DateOnly? FollowUpDate { get; set; }
    public bool IsAdmittedToIp { get; set; }
    public string Status { get; set; }
    public string Kind { get; set; }
    public Guid? AdmissionId { get; set; }
    public string? HospitalCourse { get; set; }
    public string? DischargeCondition { get; set; }
    public string MedicinesJson { get; set; }
    public DateTime? FinalizedAtUtc { get; set; }
    public string? FinalizedBy { get; set; }

    public Hospital Hospital { get; set; } = null!;
    public Appointment? Appointment { get; set; }
}
