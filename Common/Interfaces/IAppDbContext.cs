using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using HMS.Domain.Entities;

namespace HMS.Application.Common.Interfaces;

public interface IAppDbContext
{
    DbSet<Hospital> Hospitals { get; }
    DbSet<User> Users { get; }
    DbSet<Employee> Employees { get; }
    DbSet<Doctor> Doctors { get; }
    DbSet<DoctorTariffSchedule> DoctorTariffSchedules { get; }
    DbSet<DoctorWeeklySchedule> DoctorWeeklySchedules { get; }
    DbSet<Patient> Patients { get; }
    DbSet<PatientDoctorAssignment> PatientDoctorAssignments { get; }
    DbSet<Ward> Wards { get; }
    DbSet<Room> Rooms { get; }
    DbSet<Bed> Beds { get; }
    DbSet<Medicine> Medicines { get; }
    DbSet<MedicineCategory> MedicineCategories { get; }
    DbSet<PharmacyManufacturer> PharmacyManufacturers { get; }
    DbSet<PharmacySupplier> PharmacySuppliers { get; }
    DbSet<Admission> Admissions { get; }
    DbSet<AdmissionCharge> AdmissionCharges { get; }
    DbSet<AdmissionBedStay> AdmissionBedStays { get; }
    DbSet<AdmissionPayment> AdmissionPayments { get; }
    DbSet<SubscriptionPlan> SubscriptionPlans { get; }
    DbSet<HospitalSubscription> HospitalSubscriptions { get; }
    DbSet<HospitalSubscriptionHistory> HospitalSubscriptionHistories { get; }
    DbSet<Appointment> Appointments { get; }
    DbSet<ClinicalConsultation> ClinicalConsultations { get; }
    DbSet<Prescription> Prescriptions { get; }
    DbSet<PrescriptionItem> PrescriptionItems { get; }
    DbSet<OpInvoice> OpInvoices { get; }
    DbSet<OpInvoiceLine> OpInvoiceLines { get; }
    DbSet<DiagnosticCatalogTest> DiagnosticCatalogTests { get; }
    DbSet<DiagnosticOrder> DiagnosticOrders { get; }
    DbSet<ExternalProvider> ExternalProviders { get; }
    DbSet<OpInvoicePayment> OpInvoicePayments { get; }
    DbSet<MedicineBatch> MedicineBatches { get; }
    DbSet<NursingEntry> NursingEntries { get; }
    DbSet<CareTask> CareTasks { get; }
    DbSet<NurseAssignment> NurseAssignments { get; }
    DbSet<Indent> Indents { get; }
    DbSet<HousekeepingTask> HousekeepingTasks { get; }
    DbSet<MembershipPlan> MembershipPlans { get; }
    DbSet<PatientMembership> PatientMemberships { get; }
    DbSet<Vendor> Vendors { get; }
    DbSet<VendorPayable> VendorPayables { get; }
    DbSet<OperationsPayment> OperationsPayments { get; }
    DbSet<DoctorEarning> DoctorEarnings { get; }
    DbSet<PayoutEntry> PayoutEntries { get; }
    DbSet<PayoutSettlement> PayoutSettlements { get; }
    DbSet<PayoutCollectionMark> PayoutCollectionMarks { get; }
    DbSet<WorkTask> WorkTasks { get; }
    DbSet<RegisterRecord> RegisterRecords { get; }
    DbSet<EquipmentCheck> EquipmentChecks { get; }
    DbSet<HospitalListItem> HospitalListItems { get; }
    DbSet<ReferralDoctor> ReferralDoctors { get; }
    DbSet<DailyClosing> DailyClosings { get; }
    DbSet<BillableService> BillableServices { get; }
    DbSet<DiscountAuthority> DiscountAuthorities { get; }
    DbSet<PharmacySale> PharmacySales { get; }
    DbSet<PharmacySaleLine> PharmacySaleLines { get; }
    DbSet<PharmacyReturn> PharmacyReturns { get; }
    DbSet<Role> Roles { get; }
    DbSet<Permission> Permissions { get; }
    DbSet<RolePermission> RolePermissions { get; }
    DbSet<UserRole> UserRoles { get; }
    DbSet<NavigationMenuItem> NavigationMenuItems { get; }
    DbSet<RoleTemplate> RoleTemplates { get; }
    DbSet<PlatformRole> PlatformRoles { get; }
    DbSet<HospitalModule> HospitalModules { get; }
    DbSet<PlatformSetting> PlatformSettings { get; }
    DbSet<AuditEvent> AuditEvents { get; }
    DbSet<Notification> Notifications { get; }
    DbSet<NotificationRead> NotificationReads { get; }
    DbSet<NotificationReadMark> NotificationReadMarks { get; }
    DbSet<NotificationUnreadException> NotificationUnreadExceptions { get; }
    DbSet<NotificationCompactionState> NotificationCompactionStates { get; }
    DbSet<Floor> Floors { get; }
    DbSet<FloorDuty> FloorDuties { get; }
    DbSet<PatientVital> PatientVitals { get; }
    DbSet<VitalsRequest> VitalsRequests { get; }
    DbSet<PatientAssignment> PatientAssignments { get; }
    DbSet<DoctorOrderBatch> DoctorOrderBatches { get; }
    DbSet<NursingServiceRequest> NursingServiceRequests { get; }

    DatabaseFacade Database { get; }
    Microsoft.EntityFrameworkCore.ChangeTracking.ChangeTracker ChangeTracker { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
