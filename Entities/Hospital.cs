using System;
using System.Collections.Generic;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class Hospital : BaseEntity
{
    public string Code { get; set; }
    public string Name { get; set; }
    public string? LegalName { get; set; }
    public string? RegistrationNumber { get; set; }
    public string Gstin { get; set; } = string.Empty;
    public string PanNumber { get; set; } = string.Empty;
    public string IncorporationNumber { get; set; } = string.Empty;
    public string DmHoDocumentUrl { get; set; } = string.Empty;
    public string GstDocumentUrl { get; set; } = string.Empty;
    public string PanDocumentUrl { get; set; } = string.Empty;
    public string IncorporationDocumentUrl { get; set; } = string.Empty;
    public string ContactEmail { get; set; }
    public string ContactPhone { get; set; }
    public string? EmergencyHelpline { get; set; }
    public string AddressLine1 { get; set; }
    public string? AddressLine2 { get; set; }
    public string City { get; set; }
    public string State { get; set; }
    public string PostalCode { get; set; }
    public string? LogoUrl { get; set; }
    public bool IsActive { get; set; }

    public ICollection<User> Users { get; set; } = new List<User>();
    public ICollection<Employee> Employees { get; set; } = new List<Employee>();
    public ICollection<Doctor> Doctors { get; set; } = new List<Doctor>();
    public ICollection<Patient> Patients { get; set; } = new List<Patient>();
    public ICollection<Ward> Wards { get; set; } = new List<Ward>();
    public ICollection<Bed> Beds { get; set; } = new List<Bed>();
    public ICollection<Medicine> Medicines { get; set; } = new List<Medicine>();
    public HospitalSubscription? Subscription { get; set; }
    public ICollection<HospitalSubscriptionHistory> SubscriptionHistories { get; set; } = new List<HospitalSubscriptionHistory>();
}
