using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using HMS.Application.Common.Interfaces;
using HMS.Domain.Common;
using HMS.Domain.Entities;

namespace HMS.Infrastructure.Persistence;

public class AppDbContext : DbContext, IAppDbContext
{
    private readonly ICurrentUserService _currentUserService;

    public AppDbContext(DbContextOptions<AppDbContext> options, ICurrentUserService currentUserService)
        : base(options)
    {
        _currentUserService = currentUserService;
    }

    public DbSet<Hospital> Hospitals => Set<Hospital>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<Doctor> Doctors => Set<Doctor>();
    public DbSet<PatientDoctorAssignment> PatientDoctorAssignments => Set<PatientDoctorAssignment>();
    public DbSet<DoctorTariffSchedule> DoctorTariffSchedules => Set<DoctorTariffSchedule>();
    public DbSet<DoctorWeeklySchedule> DoctorWeeklySchedules => Set<DoctorWeeklySchedule>();
    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<Ward> Wards => Set<Ward>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<Bed> Beds => Set<Bed>();
    public DbSet<Medicine> Medicines => Set<Medicine>();
    public DbSet<MedicineCategory> MedicineCategories => Set<MedicineCategory>();
    public DbSet<PharmacyManufacturer> PharmacyManufacturers => Set<PharmacyManufacturer>();
    public DbSet<PharmacySupplier> PharmacySuppliers => Set<PharmacySupplier>();
    public DbSet<Admission> Admissions => Set<Admission>();
    public DbSet<AdmissionCharge> AdmissionCharges => Set<AdmissionCharge>();
    public DbSet<AdmissionBedStay> AdmissionBedStays => Set<AdmissionBedStay>();
    public DbSet<AdmissionPayment> AdmissionPayments => Set<AdmissionPayment>();
    public DbSet<SubscriptionPlan> SubscriptionPlans => Set<SubscriptionPlan>();
    public DbSet<HospitalSubscription> HospitalSubscriptions => Set<HospitalSubscription>();
    public DbSet<HospitalSubscriptionHistory> HospitalSubscriptionHistories => Set<HospitalSubscriptionHistory>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<ClinicalConsultation> ClinicalConsultations => Set<ClinicalConsultation>();
    public DbSet<Prescription> Prescriptions => Set<Prescription>();
    public DbSet<PrescriptionItem> PrescriptionItems => Set<PrescriptionItem>();
    public DbSet<OpInvoice> OpInvoices => Set<OpInvoice>();
    public DbSet<OpInvoiceLine> OpInvoiceLines => Set<OpInvoiceLine>();
    public DbSet<DiagnosticCatalogTest> DiagnosticCatalogTests => Set<DiagnosticCatalogTest>();
    public DbSet<DiagnosticOrder> DiagnosticOrders => Set<DiagnosticOrder>();
    public DbSet<ExternalProvider> ExternalProviders => Set<ExternalProvider>();
    public DbSet<OpInvoicePayment> OpInvoicePayments => Set<OpInvoicePayment>();
    public DbSet<MedicineBatch> MedicineBatches => Set<MedicineBatch>();
    public DbSet<NursingEntry> NursingEntries => Set<NursingEntry>();
    public DbSet<CareTask> CareTasks => Set<CareTask>();
    public DbSet<NurseAssignment> NurseAssignments => Set<NurseAssignment>();
    public DbSet<Indent> Indents => Set<Indent>();
    public DbSet<HousekeepingTask> HousekeepingTasks => Set<HousekeepingTask>();
    public DbSet<MembershipPlan> MembershipPlans => Set<MembershipPlan>();
    public DbSet<PatientMembership> PatientMemberships => Set<PatientMembership>();
    public DbSet<Vendor> Vendors => Set<Vendor>();
    public DbSet<VendorPayable> VendorPayables => Set<VendorPayable>();
    public DbSet<OperationsPayment> OperationsPayments => Set<OperationsPayment>();
    public DbSet<DoctorEarning> DoctorEarnings => Set<DoctorEarning>();
    public DbSet<PayoutEntry> PayoutEntries => Set<PayoutEntry>();
    public DbSet<PayoutSettlement> PayoutSettlements => Set<PayoutSettlement>();
    public DbSet<PayoutCollectionMark> PayoutCollectionMarks => Set<PayoutCollectionMark>();
    public DbSet<WorkTask> WorkTasks => Set<WorkTask>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<NotificationRead> NotificationReads => Set<NotificationRead>();
    public DbSet<NotificationReadMark> NotificationReadMarks => Set<NotificationReadMark>();
    public DbSet<NotificationUnreadException> NotificationUnreadExceptions => Set<NotificationUnreadException>();
    public DbSet<NotificationCompactionState> NotificationCompactionStates => Set<NotificationCompactionState>();
    public DbSet<Floor> Floors => Set<Floor>();
    public DbSet<FloorDuty> FloorDuties => Set<FloorDuty>();
    public DbSet<PatientVital> PatientVitals => Set<PatientVital>();
    public DbSet<VitalsRequest> VitalsRequests => Set<VitalsRequest>();
    public DbSet<PatientAssignment> PatientAssignments => Set<PatientAssignment>();
    public DbSet<DoctorOrderBatch> DoctorOrderBatches => Set<DoctorOrderBatch>();
    public DbSet<NursingServiceRequest> NursingServiceRequests => Set<NursingServiceRequest>();
    public DbSet<RegisterRecord> RegisterRecords => Set<RegisterRecord>();
    public DbSet<EquipmentCheck> EquipmentChecks => Set<EquipmentCheck>();
    public DbSet<HospitalListItem> HospitalListItems => Set<HospitalListItem>();
    public DbSet<ReferralDoctor> ReferralDoctors => Set<ReferralDoctor>();
    public DbSet<DailyClosing> DailyClosings => Set<DailyClosing>();
    public DbSet<BillableService> BillableServices => Set<BillableService>();
    public DbSet<DiscountAuthority> DiscountAuthorities => Set<DiscountAuthority>();
    public DbSet<PharmacySale> PharmacySales => Set<PharmacySale>();
    public DbSet<PharmacySaleLine> PharmacySaleLines => Set<PharmacySaleLine>();
    public DbSet<PharmacyReturn> PharmacyReturns => Set<PharmacyReturn>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<NavigationMenuItem> NavigationMenuItems => Set<NavigationMenuItem>();
    public DbSet<RoleTemplate> RoleTemplates => Set<RoleTemplate>();
    public DbSet<PlatformRole> PlatformRoles => Set<PlatformRole>();
    public DbSet<HospitalModule> HospitalModules => Set<HospitalModule>();
    public DbSet<PlatformSetting> PlatformSettings => Set<PlatformSetting>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<NumberSequenceRow> NumberSequences => Set<NumberSequenceRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        ConfigureAccessControl(modelBuilder);
        modelBuilder.Entity<NumberSequenceRow>(b =>
        {
            b.ToTable("NumberSequences");
            b.HasKey(x => new { x.ScopeId, x.Key });
            b.Property(x => x.Key).HasMaxLength(60);
        });

        modelBuilder.Entity<Hospital>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => x.Code).IsUnique();
            b.Property(x => x.Code).HasMaxLength(30).IsRequired();
            b.Property(x => x.Name).HasMaxLength(200).IsRequired();
            b.Property(x => x.ContactEmail).HasMaxLength(150).IsRequired();
            b.Property(x => x.ContactPhone).HasMaxLength(25).IsRequired();
            b.Property(x => x.Gstin).HasMaxLength(15).IsRequired().HasDefaultValue("");
            b.Property(x => x.PanNumber).HasMaxLength(10).IsRequired().HasDefaultValue("");
            b.Property(x => x.IncorporationNumber).HasMaxLength(100).IsRequired().HasDefaultValue("");
            b.Property(x => x.DmHoDocumentUrl).HasMaxLength(500).IsRequired().HasDefaultValue("");
            b.Property(x => x.GstDocumentUrl).HasMaxLength(500).IsRequired().HasDefaultValue("");
            b.Property(x => x.PanDocumentUrl).HasMaxLength(500).IsRequired().HasDefaultValue("");
            b.Property(x => x.IncorporationDocumentUrl).HasMaxLength(500).IsRequired().HasDefaultValue("");
        });

        modelBuilder.Entity<User>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => x.Username).IsUnique();
            b.HasIndex(x => x.Email);
            b.HasIndex(x => new { x.HospitalId, x.IsActive });
            b.Property(x => x.Username).HasMaxLength(100).IsRequired();
            b.Property(x => x.FullName).HasMaxLength(150);
            b.Property(x => x.Email).HasMaxLength(150).IsRequired();
            b.Property(x => x.PlatformRole).HasMaxLength(50);
            b.Property(x => x.PasswordResetToken).HasMaxLength(200);
            b.HasIndex(x => new { x.HospitalId, x.Id }).IsUnique();

            b.HasOne(x => x.Hospital)
                .WithMany(h => h.Users)
                .HasForeignKey(x => x.HospitalId)
                .OnDelete(DeleteBehavior.Cascade);

            b.HasOne(x => x.Employee)
                .WithOne(e => e.User)
                .HasForeignKey<Employee>(e => e.UserId)
                .OnDelete(DeleteBehavior.SetNull);

            b.HasQueryFilter(u => u.HospitalId == _currentUserService.HospitalId && !u.IsDeleted);
        });

        modelBuilder.Entity<Employee>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.EmployeeCode }).IsUnique();
            b.HasIndex(x => new { x.HospitalId, x.Department });
            b.Property(x => x.EmployeeCode).HasMaxLength(50).IsRequired();
            b.Property(x => x.FirstName).HasMaxLength(100).IsRequired();
            b.Property(x => x.LastName).HasMaxLength(100).IsRequired();
            b.Property(x => x.Phone).HasMaxLength(25).IsRequired();
            b.Property(x => x.Department).HasMaxLength(100).IsRequired();
            b.Property(x => x.Salary).HasPrecision(12, 2);

            b.HasOne(x => x.Hospital)
                .WithMany(h => h.Employees)
                .HasForeignKey(x => x.HospitalId)
                .OnDelete(DeleteBehavior.Cascade);

            b.HasQueryFilter(e => e.HospitalId == _currentUserService.HospitalId && !e.IsDeleted);
        });

        modelBuilder.Entity<PatientDoctorAssignment>(b =>
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.CareType).HasMaxLength(2).IsRequired();
            b.Property(x => x.Source).HasMaxLength(20).IsRequired();
            b.Property(x => x.Reason).HasMaxLength(500);
            b.Property(x => x.EndReason).HasMaxLength(500);
            b.ToTable(t => t.HasCheckConstraint("CK_PatientDoctorAssignments_CareType", "\"CareType\" IN ('OP','IP')"));
            // A doctor holds a patient at most once per care type at any moment (a patient may have several doctors).
            b.HasIndex(x => new { x.HospitalId, x.PatientId, x.DoctorId, x.CareType }).IsUnique().HasFilter("\"EndedAtUtc\" IS NULL AND NOT \"IsDeleted\"");
            b.HasIndex(x => new { x.HospitalId, x.DoctorId, x.EndedAtUtc });
            b.HasIndex(x => new { x.PatientId, x.AssignedAtUtc });
            b.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Doctor>().WithMany().HasForeignKey(x => x.DoctorId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });

        modelBuilder.Entity<Doctor>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.DoctorCode }).IsUnique();
            b.Property(x => x.DoctorCode).HasMaxLength(50).IsRequired();
            b.Property(x => x.Specialization).HasMaxLength(100).IsRequired();
            b.Property(x => x.Qualification).HasMaxLength(150).IsRequired();
            b.Property(x => x.MedicalCouncilRegNo).HasMaxLength(50).IsRequired();
            b.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Doctors_Qualification_NotBlank", "btrim(\"Qualification\") <> ''");
                t.HasCheckConstraint("CK_Doctors_RegNo_NotBlank", "btrim(\"MedicalCouncilRegNo\") <> ''");
            });

            b.HasOne(x => x.Hospital)
                .WithMany(h => h.Doctors)
                .HasForeignKey(x => x.HospitalId)
                .OnDelete(DeleteBehavior.Cascade);

            b.HasOne(x => x.Employee)
                .WithOne(e => e.DoctorProfile)
                .HasForeignKey<Doctor>(x => x.EmployeeId)
                .OnDelete(DeleteBehavior.Cascade);

            b.HasQueryFilter(d => d.HospitalId == _currentUserService.HospitalId && !d.IsDeleted);
        });

        modelBuilder.Entity<DoctorTariffSchedule>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.DoctorId, x.EffectiveFromDate });
            b.HasIndex(x => new { x.DoctorId, x.IsCurrent });
            b.Property(x => x.OpConsultationFee).HasPrecision(10, 2);
            b.Property(x => x.IpVisitFee).HasPrecision(10, 2);
            b.Property(x => x.EmergencyFee).HasPrecision(10, 2);
            b.Property(x => x.HospitalOpSharePercentage).HasPrecision(5, 2);
            b.Property(x => x.HospitalIpSharePercentage).HasPrecision(5, 2);
            b.Property(x => x.HospitalDiagnosticSharePercentage).HasPrecision(5, 2);
            b.Property(x => x.HospitalPharmacySharePercentage).HasPrecision(5, 2);
            b.Property(x => x.OpConsultationDoctorAmount).HasPrecision(10, 2);
            b.Property(x => x.OpConsultationHospitalAmount).HasPrecision(10, 2);
            b.Property(x => x.IpConsultationDoctorAmount).HasPrecision(10, 2);
            b.Property(x => x.IpConsultationHospitalAmount).HasPrecision(10, 2);
            b.Property(x => x.OpServicesSharePercentage).HasPrecision(5, 2);
            b.Property(x => x.IpServicesSharePercentage).HasPrecision(5, 2);
            b.Property(x => x.OpRadiologySharePercentage).HasPrecision(5, 2);
            b.Property(x => x.IpRadiologySharePercentage).HasPrecision(5, 2);
            b.Property(x => x.OpLaboratorySharePercentage).HasPrecision(5, 2);
            b.Property(x => x.IpLaboratorySharePercentage).HasPrecision(5, 2);
            b.Property(x => x.OpPharmacySharePercentage).HasPrecision(5, 2);
            b.Property(x => x.IpPharmacySharePercentage).HasPrecision(5, 2);

            b.HasOne(x => x.Doctor)
                .WithMany(d => d.TariffSchedules)
                .HasForeignKey(x => x.DoctorId)
                .OnDelete(DeleteBehavior.Cascade);

            b.HasQueryFilter(t => t.HospitalId == _currentUserService.HospitalId && !t.IsDeleted);
        });

        modelBuilder.Entity<DoctorWeeklySchedule>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.DoctorId, x.DayOfWeek, x.StartTime });
            b.HasIndex(x => x.HospitalId);

            b.HasOne(x => x.Doctor)
                .WithMany(d => d.WeeklySchedules)
                .HasForeignKey(x => x.DoctorId)
                .OnDelete(DeleteBehavior.Cascade);

            b.HasQueryFilter(s => s.HospitalId == _currentUserService.HospitalId && !s.IsDeleted);
        });

        modelBuilder.Entity<Patient>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.Uhid }).IsUnique();
            b.HasIndex(x => new { x.HospitalId, x.Phone });
            b.HasIndex(x => new { x.HospitalId, x.FullName });
            b.HasIndex(x => new { x.HospitalId, x.CreatedAtUtc });
            b.HasIndex(x => new { x.HospitalId, x.RegisteredDate });
            b.Property(x => x.Uhid).HasMaxLength(50).IsRequired();
            b.Property(x => x.Title).HasMaxLength(10).IsRequired();
            b.Property(x => x.FullName).HasMaxLength(200).IsRequired();
            b.Property(x => x.Phone).HasMaxLength(25).IsRequired();

            b.HasOne(x => x.Hospital)
                .WithMany(h => h.Patients)
                .HasForeignKey(x => x.HospitalId)
                .OnDelete(DeleteBehavior.Cascade);

            b.HasQueryFilter(p => p.HospitalId == _currentUserService.HospitalId && !p.IsDeleted);
        });

        modelBuilder.Entity<Ward>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.WardCode }).IsUnique();
            b.HasIndex(x => new { x.HospitalId, x.Name });
            b.Property(x => x.WardCode).HasMaxLength(50).IsRequired();
            b.Property(x => x.Name).HasMaxLength(100).IsRequired();

            b.HasOne(x => x.Hospital)
                .WithMany(h => h.Wards)
                .HasForeignKey(x => x.HospitalId)
                .OnDelete(DeleteBehavior.Cascade);

            b.HasQueryFilter(w => w.HospitalId == _currentUserService.HospitalId && !w.IsDeleted);
        });

        modelBuilder.Entity<Room>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.RoomNumber }).IsUnique();
            b.HasIndex(x => new { x.HospitalId, x.RoomType });
            b.HasIndex(x => new { x.HospitalId, x.PricingTier });
            b.Property(x => x.RoomNumber).HasMaxLength(50).IsRequired();
            b.Property(x => x.FloorNumber).HasMaxLength(50).IsRequired();
            b.Property(x => x.RoomType).HasMaxLength(50).IsRequired();
            b.Property(x => x.PricingTier).HasMaxLength(50).IsRequired();
            b.Property(x => x.DailyRate).HasPrecision(10, 2);

            b.HasOne(x => x.Hospital)
                .WithMany()
                .HasForeignKey(x => x.HospitalId)
                .OnDelete(DeleteBehavior.Cascade);

            b.HasOne(x => x.AssignedDoctor)
                .WithMany()
                .HasForeignKey(x => x.AssignedDoctorId)
                .OnDelete(DeleteBehavior.SetNull);

            b.HasQueryFilter(r => r.HospitalId == _currentUserService.HospitalId && !r.IsDeleted);
        });

        modelBuilder.Entity<Bed>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.BedNumber }).IsUnique();
            b.HasIndex(x => new { x.HospitalId, x.Status });
            b.Property(x => x.BedNumber).HasMaxLength(50).IsRequired();
            b.Property(x => x.DailyRate).HasPrecision(18, 2);
            b.Property(x => x.CleaningCharge).HasPrecision(18, 2);

            b.HasOne(x => x.Hospital)
                .WithMany(h => h.Beds)
                .HasForeignKey(x => x.HospitalId)
                .OnDelete(DeleteBehavior.Cascade);

            b.HasOne(x => x.Ward)
                .WithMany(w => w.Beds)
                .HasForeignKey(x => x.WardId)
                .OnDelete(DeleteBehavior.Cascade);

            b.HasOne(x => x.Room)
                .WithMany(r => r.Beds)
                .HasForeignKey(x => x.RoomId)
                .OnDelete(DeleteBehavior.SetNull);

            b.HasOne(x => x.CurrentPatient)
                .WithMany()
                .HasForeignKey(x => x.CurrentPatientId)
                .OnDelete(DeleteBehavior.SetNull);

            b.HasQueryFilter(b => b.HospitalId == _currentUserService.HospitalId && !b.IsDeleted);
        });

        modelBuilder.Entity<MedicineCategory>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.ParentCategoryId, x.Name });
            b.Property(x => x.Name).HasMaxLength(100).IsRequired();
            b.Property(x => x.Description).HasMaxLength(300);
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });
        modelBuilder.Entity<PharmacyManufacturer>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.Name });
            b.Property(x => x.Name).HasMaxLength(150).IsRequired();
            b.Property(x => x.ContactPerson).HasMaxLength(100);
            b.Property(x => x.Phone).HasMaxLength(30);
            b.Property(x => x.Address).HasMaxLength(300);
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });
        modelBuilder.Entity<PharmacySupplier>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.Name });
            b.Property(x => x.Name).HasMaxLength(150).IsRequired();
            b.Property(x => x.ContactPerson).HasMaxLength(100);
            b.Property(x => x.Phone).HasMaxLength(30);
            b.Property(x => x.Email).HasMaxLength(150);
            b.Property(x => x.Address).HasMaxLength(300);
            b.Property(x => x.GstNumber).HasMaxLength(30);
            b.Property(x => x.DrugLicenceNumber).HasMaxLength(50);
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });

        modelBuilder.Entity<Medicine>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.MedicineCode }).IsUnique();
            b.Property(x => x.MedicineCode).HasMaxLength(50).IsRequired();
            b.Property(x => x.Name).HasMaxLength(200).IsRequired();
            b.Property(x => x.StorageFloor).HasMaxLength(40);
            b.Property(x => x.StorageRack).HasMaxLength(40);
            b.Property(x => x.StorageBox).HasMaxLength(40);
            b.Property(x => x.UnitPrice).HasPrecision(18, 2).HasDefaultValue(0.00m);

            b.HasOne(x => x.Hospital)
                .WithMany(h => h.Medicines)
                .HasForeignKey(x => x.HospitalId)
                .OnDelete(DeleteBehavior.Cascade);

            b.HasQueryFilter(m => m.HospitalId == _currentUserService.HospitalId && !m.IsDeleted);
        });

        modelBuilder.Entity<Admission>(b =>
        {
            b.Property(x => x.Version).IsRowVersion();
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.AdmissionNumber }).IsUnique();
            b.HasIndex(x => new { x.HospitalId, x.Status });
            b.HasIndex(x => new { x.HospitalId, x.BedId, x.Status });
            b.Property(x => x.AdmissionNumber).HasMaxLength(50).IsRequired();
            b.Property(x => x.DailyRoomRate).HasPrecision(18, 2);
            b.Property(x => x.DoctorIpVisitFee).HasPrecision(18, 2);
            b.Property(x => x.RoomChargesTotal).HasPrecision(18, 2);
            b.Property(x => x.DoctorChargesTotal).HasPrecision(18, 2);
            b.Property(x => x.OtChargesTotal).HasPrecision(18, 2);
            b.Property(x => x.IcuChargesTotal).HasPrecision(18, 2);
            b.Property(x => x.OtherChargesTotal).HasPrecision(18, 2);
            b.Property(x => x.GrossTotal).HasPrecision(18, 2);
            b.Property(x => x.DiscountAmount).HasPrecision(18, 2);
            b.Property(x => x.TaxAmount).HasPrecision(18, 2);
            b.Property(x => x.NetTotal).HasPrecision(18, 2);
            b.Property(x => x.AdvancePaid).HasPrecision(18, 2);
            b.Property(x => x.BalanceDue).HasPrecision(18, 2);

            b.HasOne(x => x.Hospital).WithMany().HasForeignKey(x => x.HospitalId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Patient).WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Doctor).WithMany().HasForeignKey(x => x.DoctorId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Room).WithMany().HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Bed).WithMany().HasForeignKey(x => x.BedId).OnDelete(DeleteBehavior.Cascade);

            b.HasQueryFilter(a => a.HospitalId == _currentUserService.HospitalId && !a.IsDeleted);
        });

        modelBuilder.Entity<AdmissionBedStay>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.AdmissionId, x.FromUtc });
            b.HasIndex(x => x.HospitalId);
            b.Property(x => x.BedNumber).HasMaxLength(50).IsRequired();
            b.Property(x => x.WardName).HasMaxLength(100);
            b.Property(x => x.RoomLabel).HasMaxLength(150);
            b.Property(x => x.DailyRate).HasPrecision(10, 2);
            b.HasOne(x => x.Admission).WithMany(a => a.BedStays).HasForeignKey(x => x.AdmissionId).OnDelete(DeleteBehavior.Cascade);
            b.HasQueryFilter(c => c.HospitalId == _currentUserService.HospitalId && !c.IsDeleted);
        });

        modelBuilder.Entity<AdmissionCharge>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.AdmissionId, x.Category });
            b.HasIndex(x => x.HospitalId);
            b.Property(x => x.Category).HasMaxLength(50).IsRequired();
            b.Property(x => x.Description).HasMaxLength(255).IsRequired();
            b.Property(x => x.UnitPrice).HasPrecision(10, 2);
            b.Property(x => x.TotalPrice).HasPrecision(12, 2);

            b.HasOne(x => x.Admission)
                .WithMany(a => a.Charges)
                .HasForeignKey(x => x.AdmissionId)
                .OnDelete(DeleteBehavior.Cascade);

            b.HasQueryFilter(c => c.HospitalId == _currentUserService.HospitalId && !c.IsDeleted);
        });

        modelBuilder.Entity<AdmissionPayment>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => x.AdmissionId);
            b.HasIndex(x => x.HospitalId);
            b.HasIndex(x => new { x.HospitalId, x.ReceiptNumber }).IsUnique();
            b.Property(x => x.Amount).HasPrecision(12, 2);
            b.Property(x => x.PaymentMode).HasMaxLength(50).IsRequired();
            b.Property(x => x.ReceiptNumber).HasMaxLength(50).IsRequired();

            b.HasOne(x => x.Admission)
                .WithMany(a => a.Payments)
                .HasForeignKey(x => x.AdmissionId)
                .OnDelete(DeleteBehavior.Cascade);

            b.HasQueryFilter(p => p.HospitalId == _currentUserService.HospitalId && !p.IsDeleted);
        });

        modelBuilder.Entity<SubscriptionPlan>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => x.Code).IsUnique();
            b.Property(x => x.Code).HasMaxLength(50).IsRequired();
            b.Property(x => x.Name).HasMaxLength(100).IsRequired();
            b.Property(x => x.BillingCycle).HasMaxLength(50).IsRequired();
            b.Property(x => x.Price).HasPrecision(12, 2);
        });

        modelBuilder.Entity<HospitalSubscription>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => x.HospitalId).IsUnique();
            b.HasIndex(x => x.Status);
            b.Property(x => x.Status).HasMaxLength(30).IsRequired();
            b.Property(x => x.PlanName).HasMaxLength(100).IsRequired();
            b.Property(x => x.LastPaymentAmount).HasPrecision(12, 2);

            b.HasOne(x => x.Hospital)
                .WithOne(h => h.Subscription)
                .HasForeignKey<HospitalSubscription>(x => x.HospitalId)
                .OnDelete(DeleteBehavior.Cascade);

            b.HasOne(x => x.Plan)
                .WithMany(p => p.HospitalSubscriptions)
                .HasForeignKey(x => x.PlanId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<HospitalSubscriptionHistory>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => x.HospitalSubscriptionId);
            b.HasIndex(x => x.HospitalId);
            b.Property(x => x.ActionType).HasMaxLength(50).IsRequired();
            b.Property(x => x.PlanName).HasMaxLength(100).IsRequired();
            b.Property(x => x.AmountPaid).HasPrecision(12, 2);
            b.Property(x => x.PaymentMethod).HasMaxLength(50).IsRequired();
            b.Property(x => x.ChangedBy).HasMaxLength(100).IsRequired();

            b.HasOne(x => x.HospitalSubscription)
                .WithMany(s => s.History)
                .HasForeignKey(x => x.HospitalSubscriptionId)
                .OnDelete(DeleteBehavior.Cascade);

            b.HasOne(x => x.Hospital)
                .WithMany(h => h.SubscriptionHistories)
                .HasForeignKey(x => x.HospitalId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Appointment>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.AppointmentDate });
            b.HasIndex(x => new { x.HospitalId, x.DoctorId, x.AppointmentDate, x.TokenNumber }).IsUnique();
            b.Property(x => x.ConsultationFee).HasPrecision(18, 2);
            b.Property(x => x.PaymentReference).HasMaxLength(100);
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });

        modelBuilder.Entity<ClinicalConsultation>(b =>
        {
            b.Property(x => x.MedicinesJson).HasColumnType("jsonb");
            b.Property(x => x.Kind).HasMaxLength(40).IsRequired();
            b.HasIndex(x => new { x.HospitalId, x.AdmissionId }).IsUnique().HasFilter("\"Kind\" = 'Discharge summary' AND \"IsDeleted\" = false");
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.ConsultationDate });
            b.HasIndex(x => new { x.HospitalId, x.PatientId });
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });

        modelBuilder.Entity<Prescription>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.PrescriptionNumber }).IsUnique();
            b.HasIndex(x => new { x.HospitalId, x.Status });
            b.HasIndex(x => new { x.HospitalId, x.PatientId });
            b.HasIndex(x => x.AdmissionId);
            b.Property(x => x.TotalAmount).HasPrecision(18, 2);
            b.HasMany(x => x.Items).WithOne(i => i.Prescription).HasForeignKey(i => i.PrescriptionId).OnDelete(DeleteBehavior.Cascade);
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });

        modelBuilder.Entity<PrescriptionItem>(b =>
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.UnitPrice).HasPrecision(18, 2);
            b.Property(x => x.LineTotal).HasPrecision(18, 2);
        });

        modelBuilder.Entity<OpInvoice>(b =>
        {
            b.Property(x => x.Version).IsRowVersion();
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.InvoiceNumber }).IsUnique();
            b.HasIndex(x => new { x.HospitalId, x.InvoiceDate });
            b.Property(x => x.DiscountAuthorityName).HasMaxLength(120);
            b.Property(x => x.DiscountPercent).HasPrecision(5, 2);
            b.Property(x => x.AdvanceHeld).HasPrecision(18, 2);
            b.Property(x => x.GrossSubtotal).HasPrecision(18, 2);
            b.Property(x => x.DiscountAmount).HasPrecision(18, 2);
            b.Property(x => x.NetTotal).HasPrecision(18, 2);
            b.Property(x => x.TotalPaid).HasPrecision(18, 2);
            b.Property(x => x.BalanceDue).HasPrecision(18, 2);
            b.HasMany(x => x.Lines).WithOne(l => l.Invoice).HasForeignKey(l => l.InvoiceId).OnDelete(DeleteBehavior.Cascade);
            b.Property(x => x.DiscountReason).HasMaxLength(500);
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });

        modelBuilder.Entity<NursingEntry>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.AdmissionId, x.RecordedAtUtc });
            b.Property(x => x.Kind).HasMaxLength(80).IsRequired();
            b.Property(x => x.Text).HasMaxLength(4000).IsRequired();
            b.Property(x => x.NurseName).HasMaxLength(200).IsRequired();
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });
        modelBuilder.Entity<CareTask>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.AdmissionId });
            b.Property(x => x.Name).HasMaxLength(300).IsRequired();
            b.Property(x => x.AssigneeName).HasMaxLength(200).IsRequired();
            b.Property(x => x.Priority).HasMaxLength(20).IsRequired();
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });
        modelBuilder.Entity<NurseAssignment>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.AdmissionId }).IsUnique();
            b.Property(x => x.NurseName).HasMaxLength(200).IsRequired();
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });
        modelBuilder.Entity<PatientVital>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.PatientId, x.RecordedAtUtc });
            b.HasIndex(x => new { x.HospitalId, x.RecordedAtUtc });
            b.Property(x => x.PatientName).HasMaxLength(200).IsRequired();
            b.Property(x => x.PatientType).HasMaxLength(4).IsRequired();
            b.Property(x => x.FloorName).HasMaxLength(100);
            b.Property(x => x.NurseName).HasMaxLength(200).IsRequired();
            b.Property(x => x.TemperatureC).HasPrecision(4, 1);
            b.Property(x => x.WeightKg).HasPrecision(5, 1);
            b.Property(x => x.HeightCm).HasPrecision(5, 1);
            b.Property(x => x.BloodSugar).HasPrecision(6, 1);
            b.Property(x => x.Notes).HasMaxLength(1000);
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });
        modelBuilder.Entity<VitalsRequest>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.Status, x.AssignedNurseEmployeeId });
            b.HasIndex(x => new { x.HospitalId, x.PatientId, x.Status });
            b.Property(x => x.PatientName).HasMaxLength(200).IsRequired();
            b.Property(x => x.PatientType).HasMaxLength(4).IsRequired();
            b.Property(x => x.AssignedNurseName).HasMaxLength(200).IsRequired();
            b.Property(x => x.Status).HasMaxLength(20).IsRequired();
            b.Property(x => x.Note).HasMaxLength(500);
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });
        modelBuilder.Entity<PatientAssignment>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.AppointmentId }).IsUnique().HasFilter("\"AppointmentId\" IS NOT NULL AND \"IsDeleted\" = false");
            b.HasIndex(x => new { x.HospitalId, x.AdmissionId }).IsUnique().HasFilter("\"AdmissionId\" IS NOT NULL AND \"IsDeleted\" = false");
            b.HasIndex(x => new { x.HospitalId, x.DoctorId, x.AssignedAtUtc });
            b.HasIndex(x => new { x.HospitalId, x.NurseEmployeeId });
            b.HasIndex(x => new { x.HospitalId, x.PatientId });
            b.Property(x => x.PatientName).HasMaxLength(200).IsRequired();
            b.Property(x => x.PatientType).HasMaxLength(4).IsRequired();
            b.Property(x => x.DoctorName).HasMaxLength(200);
            b.Property(x => x.NurseName).HasMaxLength(200);
            b.Property(x => x.Note).HasMaxLength(500);
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });
        modelBuilder.Entity<NursingServiceRequest>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.RequestKey });
            b.HasIndex(x => new { x.HospitalId, x.PatientId, x.CreatedAtUtc });
            b.Property(x => x.PatientName).HasMaxLength(200).IsRequired();
            b.Property(x => x.PatientType).HasMaxLength(4).IsRequired();
            b.Property(x => x.Category).HasMaxLength(100).IsRequired();
            b.Property(x => x.ServiceName).HasMaxLength(300).IsRequired();
            b.Property(x => x.UnitPrice).HasPrecision(18, 2);
            b.Property(x => x.Total).HasPrecision(18, 2);
            b.Property(x => x.NurseName).HasMaxLength(200).IsRequired();
            b.Property(x => x.FloorName).HasMaxLength(100);
            b.Property(x => x.Note).HasMaxLength(500);
            b.Property(x => x.DiagnosticOrderIds).HasColumnType("uuid[]");
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });
        modelBuilder.Entity<Indent>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.IndentNumber }).IsUnique();
            b.HasIndex(x => new { x.HospitalId, x.Department, x.Status });
            b.Property(x => x.IndentNumber).HasMaxLength(40).IsRequired();
            b.Property(x => x.Department).HasMaxLength(30).IsRequired();
            b.Property(x => x.Item).HasMaxLength(200).IsRequired();
            b.Property(x => x.Reference).HasMaxLength(200).IsRequired();
            b.Property(x => x.Status).HasMaxLength(20).IsRequired();
            b.ToTable(t => t.HasCheckConstraint("CK_Indents_Quantity", "\"Quantity\" BETWEEN 1 AND 999"));
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });
        modelBuilder.Entity<HospitalListItem>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.Kind, x.Name }).IsUnique().HasFilter("\"IsDeleted\" = false");
            b.Property(x => x.Kind).HasMaxLength(20).IsRequired();
            b.Property(x => x.Name).HasMaxLength(80).IsRequired();
            b.Property(x => x.Department).HasMaxLength(80);
            b.Property(x => x.Module).HasMaxLength(40);
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });
        modelBuilder.Entity<BillableService>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.Category, x.Name }).IsUnique().HasFilter("\"IsDeleted\" = false");
            b.HasIndex(x => x.HospitalId).IsUnique().HasFilter("\"IsRegistrationFee\" = true AND \"IsDeleted\" = false").HasDatabaseName("IX_BillableServices_HospitalId_RegistrationFee");
            b.Property(x => x.Name).HasMaxLength(150).IsRequired();
            b.Property(x => x.Category).HasMaxLength(80).IsRequired();
            b.Property(x => x.Price).HasPrecision(18, 2);
            b.ToTable(t => t.HasCheckConstraint("CK_BillableServices_Price", "\"Price\" >= 0"));
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });
        modelBuilder.Entity<DiscountAuthority>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.Name }).IsUnique();
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.Property(x => x.Email).HasMaxLength(200);
            b.Property(x => x.Description).HasMaxLength(500);
            b.Property(x => x.Percentage).HasPrecision(5, 2);
            b.ToTable(t => t.HasCheckConstraint("CK_DiscountAuthorities_Percentage", "\"Percentage\" >= 0 AND \"Percentage\" <= 100"));
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });
        modelBuilder.Entity<DailyClosing>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.ClosingDate, x.Revision }).IsUnique();
            b.Property(x => x.Incoming).HasPrecision(18, 2);
            b.Property(x => x.Outgoing).HasPrecision(18, 2);
            b.Property(x => x.Billed).HasPrecision(18, 2);
            b.Property(x => x.ModesJson).HasColumnType("jsonb").IsRequired();
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });
        modelBuilder.Entity<ReferralDoctor>(b =>
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(150).IsRequired();
            b.Property(x => x.Phone).HasMaxLength(15).IsRequired();
            b.Property(x => x.Kind).HasMaxLength(20).IsRequired();
            b.Property(x => x.Value).HasPrecision(18, 2);
            b.Property(x => x.OpConsultationSharePercentage).HasPrecision(18, 2);
            b.Property(x => x.OpConsultationAmount).HasPrecision(18, 2);
            b.Property(x => x.OpHospitalSharePercentage).HasPrecision(18, 2);
            b.Property(x => x.OpHospitalAmount).HasPrecision(18, 2);
            b.Property(x => x.IpConsultationSharePercentage).HasPrecision(18, 2);
            b.Property(x => x.IpConsultationAmount).HasPrecision(18, 2);
            b.Property(x => x.IpHospitalSharePercentage).HasPrecision(18, 2);
            b.Property(x => x.IpHospitalAmount).HasPrecision(18, 2);
            b.Property(x => x.OpServicesSharePercentage).HasPrecision(18, 2);
            b.Property(x => x.IpServicesSharePercentage).HasPrecision(18, 2);
            b.Property(x => x.OpRadiologySharePercentage).HasPrecision(18, 2);
            b.Property(x => x.IpRadiologySharePercentage).HasPrecision(18, 2);
            b.Property(x => x.OpLaboratorySharePercentage).HasPrecision(18, 2);
            b.Property(x => x.IpLaboratorySharePercentage).HasPrecision(18, 2);
            b.Property(x => x.OpPharmacySharePercentage).HasPrecision(18, 2);
            b.Property(x => x.IpPharmacySharePercentage).HasPrecision(18, 2);
            b.Property(x => x.AadhaarNumber).HasMaxLength(12);
            b.Property(x => x.PanNumber).HasMaxLength(10);
            b.Property(x => x.BankName).HasMaxLength(100);
            b.Property(x => x.BankAccountNumber).HasMaxLength(18);
            b.Property(x => x.BankIfsc).HasMaxLength(11);
            b.Property(x => x.CertificateFileKeys).HasColumnType("text[]");
            b.Property(x => x.BankDetailFileKeys).HasColumnType("text[]");
            b.Property(x => x.Notes).HasMaxLength(500).IsRequired();
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });
        modelBuilder.Entity<Vendor>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.Name }).IsUnique();
            b.Property(x => x.Name).HasMaxLength(150).IsRequired();
            b.Property(x => x.Phone).HasMaxLength(15).IsRequired();
            b.Property(x => x.Category).HasMaxLength(100).IsRequired();
            b.Property(x => x.Address).HasMaxLength(300).IsRequired();
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });
        modelBuilder.Entity<VendorPayable>(b =>
        {
            b.Property(x => x.Version).IsRowVersion();
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.PayableNumber }).IsUnique();
            b.HasIndex(x => new { x.HospitalId, x.VendorId, x.Reference }).IsUnique();
            b.Property(x => x.PayableNumber).HasMaxLength(40).IsRequired();
            b.Property(x => x.Reference).HasMaxLength(100).IsRequired();
            b.Property(x => x.Priority).HasMaxLength(20).IsRequired();
            b.Property(x => x.Note).HasMaxLength(1000).IsRequired();
            b.Property(x => x.Total).HasPrecision(18, 2);
            b.Property(x => x.PaidTotal).HasPrecision(18, 2);
            b.ToTable(t => t.HasCheckConstraint("CK_VendorPayables_Total", "\"Total\" > 0 AND \"DueDate\" >= \"BillDate\""));
            b.HasOne(x => x.Vendor).WithMany().HasForeignKey(x => x.VendorId).OnDelete(DeleteBehavior.Restrict);
            b.HasMany(x => x.Payments).WithOne().HasForeignKey(x => x.VendorPayableId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });
        modelBuilder.Entity<DoctorEarning>(b =>
        {
            b.Property(x => x.Version).IsRowVersion();
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.EarningNumber }).IsUnique();
            b.HasIndex(x => new { x.HospitalId, x.SourceNumber }).IsUnique();
            b.Property(x => x.EarningNumber).HasMaxLength(40).IsRequired();
            b.Property(x => x.SourceNumber).HasMaxLength(40).IsRequired();
            b.Property(x => x.SourceType).HasMaxLength(30).IsRequired();
            b.Property(x => x.DoctorName).HasMaxLength(200).IsRequired();
            b.Property(x => x.Breakdown).HasMaxLength(200).IsRequired();
            b.Property(x => x.Total).HasPrecision(18, 2);
            b.Property(x => x.PaidTotal).HasPrecision(18, 2);
            b.ToTable(t => t.HasCheckConstraint("CK_DoctorEarnings_Total", "\"Total\" > 0"));
            b.HasMany(x => x.Payments).WithOne().HasForeignKey(x => x.DoctorEarningId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });
        modelBuilder.Entity<PayoutEntry>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.RecipientType, x.RecipientId, x.PaymentRefId, x.Category }).IsUnique();
            b.HasIndex(x => new { x.HospitalId, x.RecipientType, x.RecipientId, x.SettlementId });
            b.HasIndex(x => new { x.HospitalId, x.RecipientType, x.CollectedAtUtc });
            b.Property(x => x.RecipientType).HasMaxLength(10).IsRequired();
            b.Property(x => x.RecipientName).HasMaxLength(200).IsRequired();
            b.Property(x => x.SourceType).HasMaxLength(20).IsRequired();
            b.Property(x => x.BillNumber).HasMaxLength(40).IsRequired();
            b.Property(x => x.PatientName).HasMaxLength(200).IsRequired();
            b.Property(x => x.PatientUhid).HasMaxLength(40).IsRequired();
            b.Property(x => x.PatientType).HasMaxLength(2).IsRequired();
            b.Property(x => x.Category).HasMaxLength(30).IsRequired();
            b.Property(x => x.BilledAmount).HasPrecision(18, 2);
            b.Property(x => x.RecipientAmount).HasPrecision(18, 2);
            b.Property(x => x.HospitalAmount).HasPrecision(18, 2);
            b.Property(x => x.RecipientPercent).HasPrecision(5, 2);
            b.Property(x => x.HospitalPercent).HasPrecision(5, 2);
            b.ToTable(t =>
            {
                t.HasCheckConstraint("CK_PayoutEntries_Type", "\"RecipientType\" IN ('Doctor','Referral')");
                t.HasCheckConstraint("CK_PayoutEntries_Amounts", "\"RecipientAmount\" >= 0 AND \"HospitalAmount\" >= 0 AND \"BilledAmount\" >= 0");
            });
            b.HasOne(x => x.Settlement).WithMany().HasForeignKey(x => x.SettlementId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });
        modelBuilder.Entity<PayoutSettlement>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.SettlementNumber }).IsUnique();
            b.HasIndex(x => new { x.HospitalId, x.RecipientType, x.SettledAtUtc });
            b.Property(x => x.SettlementNumber).HasMaxLength(40).IsRequired();
            b.Property(x => x.RecipientType).HasMaxLength(10).IsRequired();
            b.Property(x => x.RecipientName).HasMaxLength(200).IsRequired();
            b.Property(x => x.PaymentMode).HasMaxLength(20).IsRequired();
            b.Property(x => x.Remarks).HasMaxLength(500).IsRequired();
            b.Property(x => x.SettledByName).HasMaxLength(100).IsRequired();
            b.Property(x => x.Amount).HasPrecision(18, 2);
            b.Property(x => x.BilledAmount).HasPrecision(18, 2);
            b.Property(x => x.HospitalAmount).HasPrecision(18, 2);
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });
        modelBuilder.Entity<PayoutCollectionMark>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.RefId }).IsUnique();
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });
        modelBuilder.Entity<OperationsPayment>(b =>
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Amount).HasPrecision(18, 2);
            b.Property(x => x.Mode).HasMaxLength(20).IsRequired();
            b.Property(x => x.Reference).HasMaxLength(100).IsRequired();
            b.ToTable(t =>
            {
                t.HasCheckConstraint("CK_OperationsPayments_Amount", "\"Amount\" > 0");
                t.HasCheckConstraint("CK_OperationsPayments_OneAccount", "(\"VendorPayableId\" IS NULL) <> (\"DoctorEarningId\" IS NULL)");
            });
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });
        modelBuilder.Entity<Notification>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.CreatedAtUtc });
            b.HasIndex(x => new { x.EntityType, x.EntityId });
            b.HasIndex(x => new { x.HospitalId, x.CreatedXid });
            b.Property(x => x.CreatedXid).ValueGeneratedOnAdd().HasDefaultValueSql("txid_current()");
            b.Property(x => x.MenuKey).HasMaxLength(60).IsRequired();
            b.Property(x => x.Module).HasMaxLength(80).IsRequired();
            b.Property(x => x.Title).HasMaxLength(200).IsRequired();
            b.Property(x => x.Message).HasMaxLength(1000).IsRequired();
            b.Property(x => x.EntityType).HasMaxLength(80);
            b.Property(x => x.EntityId).HasMaxLength(120);
            b.Property(x => x.Link).HasMaxLength(300);
            b.Property(x => x.ActorName).HasMaxLength(200);
        });
        modelBuilder.Entity<NotificationRead>(b =>
        {
            b.HasKey(x => new { x.NotificationId, x.UserId });
            b.HasIndex(x => x.UserId);
            b.HasOne<Notification>().WithMany().HasForeignKey(x => x.NotificationId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<NotificationReadMark>(b =>
        {
            b.HasKey(x => new { x.UserId, x.MenuKey });
            b.Property(x => x.MenuKey).HasMaxLength(60);
        });
        modelBuilder.Entity<NotificationUnreadException>(b =>
        {
            b.HasKey(x => new { x.UserId, x.NotificationId });
            b.HasOne<Notification>().WithMany().HasForeignKey(x => x.NotificationId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => x.NotificationId);
        });
        modelBuilder.Entity<NotificationCompactionState>(b =>
        {
            b.HasKey(x => x.UserId);
            b.Property(x => x.LastOutcome).HasMaxLength(60);
            b.HasIndex(x => x.LastRunUtc);
        });
        modelBuilder.Entity<Floor>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.HospitalId, x.Id });
            b.HasIndex(x => new { x.HospitalId, x.Name }).IsUnique().HasFilter("\"IsDeleted\" = false");
            b.Property(x => x.Name).HasMaxLength(100).IsRequired();
            b.Property(x => x.Description).HasMaxLength(500);
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });
        modelBuilder.Entity<FloorDuty>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.FloorId, x.StartedAtUtc });
            b.HasIndex(x => new { x.HospitalId, x.FloorId }).IsUnique().HasFilter("\"EndedAtUtc\" IS NULL AND \"IsDeleted\" = false").HasDatabaseName("IX_FloorDuties_OneOpenPerFloor");
            b.Property(x => x.FloorName).HasMaxLength(100).IsRequired();
            b.Property(x => x.NurseName).HasMaxLength(200).IsRequired();
            b.Property(x => x.StartedByName).HasMaxLength(200);
            b.Property(x => x.EndedByName).HasMaxLength(200);
            b.Property(x => x.HandedOverToName).HasMaxLength(200);
            b.Property(x => x.ReceivedNotes).HasMaxLength(2000);
            b.Property(x => x.HandoverNotes).HasMaxLength(2000);
            b.Property(x => x.PendingTasks).HasMaxLength(2000);
            b.HasOne<Floor>().WithMany().HasForeignKey(x => new { x.HospitalId, x.FloorId }).HasPrincipalKey(f => new { f.HospitalId, f.Id }).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });
        modelBuilder.Entity<WorkTask>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.TaskNumber }).IsUnique();
            b.HasIndex(x => new { x.HospitalId, x.EmployeeId, x.Status });
            b.Property(x => x.TaskNumber).HasMaxLength(40).IsRequired();
            b.Property(x => x.Title).HasMaxLength(200).IsRequired();
            b.Property(x => x.EmployeeName).HasMaxLength(200).IsRequired();
            b.Property(x => x.Floor).HasMaxLength(100).IsRequired();
            b.Property(x => x.Priority).HasMaxLength(20).IsRequired();
            b.Property(x => x.Status).HasMaxLength(20).IsRequired();
            b.Property(x => x.Note).HasMaxLength(1000).IsRequired();
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });
        modelBuilder.Entity<RegisterRecord>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.RecordNumber }).IsUnique();
            b.HasIndex(x => new { x.HospitalId, x.Module, x.Status });
            b.HasIndex(x => new { x.HospitalId, x.PatientId });
            b.Property(x => x.RecordNumber).HasMaxLength(40).IsRequired();
            b.Property(x => x.Module).HasMaxLength(40).IsRequired();
            b.Property(x => x.Status).HasMaxLength(30).IsRequired();
            b.Property(x => x.FieldsJson).HasColumnType("jsonb").IsRequired();
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });
        modelBuilder.Entity<EquipmentCheck>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.RegisterRecordId, x.CheckDate }).IsUnique();
            b.Property(x => x.Note).HasMaxLength(500).IsRequired();
            b.Property(x => x.PhotoKey).HasMaxLength(500).IsRequired();
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });
        modelBuilder.Entity<MembershipPlan>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.Name }).IsUnique();
            b.Property(x => x.Name).HasMaxLength(100).IsRequired();
            b.Property(x => x.DiscountPercent).HasPrecision(5, 2);
            b.Property(x => x.PurchaseFee).HasPrecision(18, 2);
            b.Property(x => x.RenewalFee).HasPrecision(18, 2);
            b.ToTable(t =>
            {
                t.HasCheckConstraint("CK_MembershipPlans_Months", "\"Months\" BETWEEN 1 AND 60");
                t.HasCheckConstraint("CK_MembershipPlans_Discount", "\"DiscountPercent\" BETWEEN 0 AND 100");
                t.HasCheckConstraint("CK_MembershipPlans_Fees", "\"PurchaseFee\" >= 0 AND \"RenewalFee\" >= 0");
            });
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });
        modelBuilder.Entity<PatientMembership>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.MembershipNumber }).IsUnique();
            b.HasIndex(x => new { x.HospitalId, x.PatientId, x.MembershipPlanId });
            b.Property(x => x.MembershipNumber).HasMaxLength(40).IsRequired();
            b.Property(x => x.PlanName).HasMaxLength(100).IsRequired();
            b.Property(x => x.PurchaseType).HasMaxLength(20).IsRequired();
            b.Property(x => x.PaymentMode).HasMaxLength(20).IsRequired();
            b.Property(x => x.PaymentReference).HasMaxLength(100).IsRequired();
            b.Property(x => x.DiscountPercent).HasPrecision(5, 2);
            b.Property(x => x.Fee).HasPrecision(18, 2);
            b.ToTable(t => t.HasCheckConstraint("CK_PatientMemberships_Period", "\"EndDate\" > \"StartDate\""));
            b.HasOne(x => x.Patient).WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });
        modelBuilder.Entity<HousekeepingTask>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.TaskNumber }).IsUnique();
            b.HasIndex(x => new { x.HospitalId, x.Status });
            b.HasIndex(x => new { x.HospitalId, x.BedId, x.CleaningCycle }).IsUnique().HasFilter("\"BedId\" IS NOT NULL");
            b.Property(x => x.TaskNumber).HasMaxLength(40).IsRequired();
            b.Property(x => x.Area).HasMaxLength(120).IsRequired();
            b.Property(x => x.Kind).HasMaxLength(40).IsRequired();
            b.Property(x => x.Priority).HasMaxLength(20).IsRequired();
            b.Property(x => x.AssigneeName).HasMaxLength(200).IsRequired();
            b.Property(x => x.Status).HasMaxLength(20).IsRequired();
            b.Property(x => x.BeforePhotoKey).HasMaxLength(500);
            b.Property(x => x.AfterPhotoKey).HasMaxLength(500);
            b.Property(x => x.BeforePhotoName).HasMaxLength(120);
            b.Property(x => x.AfterPhotoName).HasMaxLength(120);
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });

        modelBuilder.Entity<MedicineBatch>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.MedicineId, x.BatchNumber }).IsUnique();
            b.HasIndex(x => new { x.HospitalId, x.ExpiryDate });
            b.Property(x => x.BatchNumber).HasMaxLength(60).IsRequired();
            b.Property(x => x.Category).HasMaxLength(60).IsRequired();
            b.Property(x => x.Supplier).HasMaxLength(200);
            b.Property(x => x.Rate).HasPrecision(18, 2);
            b.ToTable(t => t.HasCheckConstraint("CK_MedicineBatches_Quantity", "\"Quantity\" >= 0"));
            b.HasOne(x => x.Medicine).WithMany().HasForeignKey(x => x.MedicineId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });

        modelBuilder.Entity<PharmacySale>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.SaleNumber }).IsUnique();
            b.HasIndex(x => new { x.HospitalId, x.SoldAtUtc });
            b.Property(x => x.SaleNumber).HasMaxLength(40).IsRequired();
            b.Property(x => x.PrescriptionReference).HasMaxLength(200).IsRequired();
            b.Property(x => x.PaymentMode).HasMaxLength(20).IsRequired();
            b.Property(x => x.PaymentReference).HasMaxLength(100).IsRequired();
            b.Property(x => x.CustomerPhone).HasMaxLength(20);
            b.Property(x => x.DiscountReason).HasMaxLength(500);
            b.Property(x => x.Subtotal).HasPrecision(18, 2);
            b.Property(x => x.DiscountAmount).HasPrecision(18, 2);
            b.Property(x => x.Total).HasPrecision(18, 2);
            b.HasMany(x => x.Lines).WithOne(l => l.Sale).HasForeignKey(l => l.SaleId).OnDelete(DeleteBehavior.Restrict);
            b.HasMany(x => x.Returns).WithOne(r => r.Sale).HasForeignKey(r => r.SaleId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });

        modelBuilder.Entity<PharmacySaleLine>(b =>
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Rate).HasPrecision(18, 2);
            b.Property(x => x.MedicineName).HasMaxLength(200).IsRequired();
            b.Property(x => x.BatchNumber).HasMaxLength(60).IsRequired();
            b.ToTable(t => t.HasCheckConstraint("CK_PharmacySaleLines_Returned", "\"ReturnedQuantity\" >= 0 AND \"ReturnedQuantity\" <= \"Quantity\""));
            b.HasOne(x => x.Batch).WithMany().HasForeignKey(x => x.BatchId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });

        modelBuilder.Entity<PharmacyReturn>(b =>
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Reason).HasMaxLength(500).IsRequired();
            b.HasOne(x => x.SaleLine).WithMany().HasForeignKey(x => x.SaleLineId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });

        modelBuilder.Entity<OpInvoicePayment>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.ReceiptNumber }).IsUnique();
            b.HasIndex(x => new { x.HospitalId, x.PaymentDate });
            b.Property(x => x.ReceiptNumber).HasMaxLength(40).IsRequired();
            b.Property(x => x.PaymentMode).HasMaxLength(30).IsRequired();
            b.Property(x => x.PaymentReference).HasMaxLength(120);
            b.Property(x => x.Amount).HasPrecision(18, 2);
            b.HasOne(x => x.Invoice).WithMany(i => i.Payments).HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });

        modelBuilder.Entity<OpInvoiceLine>(b =>
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Price).HasPrecision(18, 2);
            b.Property(x => x.LineTotal).HasPrecision(18, 2);
        });

        TenantModelRules.Apply(modelBuilder);
    }

    private void ConfigureAccessControl(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Permission>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => x.Code).IsUnique();
            b.Property(x => x.Code).HasMaxLength(100).IsRequired();
            b.Property(x => x.Module).HasMaxLength(60).IsRequired();
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.Property(x => x.Description).HasMaxLength(300);
        });

        modelBuilder.Entity<Role>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.HospitalId, x.Id });
            b.HasIndex(x => new { x.HospitalId, x.NormalizedName }).IsUnique().HasFilter("\"IsDeleted\" = false");
            b.Property(x => x.Name).HasMaxLength(100).IsRequired();
            b.Property(x => x.NormalizedName).HasMaxLength(100).IsRequired();
            b.Property(x => x.Description).HasMaxLength(300);
            b.Property(x => x.RowVersion).IsRowVersion();
            b.HasOne(x => x.Hospital).WithMany().HasForeignKey(x => x.HospitalId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(r => r.HospitalId == _currentUserService.HospitalId && !r.IsDeleted);
        });

        modelBuilder.Entity<RolePermission>(b =>
        {
            b.HasKey(x => new { x.RoleId, x.PermissionId });
            b.HasIndex(x => new { x.HospitalId, x.RoleId });
            b.HasOne(x => x.Role).WithMany(r => r.Permissions)
                .HasForeignKey(x => new { x.HospitalId, x.RoleId })
                .HasPrincipalKey(r => new { r.HospitalId, r.Id })
                .OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Permission).WithMany().HasForeignKey(x => x.PermissionId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId);
        });

        modelBuilder.Entity<UserRole>(b =>
        {
            b.HasKey(x => new { x.UserId, x.RoleId });
            b.HasIndex(x => new { x.HospitalId, x.RoleId });
            b.HasIndex(x => new { x.HospitalId, x.UserId });
            b.HasOne(x => x.Role).WithMany(r => r.Users)
                .HasForeignKey(x => new { x.HospitalId, x.RoleId })
                .HasPrincipalKey(r => new { r.HospitalId, r.Id })
                .OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.User).WithMany(u => u.Roles).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId);
        });

        modelBuilder.Entity<AuditEvent>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.OccurredAtUtc });
            b.HasIndex(x => new { x.ActorUserId, x.OccurredAtUtc });
            b.Property(x => x.Action).HasMaxLength(80).IsRequired();
            b.Property(x => x.EntityType).HasMaxLength(80).IsRequired();
            b.Property(x => x.EntityId).HasMaxLength(80);
            b.Property(x => x.IpAddress).HasMaxLength(64);
            b.Property(x => x.DetailsJson).HasColumnType("jsonb");
            b.HasOne<Hospital>().WithMany().HasForeignKey(x => x.HospitalId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<User>().WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId);
        });

        modelBuilder.Entity<HospitalModule>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.HospitalId, x.ModuleKey }).IsUnique();
            b.Property(x => x.ModuleKey).HasMaxLength(60).IsRequired();
            b.Property(x => x.ChangedBy).HasMaxLength(200).IsRequired();
            b.HasOne(x => x.Hospital).WithMany().HasForeignKey(x => x.HospitalId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<NavigationMenuItem>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => x.Key).IsUnique();
            b.Property(x => x.Key).HasMaxLength(80).IsRequired();
            b.Property(x => x.Path).HasMaxLength(160).IsRequired();
            b.Property(x => x.Label).HasMaxLength(120).IsRequired();
            b.Property(x => x.Section).HasMaxLength(80).IsRequired();
            b.Property(x => x.Icon).HasMaxLength(80).IsRequired();
            b.Property(x => x.RequiredPermissions).HasColumnType("text[]");
        });

        modelBuilder.Entity<RoleTemplate>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => x.NormalizedName).IsUnique();
            b.Property(x => x.Name).HasMaxLength(100).IsRequired();
            b.Property(x => x.NormalizedName).HasMaxLength(100).IsRequired();
            b.Property(x => x.Description).HasMaxLength(500);
            b.Property(x => x.UpdatedBy).HasMaxLength(100);
            b.Property(x => x.Responsibilities).HasColumnType("text[]");
            b.Property(x => x.PermissionCodes).HasColumnType("text[]");
        });

        modelBuilder.Entity<PlatformRole>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => x.NormalizedName).IsUnique();
            b.Property(x => x.Name).HasMaxLength(100).IsRequired();
            b.Property(x => x.NormalizedName).HasMaxLength(100).IsRequired();
            b.Property(x => x.Description).HasMaxLength(500);
            b.Property(x => x.UpdatedBy).HasMaxLength(100);
            b.Property(x => x.Responsibilities).HasColumnType("text[]");
            b.Property(x => x.PermissionCodes).HasColumnType("text[]");
        });

        modelBuilder.Entity<DiagnosticCatalogTest>(b =>
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Department).HasMaxLength(30).IsRequired();
            b.Property(x => x.Name).HasMaxLength(250).IsRequired();
            b.Property(x => x.NameKey).HasMaxLength(250).IsRequired();
            b.Property(x => x.Method).HasMaxLength(200);
            b.Property(x => x.Sample).HasMaxLength(200);
            b.Property(x => x.Schedule).HasMaxLength(60);
            b.Property(x => x.ReportingTime).HasMaxLength(60);
            b.Property(x => x.ParametersJson).HasColumnType("jsonb").HasDefaultValue("[]");
            b.Property(x => x.Category).HasMaxLength(100);
            b.HasIndex(x => new { x.HospitalId, x.Department, x.NameKey });
            b.HasIndex(x => x.BaseTestId);
            b.ToTable(t => t.HasCheckConstraint("CK_DiagnosticCatalogTests_Department", "\"Department\" IN ('Laboratory', 'Radiology')"));
        });

        modelBuilder.Entity<ExternalProvider>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
            b.Property(x => x.Department).HasMaxLength(30).IsRequired();
            b.Property(x => x.Name).HasMaxLength(200).IsRequired();
            b.Property(x => x.NameKey).HasMaxLength(200).IsRequired();
            b.Property(x => x.ContactPerson).HasMaxLength(150);
            b.Property(x => x.Phone).HasMaxLength(20);
            b.Property(x => x.Address).HasMaxLength(300);
            b.HasIndex(x => new { x.HospitalId, x.Department, x.NameKey }).IsUnique().HasFilter("\"IsDeleted\" = false");
            b.HasOne(x => x.Hospital).WithMany().HasForeignKey(x => x.HospitalId).OnDelete(DeleteBehavior.Restrict);
            b.ToTable(t => t.HasCheckConstraint("CK_ExternalProviders_Department", "\"Department\" IN ('Laboratory', 'Radiology')"));
        });

        modelBuilder.Entity<DiagnosticOrder>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasQueryFilter(o => o.HospitalId == _currentUserService.HospitalId && !o.IsDeleted);
            b.Property(x => x.OrderNumber).HasMaxLength(30).IsRequired();
            b.Property(x => x.Department).HasMaxLength(30).IsRequired();
            b.Property(x => x.PatientName).HasMaxLength(200).IsRequired();
            b.Property(x => x.TestName).HasMaxLength(250).IsRequired();
            b.Property(x => x.Source).HasMaxLength(120).IsRequired();
            b.Property(x => x.Priority).HasMaxLength(20).IsRequired();
            b.Property(x => x.Status).HasMaxLength(20).IsRequired();
            b.Property(x => x.BoxNumber).HasMaxLength(60);
            b.Property(x => x.CollectedBy).HasMaxLength(150);
            b.Property(x => x.ExternalLabName).HasMaxLength(200);
            b.Property(x => x.ExternalNote).HasMaxLength(500);
            b.Property(x => x.ReleasedBy).HasMaxLength(150);
            b.Property(x => x.VerifiedBy).HasMaxLength(150);
            b.Property(x => x.VerifiedByTitle).HasMaxLength(100);
            b.Property(x => x.ResultsJson).HasColumnType("jsonb").HasDefaultValue("[]");
            b.HasIndex(x => new { x.HospitalId, x.OrderNumber }).IsUnique();
            b.HasIndex(x => new { x.HospitalId, x.Department, x.Status, x.CreatedAtUtc });
            b.HasIndex(x => new { x.HospitalId, x.PatientId });
            b.HasOne(x => x.Hospital).WithMany().HasForeignKey(x => x.HospitalId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<DoctorOrderBatch>(b =>
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.CareType).HasMaxLength(2).IsRequired();
            b.Property(x => x.SummaryJson).HasColumnType("jsonb").HasDefaultValue("{}");
            b.HasIndex(x => new { x.HospitalId, x.RequestKey }).IsUnique().HasFilter("NOT \"IsDeleted\"");
            b.HasIndex(x => new { x.HospitalId, x.PatientId, x.CreatedAtUtc });
            b.HasQueryFilter(x => x.HospitalId == _currentUserService.HospitalId && !x.IsDeleted);
        });

        modelBuilder.Entity<PlatformSetting>(b =>
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.PlatformName).HasMaxLength(150).IsRequired();
            b.Property(x => x.OrganizationName).HasMaxLength(200).IsRequired();
            b.Property(x => x.SupportEmail).HasMaxLength(150).IsRequired();
            b.Property(x => x.SupportPhone).HasMaxLength(30).IsRequired();
            b.Property(x => x.LogoKey).HasMaxLength(400).IsRequired().HasDefaultValue(string.Empty);
            b.Property(x => x.PlatformCurrency).HasMaxLength(30).IsRequired();
            b.Property(x => x.SmtpHost).HasMaxLength(150).IsRequired();
            b.Property(x => x.SmtpSenderEmail).HasMaxLength(150).IsRequired();
        });
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var currentUserId = _currentUserService.UserId?.ToString() ?? "System";

        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAtUtc = now;
                entry.Entity.UpdatedAtUtc = now;
                entry.Entity.CreatedBy = currentUserId;
                entry.Entity.IsDeleted = false;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAtUtc = now;
                entry.Entity.ModifiedBy = currentUserId;
            }
            else if (entry.State == EntityState.Deleted)
            {
                entry.State = EntityState.Modified;
                entry.Entity.IsDeleted = true;
                entry.Entity.DeletedAtUtc = now;
                entry.Entity.DeletedBy = currentUserId;
                entry.Entity.UpdatedAtUtc = now;
            }
        }

        foreach (var entry in ChangeTracker.Entries<User>())
        {
            if (entry.State == EntityState.Added && string.IsNullOrWhiteSpace(entry.Entity.SecurityStamp))
            {
                entry.Entity.SecurityStamp = Guid.NewGuid().ToString("N");
            }
        }

        foreach (var entry in ChangeTracker.Entries<ClinicalConsultation>())
        {
            if (entry.State == EntityState.Added && entry.Entity.MedicinesJson == null)
            {
                entry.Entity.MedicinesJson = "[]";
            }
        }

        foreach (var entry in ChangeTracker.Entries<HousekeepingTask>())
        {
            if (entry.State == EntityState.Added && entry.Entity.AssigneeName == null)
            {
                entry.Entity.AssigneeName = string.Empty;
            }
        }

        if (_currentUserService.HospitalId.HasValue)
        {
            foreach (var entry in ChangeTracker.Entries<IMustHaveTenant>())
            {
                if (entry.State == EntityState.Added && entry.Entity.HospitalId == Guid.Empty)
                {
                    entry.Entity.HospitalId = _currentUserService.HospitalId.Value;
                }
            }
        }

        var (notifications, history) = ChangeNotifications.Collect(
            ChangeTracker.Entries().Where(e => e.Entity is not Notification and not NotificationRead and not AuditEvent),
            new ChangeNotifications.Context(
                _currentUserService.UserId,
                _currentUserService.Username,
                id => Hospitals.IgnoreQueryFilters().AsNoTracking().Where(h => h.Id == id).Select(h => h.Name).FirstOrDefault()));
        if (notifications.Count > 0) Notifications.AddRange(notifications);
        if (history.Count > 0) AuditEvents.AddRange(history);

        return base.SaveChangesAsync(cancellationToken);
    }
}
