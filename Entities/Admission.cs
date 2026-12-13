using System;
using System.Collections.Generic;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class Admission : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string AdmissionNumber { get; set; }
    public Guid PatientId { get; set; }
    public Guid DoctorId { get; set; }
    public Guid? RoomId { get; set; }
    public Guid BedId { get; set; }

    public DateTime AdmissionDate { get; set; } = DateTime.UtcNow;
    public DateTime? DischargeDate { get; set; }
    public string AdmissionReason { get; set; }
    public string Status { get; set; }

    public string RoomTier { get; set; }
    public bool IsAc { get; set; }
    public decimal DailyRoomRate { get; set; }
    public decimal DoctorIpVisitFee { get; set; }

    public int CalculatedDays { get; set; }
    public decimal RoomChargesTotal { get; set; }
    public decimal DoctorChargesTotal { get; set; }
    public decimal OtChargesTotal { get; set; }
    public decimal IcuChargesTotal { get; set; }
    public decimal OtherChargesTotal { get; set; }
    public decimal GrossTotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal NetTotal { get; set; }
    public uint Version { get; set; }
    public decimal AdvancePaid { get; set; }
    public decimal BalanceDue { get; set; }
    public string? History { get; set; }
    /// <summary>Set once, by the bulk Invoice action, when the discharged stay's invoice has been generated for printing. Null = not issued.</summary>
    public DateTime? ReportIssuedAtUtc { get; set; }
    public string? ReportIssuedBy { get; set; }

    public Hospital Hospital { get; set; } = null!;
    public Patient Patient { get; set; } = null!;
    public Doctor Doctor { get; set; } = null!;
    public Room? Room { get; set; }
    public Bed Bed { get; set; } = null!;
    public ICollection<AdmissionBedStay> BedStays { get; set; } = new List<AdmissionBedStay>();
    public ICollection<AdmissionCharge> Charges { get; set; } = new List<AdmissionCharge>();
    public ICollection<AdmissionPayment> Payments { get; set; } = new List<AdmissionPayment>();
}
