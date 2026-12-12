using System;
using System.Collections.Generic;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class Doctor : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public Guid EmployeeId { get; set; }
    public string DoctorCode { get; set; }
    public string Specialization { get; set; }
    public string Qualification { get; set; }
    public string MedicalCouncilRegNo { get; set; }
    public int SlotDurationMinutes { get; set; }
    public bool IsAvailableForTeleconsult { get; set; }
    public bool IsActive { get; set; }

    public Hospital Hospital { get; set; } = null!;
    public Employee Employee { get; set; } = null!;
    public ICollection<DoctorTariffSchedule> TariffSchedules { get; set; } = new List<DoctorTariffSchedule>();
    public ICollection<DoctorWeeklySchedule> WeeklySchedules { get; set; } = new List<DoctorWeeklySchedule>();
}
