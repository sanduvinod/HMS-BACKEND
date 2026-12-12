using System;
using System.Collections.Generic;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class Vendor : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string Name { get; set; }
    public string Phone { get; set; }
    public string Category { get; set; }
    public string Address { get; set; }
}

public class VendorPayable : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string PayableNumber { get; set; }
    public Guid VendorId { get; set; }
    public string Reference { get; set; }
    public DateOnly BillDate { get; set; }
    public DateOnly DueDate { get; set; }
    public DateOnly ReminderDate { get; set; }
    public string Priority { get; set; }
    public decimal Total { get; set; }
    public decimal PaidTotal { get; set; }
    public string Note { get; set; }
    public uint Version { get; set; }

    public Vendor Vendor { get; set; } = null!;
    public ICollection<OperationsPayment> Payments { get; set; } = new List<OperationsPayment>();
}

public class DoctorEarning : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string EarningNumber { get; set; }
    public string SourceNumber { get; set; }
    public string SourceType { get; set; }
    public Guid DoctorId { get; set; }
    public string DoctorName { get; set; }
    public DateOnly EntitledOn { get; set; }
    public decimal Total { get; set; }
    public decimal PaidTotal { get; set; }
    public string Breakdown { get; set; }
    public uint Version { get; set; }

    public ICollection<OperationsPayment> Payments { get; set; } = new List<OperationsPayment>();
}

public class OperationsPayment : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public Guid? VendorPayableId { get; set; }
    public Guid? DoctorEarningId { get; set; }
    public DateOnly PaymentDate { get; set; }
    public decimal Amount { get; set; }
    public string Mode { get; set; }
    public string Reference { get; set; }
    public Guid? RecordedByUserId { get; set; }
}

public class WorkTask : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string TaskNumber { get; set; }
    public string Title { get; set; }
    public Guid EmployeeId { get; set; }
    public string EmployeeName { get; set; }
    public string Floor { get; set; }
    public DateOnly DueDate { get; set; }
    public string Priority { get; set; }
    public string Status { get; set; }
    public string Note { get; set; }
    public string? History { get; set; }
}

public class RegisterRecord : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public string RecordNumber { get; set; }
    public string Module { get; set; }
    public string FieldsJson { get; set; }
    public string Status { get; set; }
    public string? History { get; set; }
    /// <summary>The patient this record is about (MRD file, insurance claim, theatre case); null for registers that are not about a patient, such as equipment. Same value as the "patient" entry in FieldsJson, kept as a column so doctor-level access can filter in the database.</summary>
    public Guid? PatientId { get; set; }
}

public class EquipmentCheck : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public Guid RegisterRecordId { get; set; }
    public DateOnly CheckDate { get; set; }
    public bool Present { get; set; }
    public string Note { get; set; }
    public string PhotoKey { get; set; }
    public Guid? CheckedByUserId { get; set; }
}
