using System;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class Appointment : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string TokenNumber { get; set; }
    public Guid PatientId { get; set; }
    public string PatientName { get; set; }
    public string PatientPhone { get; set; }
    public int? PatientAge { get; set; }
    public string? PatientSex { get; set; }
    public Guid DoctorId { get; set; }
    public string DoctorName { get; set; }
    public DateOnly AppointmentDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public string AppointmentTime { get; set; }
    public decimal ConsultationFee { get; set; }
    public bool PaymentReceived { get; set; }
    public string PaymentMode { get; set; }
    public string? PaymentReference { get; set; }
    public string Status { get; set; }
    public Guid? InvoiceId { get; set; }
    public string? Notes { get; set; }

    public Hospital Hospital { get; set; } = null!;
}
