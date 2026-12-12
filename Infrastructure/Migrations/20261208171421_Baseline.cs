using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HMS.API.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Baseline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BillableServices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Category = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Price = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    IsRegistrationFee = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillableServices", x => x.Id);
                    table.CheckConstraint("CK_BillableServices_Price", "\"Price\" >= 0");
                });

            migrationBuilder.CreateTable(
                name: "DailyClosings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClosingDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Revision = table.Column<int>(type: "integer", nullable: false),
                    Incoming = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Outgoing = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    EntryCount = table.Column<int>(type: "integer", nullable: false),
                    ModesJson = table.Column<string>(type: "jsonb", nullable: false),
                    BillCount = table.Column<int>(type: "integer", nullable: false),
                    Billed = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    ClosedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DailyClosings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DiscountAuthorities",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Email = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Percentage = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiscountAuthorities", x => x.Id);
                    table.CheckConstraint("CK_DiscountAuthorities_Percentage", "\"Percentage\" >= 0 AND \"Percentage\" <= 100");
                });

            migrationBuilder.CreateTable(
                name: "Floors",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Floors", x => x.Id);
                    table.UniqueConstraint("AK_Floors_HospitalId_Id", x => new { x.HospitalId, x.Id });
                });

            migrationBuilder.CreateTable(
                name: "HospitalListItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Department = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    Module = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    Modules = table.Column<List<string>>(type: "text[]", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HospitalListItems", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Hospitals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    LegalName = table.Column<string>(type: "text", nullable: true),
                    RegistrationNumber = table.Column<string>(type: "text", nullable: true),
                    Gstin = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false, defaultValue: ""),
                    PanNumber = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, defaultValue: ""),
                    IncorporationNumber = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, defaultValue: ""),
                    DmHoDocumentUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, defaultValue: ""),
                    GstDocumentUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, defaultValue: ""),
                    PanDocumentUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, defaultValue: ""),
                    IncorporationDocumentUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, defaultValue: ""),
                    ContactEmail = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    ContactPhone = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    EmergencyHelpline = table.Column<string>(type: "text", nullable: true),
                    AddressLine1 = table.Column<string>(type: "text", nullable: false),
                    AddressLine2 = table.Column<string>(type: "text", nullable: true),
                    City = table.Column<string>(type: "text", nullable: false),
                    State = table.Column<string>(type: "text", nullable: false),
                    PostalCode = table.Column<string>(type: "text", nullable: false),
                    LogoUrl = table.Column<string>(type: "text", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Hospitals", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MedicineCategories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ParentCategoryId = table.Column<Guid>(type: "uuid", nullable: true),
                    Description = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MedicineCategories", x => x.Id);
                    table.UniqueConstraint("AK_MedicineCategories_HospitalId_Id", x => new { x.HospitalId, x.Id });
                    table.ForeignKey(
                        name: "FK_MedicineCategories_MedicineCategories_HospitalId_ParentCate~",
                        columns: x => new { x.HospitalId, x.ParentCategoryId },
                        principalTable: "MedicineCategories",
                        principalColumns: new[] { "HospitalId", "Id" });
                });

            migrationBuilder.CreateTable(
                name: "MembershipPlans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Months = table.Column<int>(type: "integer", nullable: false),
                    DiscountPercent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    PurchaseFee = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    RenewalFee = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    IncludesPharmacy = table.Column<bool>(type: "boolean", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    Services = table.Column<List<string>>(type: "text[]", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipPlans", x => x.Id);
                    table.UniqueConstraint("AK_MembershipPlans_HospitalId_Id", x => new { x.HospitalId, x.Id });
                    table.CheckConstraint("CK_MembershipPlans_Discount", "\"DiscountPercent\" BETWEEN 0 AND 100");
                    table.CheckConstraint("CK_MembershipPlans_Fees", "\"PurchaseFee\" >= 0 AND \"RenewalFee\" >= 0");
                    table.CheckConstraint("CK_MembershipPlans_Months", "\"Months\" BETWEEN 1 AND 60");
                });

            migrationBuilder.CreateTable(
                name: "NavigationMenuItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Path = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Label = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Section = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Icon = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    IsPlatformAdmin = table.Column<bool>(type: "boolean", nullable: false),
                    ShowInSidebar = table.Column<bool>(type: "boolean", nullable: false),
                    RequiredPermissions = table.Column<string[]>(type: "text[]", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NavigationMenuItems", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "NotificationCompactionStates",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: true),
                    LastRunUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExceptionCount = table.Column<int>(type: "integer", nullable: false),
                    LastOutcome = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationCompactionStates", x => x.UserId);
                });

            migrationBuilder.CreateTable(
                name: "NotificationReadMarks",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    MenuKey = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReadUpToXid = table.Column<long>(type: "bigint", nullable: false),
                    ReadUpToUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    PressedXid = table.Column<long>(type: "bigint", nullable: true),
                    PressedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationReadMarks", x => new { x.UserId, x.MenuKey });
                });

            migrationBuilder.CreateTable(
                name: "Notifications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: true),
                    MenuKey = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Module = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Message = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    EntityType = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    EntityId = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Link = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    ActorUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ActorName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedXid = table.Column<long>(type: "bigint", nullable: false, defaultValueSql: "txid_current()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Notifications", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "NumberSequences",
                columns: table => new
                {
                    ScopeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Key = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    LastValue = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NumberSequences", x => new { x.ScopeId, x.Key });
                });

            migrationBuilder.CreateTable(
                name: "Permissions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Module = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Description = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Permissions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PharmacyManufacturers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    ContactPerson = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    Address = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PharmacyManufacturers", x => x.Id);
                    table.UniqueConstraint("AK_PharmacyManufacturers_HospitalId_Id", x => new { x.HospitalId, x.Id });
                });

            migrationBuilder.CreateTable(
                name: "PharmacySuppliers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    ContactPerson = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    Email = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    Address = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    GstNumber = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    DrugLicenceNumber = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PharmacySuppliers", x => x.Id);
                    table.UniqueConstraint("AK_PharmacySuppliers_HospitalId_Id", x => new { x.HospitalId, x.Id });
                });

            migrationBuilder.CreateTable(
                name: "PlatformSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PlatformName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    OrganizationName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    SupportEmail = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    SupportPhone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    LogoKey = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false, defaultValue: ""),
                    PlatformCurrency = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    DefaultGracePeriodDays = table.Column<int>(type: "integer", nullable: false),
                    SessionTimeoutMinutes = table.Column<int>(type: "integer", nullable: false),
                    EnforceMfaForAdmins = table.Column<bool>(type: "boolean", nullable: false),
                    MaintenanceMode = table.Column<bool>(type: "boolean", nullable: false),
                    AllowHospitalSelfRegistration = table.Column<bool>(type: "boolean", nullable: false),
                    EnableEmailNotifications = table.Column<bool>(type: "boolean", nullable: false),
                    SmtpHost = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    SmtpPort = table.Column<int>(type: "integer", nullable: false),
                    SmtpSenderEmail = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ReferralDoctors",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Phone = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Value = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReferralDoctors", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RegisterRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecordNumber = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Module = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    FieldsJson = table.Column<string>(type: "jsonb", nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    History = table.Column<string>(type: "text", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegisterRecords", x => x.Id);
                    table.UniqueConstraint("AK_RegisterRecords_HospitalId_Id", x => new { x.HospitalId, x.Id });
                });

            migrationBuilder.CreateTable(
                name: "SubscriptionPlans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Description = table.Column<string>(type: "text", nullable: true),
                    Price = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    BillingCycle = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    MaxBeds = table.Column<int>(type: "integer", nullable: false),
                    MaxDoctors = table.Column<int>(type: "integer", nullable: false),
                    MaxUsers = table.Column<int>(type: "integer", nullable: false),
                    FeaturesJson = table.Column<string>(type: "text", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubscriptionPlans", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Vendors",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Phone = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                    Category = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Address = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Vendors", x => x.Id);
                    table.UniqueConstraint("AK_Vendors_HospitalId_Id", x => new { x.HospitalId, x.Id });
                });

            migrationBuilder.CreateTable(
                name: "DiagnosticDepartments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "text", nullable: true),
                    ServiceType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ReportType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    WorkflowType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiagnosticDepartments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DiagnosticDepartments_Hospitals_HospitalId",
                        column: x => x.HospitalId,
                        principalTable: "Hospitals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DiagnosticWorkflowTransitions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    WorkflowType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    FromStatus = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ToStatus = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    RequiredPermission = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiagnosticWorkflowTransitions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DiagnosticWorkflowTransitions_Hospitals_HospitalId",
                        column: x => x.HospitalId,
                        principalTable: "Hospitals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Patients",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    Uhid = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    FullName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Dob = table.Column<DateOnly>(type: "date", nullable: true),
                    AgeYears = table.Column<int>(type: "integer", nullable: true),
                    Gender = table.Column<string>(type: "text", nullable: false),
                    BloodGroup = table.Column<string>(type: "text", nullable: true),
                    Phone = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    AlternatePhone = table.Column<string>(type: "text", nullable: true),
                    Email = table.Column<string>(type: "text", nullable: true),
                    NationalId = table.Column<string>(type: "text", nullable: true),
                    Occupation = table.Column<string>(type: "text", nullable: true),
                    ReferredBy = table.Column<string>(type: "text", nullable: true),
                    AddressLine1 = table.Column<string>(type: "text", nullable: true),
                    City = table.Column<string>(type: "text", nullable: true),
                    PostalCode = table.Column<string>(type: "text", nullable: true),
                    EmergencyContactName = table.Column<string>(type: "text", nullable: true),
                    EmergencyContactPhone = table.Column<string>(type: "text", nullable: true),
                    RegisteredDate = table.Column<DateOnly>(type: "date", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Patients", x => x.Id);
                    table.UniqueConstraint("AK_Patients_HospitalId_Id", x => new { x.HospitalId, x.Id });
                    table.ForeignKey(
                        name: "FK_Patients_Hospitals_HospitalId",
                        column: x => x.HospitalId,
                        principalTable: "Hospitals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Roles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    NormalizedName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    IsSystem = table.Column<bool>(type: "boolean", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Roles", x => x.Id);
                    table.UniqueConstraint("AK_Roles_HospitalId_Id", x => new { x.HospitalId, x.Id });
                    table.ForeignKey(
                        name: "FK_Roles_Hospitals_HospitalId",
                        column: x => x.HospitalId,
                        principalTable: "Hospitals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: true),
                    Username = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    FullName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    Email = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Phone = table.Column<string>(type: "text", nullable: true),
                    PasswordHash = table.Column<string>(type: "text", nullable: false),
                    SecurityStamp = table.Column<string>(type: "text", nullable: false),
                    IsPlatformAdmin = table.Column<bool>(type: "boolean", nullable: false),
                    PlatformRole = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    PlatformPermissionsJson = table.Column<string>(type: "text", nullable: true),
                    MustChangePassword = table.Column<bool>(type: "boolean", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    LastLoginAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PasswordChangedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PasswordResetToken = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    PasswordResetTokenExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Users_Hospitals_HospitalId",
                        column: x => x.HospitalId,
                        principalTable: "Hospitals",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Wards",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    WardCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Floor = table.Column<string>(type: "text", nullable: false),
                    GenderType = table.Column<string>(type: "text", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Wards", x => x.Id);
                    table.UniqueConstraint("AK_Wards_HospitalId_Id", x => new { x.HospitalId, x.Id });
                    table.ForeignKey(
                        name: "FK_Wards_Hospitals_HospitalId",
                        column: x => x.HospitalId,
                        principalTable: "Hospitals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "NotificationReads",
                columns: table => new
                {
                    NotificationId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReadAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationReads", x => new { x.NotificationId, x.UserId });
                    table.ForeignKey(
                        name: "FK_NotificationReads_Notifications_NotificationId",
                        column: x => x.NotificationId,
                        principalTable: "Notifications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "NotificationUnreadExceptions",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    NotificationId = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationUnreadExceptions", x => new { x.UserId, x.NotificationId });
                    table.ForeignKey(
                        name: "FK_NotificationUnreadExceptions_Notifications_NotificationId",
                        column: x => x.NotificationId,
                        principalTable: "Notifications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Medicines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicineCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    GenericName = table.Column<string>(type: "text", nullable: true),
                    Form = table.Column<string>(type: "text", nullable: false),
                    Unit = table.Column<string>(type: "text", nullable: false),
                    Manufacturer = table.Column<string>(type: "text", nullable: true),
                    UnitPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0.00m),
                    StockQuantity = table.Column<int>(type: "integer", nullable: false),
                    BatchNumber = table.Column<string>(type: "text", nullable: true),
                    ExpiryDate = table.Column<DateOnly>(type: "date", nullable: true),
                    DrugSchedule = table.Column<string>(type: "text", nullable: false),
                    ReorderLevel = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    MajorCategoryId = table.Column<Guid>(type: "uuid", nullable: true),
                    MinorCategoryId = table.Column<Guid>(type: "uuid", nullable: true),
                    ManufacturerId = table.Column<Guid>(type: "uuid", nullable: true),
                    StorageFloor = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    StorageRack = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    StorageBox = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Medicines", x => x.Id);
                    table.UniqueConstraint("AK_Medicines_HospitalId_Id", x => new { x.HospitalId, x.Id });
                    table.ForeignKey(
                        name: "FK_Medicines_Hospitals_HospitalId",
                        column: x => x.HospitalId,
                        principalTable: "Hospitals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Medicines_MedicineCategories_HospitalId_MajorCategoryId",
                        columns: x => new { x.HospitalId, x.MajorCategoryId },
                        principalTable: "MedicineCategories",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_Medicines_MedicineCategories_HospitalId_MinorCategoryId",
                        columns: x => new { x.HospitalId, x.MinorCategoryId },
                        principalTable: "MedicineCategories",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_Medicines_PharmacyManufacturers_HospitalId_ManufacturerId",
                        columns: x => new { x.HospitalId, x.ManufacturerId },
                        principalTable: "PharmacyManufacturers",
                        principalColumns: new[] { "HospitalId", "Id" });
                });

            migrationBuilder.CreateTable(
                name: "EquipmentChecks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    RegisterRecordId = table.Column<Guid>(type: "uuid", nullable: false),
                    CheckDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Present = table.Column<bool>(type: "boolean", nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    PhotoKey = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    CheckedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipmentChecks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EquipmentChecks_RegisterRecords_HospitalId_RegisterRecordId",
                        columns: x => new { x.HospitalId, x.RegisterRecordId },
                        principalTable: "RegisterRecords",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HospitalSubscriptions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    PlanId = table.Column<Guid>(type: "uuid", nullable: false),
                    PlanName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    StartDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GracePeriodEndDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    LastPaymentAmount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    LastPaymentMethod = table.Column<string>(type: "text", nullable: true),
                    LastPaymentReference = table.Column<string>(type: "text", nullable: true),
                    LastPaymentReceiptUrl = table.Column<string>(type: "text", nullable: true),
                    Notes = table.Column<string>(type: "text", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HospitalSubscriptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HospitalSubscriptions_Hospitals_HospitalId",
                        column: x => x.HospitalId,
                        principalTable: "Hospitals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HospitalSubscriptions_SubscriptionPlans_PlanId",
                        column: x => x.PlanId,
                        principalTable: "SubscriptionPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "VendorPayables",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    PayableNumber = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    VendorId = table.Column<Guid>(type: "uuid", nullable: false),
                    Reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    BillDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ReminderDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Priority = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    PaidTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VendorPayables", x => x.Id);
                    table.UniqueConstraint("AK_VendorPayables_HospitalId_Id", x => new { x.HospitalId, x.Id });
                    table.CheckConstraint("CK_VendorPayables_Total", "\"Total\" > 0 AND \"DueDate\" >= \"BillDate\"");
                    table.ForeignKey(
                        name: "FK_VendorPayables_Vendors_HospitalId_VendorId",
                        columns: x => new { x.HospitalId, x.VendorId },
                        principalTable: "Vendors",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VendorPayables_Vendors_VendorId",
                        column: x => x.VendorId,
                        principalTable: "Vendors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DiagnosticTests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    TestCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Category = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Department = table.Column<string>(type: "text", nullable: false),
                    DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    SampleType = table.Column<string>(type: "text", nullable: true),
                    StandardTurnaroundHours = table.Column<int>(type: "integer", nullable: false),
                    NormalRanges = table.Column<string>(type: "text", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    ParametersJson = table.Column<string>(type: "jsonb", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiagnosticTests", x => x.Id);
                    table.UniqueConstraint("AK_DiagnosticTests_HospitalId_Id", x => new { x.HospitalId, x.Id });
                    table.ForeignKey(
                        name: "FK_DiagnosticTests_DiagnosticDepartments_DepartmentId",
                        column: x => x.DepartmentId,
                        principalTable: "DiagnosticDepartments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_DiagnosticTests_Hospitals_HospitalId",
                        column: x => x.HospitalId,
                        principalTable: "Hospitals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OpInvoices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    InvoiceNumber = table.Column<string>(type: "text", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientName = table.Column<string>(type: "text", nullable: false),
                    DoctorName = table.Column<string>(type: "text", nullable: false),
                    InvoiceDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GrossSubtotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    DiscountAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    NetTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    TotalPaid = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    BalanceDue = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    PaymentStatus = table.Column<string>(type: "text", nullable: false),
                    PaymentMode = table.Column<string>(type: "text", nullable: false),
                    PaymentReference = table.Column<string>(type: "text", nullable: true),
                    DiscountReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    DiscountAuthorityId = table.Column<Guid>(type: "uuid", nullable: true),
                    DiscountAuthorityName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    DiscountPercent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpInvoices", x => x.Id);
                    table.UniqueConstraint("AK_OpInvoices_HospitalId_Id", x => new { x.HospitalId, x.Id });
                    table.ForeignKey(
                        name: "FK_OpInvoices_Hospitals_HospitalId",
                        column: x => x.HospitalId,
                        principalTable: "Hospitals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OpInvoices_Patients_HospitalId_PatientId",
                        columns: x => new { x.HospitalId, x.PatientId },
                        principalTable: "Patients",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PatientMemberships",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    MembershipNumber = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    MembershipPlanId = table.Column<Guid>(type: "uuid", nullable: false),
                    PlanName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    DiscountPercent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    IncludesPharmacy = table.Column<bool>(type: "boolean", nullable: false),
                    Services = table.Column<List<string>>(type: "text[]", nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Fee = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    PaymentMode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    PaymentReference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    PurchaseType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    RenewedFromMembershipId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsCancelled = table.Column<bool>(type: "boolean", nullable: false),
                    CancelledAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CancelledByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    SoldByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PatientMemberships", x => x.Id);
                    table.UniqueConstraint("AK_PatientMemberships_HospitalId_Id", x => new { x.HospitalId, x.Id });
                    table.CheckConstraint("CK_PatientMemberships_Period", "\"EndDate\" > \"StartDate\"");
                    table.ForeignKey(
                        name: "FK_PatientMemberships_MembershipPlans_HospitalId_MembershipPla~",
                        columns: x => new { x.HospitalId, x.MembershipPlanId },
                        principalTable: "MembershipPlans",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PatientMemberships_PatientMemberships_HospitalId_RenewedFro~",
                        columns: x => new { x.HospitalId, x.RenewedFromMembershipId },
                        principalTable: "PatientMemberships",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_PatientMemberships_Patients_HospitalId_PatientId",
                        columns: x => new { x.HospitalId, x.PatientId },
                        principalTable: "Patients",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PatientMemberships_Patients_PatientId",
                        column: x => x.PatientId,
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RolePermissions",
                columns: table => new
                {
                    RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                    PermissionId = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    GrantedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GrantedByUserId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RolePermissions", x => new { x.RoleId, x.PermissionId });
                    table.ForeignKey(
                        name: "FK_RolePermissions_Permissions_PermissionId",
                        column: x => x.PermissionId,
                        principalTable: "Permissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RolePermissions_Roles_HospitalId_RoleId",
                        columns: x => new { x.HospitalId, x.RoleId },
                        principalTable: "Roles",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AuditEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: true),
                    ActorUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Action = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    EntityType = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    EntityId = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    DetailsJson = table.Column<string>(type: "jsonb", nullable: true),
                    IpAddress = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AuditEvents_Hospitals_HospitalId",
                        column: x => x.HospitalId,
                        principalTable: "Hospitals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AuditEvents_Users_ActorUserId",
                        column: x => x.ActorUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Employees",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: true),
                    EmployeeCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    FirstName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    LastName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Gender = table.Column<string>(type: "text", nullable: false),
                    Dob = table.Column<DateOnly>(type: "date", nullable: true),
                    Department = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Designation = table.Column<string>(type: "text", nullable: false),
                    JoiningDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Salary = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Phone = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    Email = table.Column<string>(type: "text", nullable: true),
                    NationalId = table.Column<string>(type: "text", nullable: true),
                    PanNumber = table.Column<string>(type: "text", nullable: true),
                    BankName = table.Column<string>(type: "text", nullable: true),
                    BankAccountNumber = table.Column<string>(type: "text", nullable: true),
                    BankIfsc = table.Column<string>(type: "text", nullable: true),
                    LicenceFileKeys = table.Column<string[]>(type: "text[]", nullable: false),
                    ShiftStart = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    ShiftEnd = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Employees", x => x.Id);
                    table.UniqueConstraint("AK_Employees_HospitalId_Id", x => new { x.HospitalId, x.Id });
                    table.ForeignKey(
                        name: "FK_Employees_Hospitals_HospitalId",
                        column: x => x.HospitalId,
                        principalTable: "Hospitals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Employees_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "UserRoles",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    AssignedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AssignedByUserId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserRoles", x => new { x.UserId, x.RoleId });
                    table.ForeignKey(
                        name: "FK_UserRoles_Roles_HospitalId_RoleId",
                        columns: x => new { x.HospitalId, x.RoleId },
                        principalTable: "Roles",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserRoles_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MedicineBatches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicineId = table.Column<Guid>(type: "uuid", nullable: false),
                    BatchNumber = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    ExpiryDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ReceivedQuantity = table.Column<int>(type: "integer", nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    Rate = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Category = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Supplier = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    SupplierId = table.Column<Guid>(type: "uuid", nullable: true),
                    InvoiceReference = table.Column<string>(type: "text", nullable: true),
                    ReceivedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MedicineBatches", x => x.Id);
                    table.UniqueConstraint("AK_MedicineBatches_HospitalId_Id", x => new { x.HospitalId, x.Id });
                    table.CheckConstraint("CK_MedicineBatches_Quantity", "\"Quantity\" >= 0");
                    table.ForeignKey(
                        name: "FK_MedicineBatches_Medicines_HospitalId_MedicineId",
                        columns: x => new { x.HospitalId, x.MedicineId },
                        principalTable: "Medicines",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicineBatches_Medicines_MedicineId",
                        column: x => x.MedicineId,
                        principalTable: "Medicines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicineBatches_PharmacySuppliers_HospitalId_SupplierId",
                        columns: x => new { x.HospitalId, x.SupplierId },
                        principalTable: "PharmacySuppliers",
                        principalColumns: new[] { "HospitalId", "Id" });
                });

            migrationBuilder.CreateTable(
                name: "HospitalSubscriptionHistories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalSubscriptionId = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    PlanId = table.Column<Guid>(type: "uuid", nullable: false),
                    PlanName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ActionType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    FromDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ToDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AmountPaid = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    PaymentMethod = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    PaymentReference = table.Column<string>(type: "text", nullable: true),
                    PaymentReceiptUrl = table.Column<string>(type: "text", nullable: true),
                    AttachmentUrlsJson = table.Column<string>(type: "text", nullable: true),
                    Notes = table.Column<string>(type: "text", nullable: true),
                    ChangedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HospitalSubscriptionHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HospitalSubscriptionHistories_HospitalSubscriptions_Hospita~",
                        column: x => x.HospitalSubscriptionId,
                        principalTable: "HospitalSubscriptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HospitalSubscriptionHistories_Hospitals_HospitalId",
                        column: x => x.HospitalId,
                        principalTable: "Hospitals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DiagnosticTestPriceSchedules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    DiagnosticTestId = table.Column<Guid>(type: "uuid", nullable: false),
                    EffectiveFromDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveToDate = table.Column<DateOnly>(type: "date", nullable: true),
                    OpPrice = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    IpPrice = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    TaxPercentage = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    IsCurrent = table.Column<bool>(type: "boolean", nullable: false),
                    RevisionNote = table.Column<string>(type: "text", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiagnosticTestPriceSchedules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DiagnosticTestPriceSchedules_DiagnosticTests_DiagnosticTest~",
                        column: x => x.DiagnosticTestId,
                        principalTable: "DiagnosticTests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DiagnosticTestPriceSchedules_DiagnosticTests_HospitalId_Dia~",
                        columns: x => new { x.HospitalId, x.DiagnosticTestId },
                        principalTable: "DiagnosticTests",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DiagnosticTestPriceSchedules_Hospitals_HospitalId",
                        column: x => x.HospitalId,
                        principalTable: "Hospitals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OpInvoiceLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    ServiceId = table.Column<Guid>(type: "uuid", nullable: true),
                    Category = table.Column<string>(type: "text", nullable: false),
                    ItemName = table.Column<string>(type: "text", nullable: false),
                    Price = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    LineTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    IsPaid = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpInvoiceLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OpInvoiceLines_OpInvoices_InvoiceId",
                        column: x => x.InvoiceId,
                        principalTable: "OpInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OpInvoicePayments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReceiptNumber = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    PaymentDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    PaymentMode = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    PaymentReference = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpInvoicePayments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OpInvoicePayments_OpInvoices_HospitalId_InvoiceId",
                        columns: x => new { x.HospitalId, x.InvoiceId },
                        principalTable: "OpInvoices",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OpInvoicePayments_OpInvoices_InvoiceId",
                        column: x => x.InvoiceId,
                        principalTable: "OpInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Doctors",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                    DoctorCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Specialization = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Qualification = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    MedicalCouncilRegNo = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    SlotDurationMinutes = table.Column<int>(type: "integer", nullable: false),
                    IsAvailableForTeleconsult = table.Column<bool>(type: "boolean", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Doctors", x => x.Id);
                    table.UniqueConstraint("AK_Doctors_HospitalId_Id", x => new { x.HospitalId, x.Id });
                    table.CheckConstraint("CK_Doctors_Qualification_NotBlank", "btrim(\"Qualification\") <> ''");
                    table.CheckConstraint("CK_Doctors_RegNo_NotBlank", "btrim(\"MedicalCouncilRegNo\") <> ''");
                    table.ForeignKey(
                        name: "FK_Doctors_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Doctors_Employees_HospitalId_EmployeeId",
                        columns: x => new { x.HospitalId, x.EmployeeId },
                        principalTable: "Employees",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Doctors_Hospitals_HospitalId",
                        column: x => x.HospitalId,
                        principalTable: "Hospitals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FloorDuties",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    FloorId = table.Column<Guid>(type: "uuid", nullable: false),
                    FloorName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    NurseEmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                    NurseName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    StartedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    StartedByName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ReceivedNotes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    EndedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    EndedByName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    HandoverNotes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    PendingTasks = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    HandedOverToDutyId = table.Column<Guid>(type: "uuid", nullable: true),
                    HandedOverToName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FloorDuties", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FloorDuties_Employees_HospitalId_NurseEmployeeId",
                        columns: x => new { x.HospitalId, x.NurseEmployeeId },
                        principalTable: "Employees",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FloorDuties_Floors_HospitalId_FloorId",
                        columns: x => new { x.HospitalId, x.FloorId },
                        principalTable: "Floors",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkTasks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    TaskNumber = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                    EmployeeName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Floor = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Priority = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    History = table.Column<string>(type: "text", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkTasks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkTasks_Employees_HospitalId_EmployeeId",
                        columns: x => new { x.HospitalId, x.EmployeeId },
                        principalTable: "Employees",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Appointments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    TokenNumber = table.Column<string>(type: "text", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientName = table.Column<string>(type: "text", nullable: false),
                    PatientPhone = table.Column<string>(type: "text", nullable: false),
                    PatientAge = table.Column<int>(type: "integer", nullable: true),
                    PatientSex = table.Column<string>(type: "text", nullable: true),
                    DoctorId = table.Column<Guid>(type: "uuid", nullable: false),
                    DoctorName = table.Column<string>(type: "text", nullable: false),
                    AppointmentDate = table.Column<DateOnly>(type: "date", nullable: false),
                    AppointmentTime = table.Column<string>(type: "text", nullable: false),
                    ConsultationFee = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    PaymentReceived = table.Column<bool>(type: "boolean", nullable: false),
                    PaymentMode = table.Column<string>(type: "text", nullable: false),
                    PaymentReference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Status = table.Column<string>(type: "text", nullable: false),
                    Notes = table.Column<string>(type: "text", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Appointments", x => x.Id);
                    table.UniqueConstraint("AK_Appointments_HospitalId_Id", x => new { x.HospitalId, x.Id });
                    table.ForeignKey(
                        name: "FK_Appointments_Doctors_HospitalId_DoctorId",
                        columns: x => new { x.HospitalId, x.DoctorId },
                        principalTable: "Doctors",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Appointments_Hospitals_HospitalId",
                        column: x => x.HospitalId,
                        principalTable: "Hospitals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Appointments_Patients_HospitalId_PatientId",
                        columns: x => new { x.HospitalId, x.PatientId },
                        principalTable: "Patients",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DoctorEarnings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    EarningNumber = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    SourceNumber = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    SourceType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    DoctorId = table.Column<Guid>(type: "uuid", nullable: false),
                    DoctorName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    EntitledOn = table.Column<DateOnly>(type: "date", nullable: false),
                    Total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    PaidTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Breakdown = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DoctorEarnings", x => x.Id);
                    table.UniqueConstraint("AK_DoctorEarnings_HospitalId_Id", x => new { x.HospitalId, x.Id });
                    table.CheckConstraint("CK_DoctorEarnings_Total", "\"Total\" > 0");
                    table.ForeignKey(
                        name: "FK_DoctorEarnings_Doctors_HospitalId_DoctorId",
                        columns: x => new { x.HospitalId, x.DoctorId },
                        principalTable: "Doctors",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DoctorTariffSchedules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    DoctorId = table.Column<Guid>(type: "uuid", nullable: false),
                    EffectiveFromDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveToDate = table.Column<DateOnly>(type: "date", nullable: true),
                    OpConsultationFee = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    IpVisitFee = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    EmergencyFee = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    HospitalOpSharePercentage = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    HospitalIpSharePercentage = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    HospitalDiagnosticSharePercentage = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    HospitalPharmacySharePercentage = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    IsCurrent = table.Column<bool>(type: "boolean", nullable: false),
                    RevisionNote = table.Column<string>(type: "text", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DoctorTariffSchedules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DoctorTariffSchedules_Doctors_DoctorId",
                        column: x => x.DoctorId,
                        principalTable: "Doctors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DoctorTariffSchedules_Doctors_HospitalId_DoctorId",
                        columns: x => new { x.HospitalId, x.DoctorId },
                        principalTable: "Doctors",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DoctorTariffSchedules_Hospitals_HospitalId",
                        column: x => x.HospitalId,
                        principalTable: "Hospitals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DoctorWeeklySchedules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    DoctorId = table.Column<Guid>(type: "uuid", nullable: false),
                    DayOfWeek = table.Column<int>(type: "integer", nullable: false),
                    StartTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    EndTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    MaxTokens = table.Column<int>(type: "integer", nullable: false),
                    RoomNumber = table.Column<string>(type: "text", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DoctorWeeklySchedules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DoctorWeeklySchedules_Doctors_DoctorId",
                        column: x => x.DoctorId,
                        principalTable: "Doctors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DoctorWeeklySchedules_Doctors_HospitalId_DoctorId",
                        columns: x => new { x.HospitalId, x.DoctorId },
                        principalTable: "Doctors",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Rooms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoomNumber = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    FloorNumber = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    RoomType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    IsAc = table.Column<bool>(type: "boolean", nullable: false),
                    PricingTier = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    DailyRate = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    AssignedDoctorId = table.Column<Guid>(type: "uuid", nullable: true),
                    TotalBeds = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Rooms", x => x.Id);
                    table.UniqueConstraint("AK_Rooms_HospitalId_Id", x => new { x.HospitalId, x.Id });
                    table.ForeignKey(
                        name: "FK_Rooms_Doctors_AssignedDoctorId",
                        column: x => x.AssignedDoctorId,
                        principalTable: "Doctors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Rooms_Doctors_HospitalId_AssignedDoctorId",
                        columns: x => new { x.HospitalId, x.AssignedDoctorId },
                        principalTable: "Doctors",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_Rooms_Hospitals_HospitalId",
                        column: x => x.HospitalId,
                        principalTable: "Hospitals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OperationsPayments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    VendorPayableId = table.Column<Guid>(type: "uuid", nullable: true),
                    DoctorEarningId = table.Column<Guid>(type: "uuid", nullable: true),
                    PaymentDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Mode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    RecordedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OperationsPayments", x => x.Id);
                    table.CheckConstraint("CK_OperationsPayments_Amount", "\"Amount\" > 0");
                    table.CheckConstraint("CK_OperationsPayments_OneAccount", "(\"VendorPayableId\" IS NULL) <> (\"DoctorEarningId\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_OperationsPayments_DoctorEarnings_DoctorEarningId",
                        column: x => x.DoctorEarningId,
                        principalTable: "DoctorEarnings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OperationsPayments_DoctorEarnings_HospitalId_DoctorEarningId",
                        columns: x => new { x.HospitalId, x.DoctorEarningId },
                        principalTable: "DoctorEarnings",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_OperationsPayments_VendorPayables_HospitalId_VendorPayableId",
                        columns: x => new { x.HospitalId, x.VendorPayableId },
                        principalTable: "VendorPayables",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_OperationsPayments_VendorPayables_VendorPayableId",
                        column: x => x.VendorPayableId,
                        principalTable: "VendorPayables",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Beds",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    WardId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoomId = table.Column<Guid>(type: "uuid", nullable: true),
                    BedNumber = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    RoomNumber = table.Column<string>(type: "text", nullable: true),
                    DailyRate = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CleaningCharge = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    CurrentPatientId = table.Column<Guid>(type: "uuid", nullable: true),
                    CurrentCleaningCycle = table.Column<int>(type: "integer", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Beds", x => x.Id);
                    table.UniqueConstraint("AK_Beds_HospitalId_Id", x => new { x.HospitalId, x.Id });
                    table.ForeignKey(
                        name: "FK_Beds_Hospitals_HospitalId",
                        column: x => x.HospitalId,
                        principalTable: "Hospitals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Beds_Patients_CurrentPatientId",
                        column: x => x.CurrentPatientId,
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Beds_Patients_HospitalId_CurrentPatientId",
                        columns: x => new { x.HospitalId, x.CurrentPatientId },
                        principalTable: "Patients",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_Beds_Rooms_HospitalId_RoomId",
                        columns: x => new { x.HospitalId, x.RoomId },
                        principalTable: "Rooms",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_Beds_Rooms_RoomId",
                        column: x => x.RoomId,
                        principalTable: "Rooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Beds_Wards_HospitalId_WardId",
                        columns: x => new { x.HospitalId, x.WardId },
                        principalTable: "Wards",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Beds_Wards_WardId",
                        column: x => x.WardId,
                        principalTable: "Wards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Admissions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    AdmissionNumber = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    DoctorId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoomId = table.Column<Guid>(type: "uuid", nullable: true),
                    BedId = table.Column<Guid>(type: "uuid", nullable: false),
                    AdmissionDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DischargeDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AdmissionReason = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    RoomTier = table.Column<string>(type: "text", nullable: false),
                    IsAc = table.Column<bool>(type: "boolean", nullable: false),
                    DailyRoomRate = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    DoctorIpVisitFee = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CalculatedDays = table.Column<int>(type: "integer", nullable: false),
                    RoomChargesTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    DoctorChargesTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    OtChargesTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    IcuChargesTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    OtherChargesTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    GrossTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    DiscountAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    NetTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    AdvancePaid = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    BalanceDue = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    History = table.Column<string>(type: "text", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Admissions", x => x.Id);
                    table.UniqueConstraint("AK_Admissions_HospitalId_Id", x => new { x.HospitalId, x.Id });
                    table.ForeignKey(
                        name: "FK_Admissions_Beds_BedId",
                        column: x => x.BedId,
                        principalTable: "Beds",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Admissions_Beds_HospitalId_BedId",
                        columns: x => new { x.HospitalId, x.BedId },
                        principalTable: "Beds",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Admissions_Doctors_DoctorId",
                        column: x => x.DoctorId,
                        principalTable: "Doctors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Admissions_Doctors_HospitalId_DoctorId",
                        columns: x => new { x.HospitalId, x.DoctorId },
                        principalTable: "Doctors",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Admissions_Hospitals_HospitalId",
                        column: x => x.HospitalId,
                        principalTable: "Hospitals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Admissions_Patients_HospitalId_PatientId",
                        columns: x => new { x.HospitalId, x.PatientId },
                        principalTable: "Patients",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Admissions_Patients_PatientId",
                        column: x => x.PatientId,
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Admissions_Rooms_HospitalId_RoomId",
                        columns: x => new { x.HospitalId, x.RoomId },
                        principalTable: "Rooms",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_Admissions_Rooms_RoomId",
                        column: x => x.RoomId,
                        principalTable: "Rooms",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "HousekeepingTasks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    TaskNumber = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Area = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Priority = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    AssigneeEmployeeId = table.Column<Guid>(type: "uuid", nullable: true),
                    AssigneeName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Checks = table.Column<List<bool>>(type: "boolean[]", nullable: false),
                    BeforePhotoKey = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    BeforePhotoName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    AfterPhotoKey = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    AfterPhotoName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    BedId = table.Column<Guid>(type: "uuid", nullable: true),
                    CleaningCycle = table.Column<int>(type: "integer", nullable: true),
                    History = table.Column<string>(type: "text", nullable: true),
                    ReviewedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ApprovedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HousekeepingTasks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HousekeepingTasks_Beds_HospitalId_BedId",
                        columns: x => new { x.HospitalId, x.BedId },
                        principalTable: "Beds",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_HousekeepingTasks_Employees_HospitalId_AssigneeEmployeeId",
                        columns: x => new { x.HospitalId, x.AssigneeEmployeeId },
                        principalTable: "Employees",
                        principalColumns: new[] { "HospitalId", "Id" });
                });

            migrationBuilder.CreateTable(
                name: "AdmissionCharges",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    AdmissionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Category = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Description = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    TotalPrice = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    ChargeDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DoctorId = table.Column<Guid>(type: "uuid", nullable: true),
                    DoctorName = table.Column<string>(type: "text", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdmissionCharges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdmissionCharges_Admissions_AdmissionId",
                        column: x => x.AdmissionId,
                        principalTable: "Admissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdmissionCharges_Admissions_HospitalId_AdmissionId",
                        columns: x => new { x.HospitalId, x.AdmissionId },
                        principalTable: "Admissions",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdmissionCharges_Doctors_HospitalId_DoctorId",
                        columns: x => new { x.HospitalId, x.DoctorId },
                        principalTable: "Doctors",
                        principalColumns: new[] { "HospitalId", "Id" });
                });

            migrationBuilder.CreateTable(
                name: "AdmissionPayments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    AdmissionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    PaymentMode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    TransactionReference = table.Column<string>(type: "text", nullable: true),
                    PaymentDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ReceiptNumber = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdmissionPayments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdmissionPayments_Admissions_AdmissionId",
                        column: x => x.AdmissionId,
                        principalTable: "Admissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdmissionPayments_Admissions_HospitalId_AdmissionId",
                        columns: x => new { x.HospitalId, x.AdmissionId },
                        principalTable: "Admissions",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CareTasks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    AdmissionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    AssigneeEmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                    AssigneeName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Priority = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DueAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Done = table.Column<bool>(type: "boolean", nullable: false),
                    CompletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CompletedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CareTasks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CareTasks_Admissions_HospitalId_AdmissionId",
                        columns: x => new { x.HospitalId, x.AdmissionId },
                        principalTable: "Admissions",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CareTasks_Employees_HospitalId_AssigneeEmployeeId",
                        columns: x => new { x.HospitalId, x.AssigneeEmployeeId },
                        principalTable: "Employees",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ClinicalConsultations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    AppointmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientName = table.Column<string>(type: "text", nullable: false),
                    DoctorId = table.Column<Guid>(type: "uuid", nullable: false),
                    DoctorName = table.Column<string>(type: "text", nullable: false),
                    ConsultationDate = table.Column<DateOnly>(type: "date", nullable: false),
                    TokenNumber = table.Column<string>(type: "text", nullable: true),
                    ChiefComplaint = table.Column<string>(type: "text", nullable: false),
                    History = table.Column<string>(type: "text", nullable: true),
                    Allergies = table.Column<string>(type: "text", nullable: true),
                    Examination = table.Column<string>(type: "text", nullable: true),
                    BloodPressureSystolic = table.Column<int>(type: "integer", nullable: true),
                    BloodPressureDiastolic = table.Column<int>(type: "integer", nullable: true),
                    PulseRate = table.Column<int>(type: "integer", nullable: true),
                    BodyTemperature = table.Column<decimal>(type: "numeric", nullable: true),
                    RespiratoryRate = table.Column<int>(type: "integer", nullable: true),
                    OxygenSaturation = table.Column<int>(type: "integer", nullable: true),
                    WeightKg = table.Column<decimal>(type: "numeric", nullable: true),
                    HeightCm = table.Column<decimal>(type: "numeric", nullable: true),
                    Bmi = table.Column<decimal>(type: "numeric", nullable: true),
                    Diagnosis = table.Column<string>(type: "text", nullable: false),
                    Advice = table.Column<string>(type: "text", nullable: true),
                    FollowUpDate = table.Column<DateOnly>(type: "date", nullable: true),
                    IsAdmittedToIp = table.Column<bool>(type: "boolean", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    Kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    AdmissionId = table.Column<Guid>(type: "uuid", nullable: true),
                    HospitalCourse = table.Column<string>(type: "text", nullable: true),
                    DischargeCondition = table.Column<string>(type: "text", nullable: true),
                    MedicinesJson = table.Column<string>(type: "jsonb", nullable: false),
                    FinalizedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    FinalizedBy = table.Column<string>(type: "text", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClinicalConsultations", x => x.Id);
                    table.UniqueConstraint("AK_ClinicalConsultations_HospitalId_Id", x => new { x.HospitalId, x.Id });
                    table.ForeignKey(
                        name: "FK_ClinicalConsultations_Admissions_HospitalId_AdmissionId",
                        columns: x => new { x.HospitalId, x.AdmissionId },
                        principalTable: "Admissions",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_ClinicalConsultations_Appointments_AppointmentId",
                        column: x => x.AppointmentId,
                        principalTable: "Appointments",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ClinicalConsultations_Appointments_HospitalId_AppointmentId",
                        columns: x => new { x.HospitalId, x.AppointmentId },
                        principalTable: "Appointments",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_ClinicalConsultations_Doctors_HospitalId_DoctorId",
                        columns: x => new { x.HospitalId, x.DoctorId },
                        principalTable: "Doctors",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClinicalConsultations_Hospitals_HospitalId",
                        column: x => x.HospitalId,
                        principalTable: "Hospitals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClinicalConsultations_Patients_HospitalId_PatientId",
                        columns: x => new { x.HospitalId, x.PatientId },
                        principalTable: "Patients",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Indents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    IndentNumber = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    AdmissionId = table.Column<Guid>(type: "uuid", nullable: false),
                    NurseName = table.Column<string>(type: "text", nullable: false),
                    RequestedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Department = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Item = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    Priority = table.Column<string>(type: "text", nullable: false),
                    Reference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Note = table.Column<string>(type: "text", nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    History = table.Column<string>(type: "text", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Indents", x => x.Id);
                    table.CheckConstraint("CK_Indents_Quantity", "\"Quantity\" BETWEEN 1 AND 999");
                    table.ForeignKey(
                        name: "FK_Indents_Admissions_HospitalId_AdmissionId",
                        columns: x => new { x.HospitalId, x.AdmissionId },
                        principalTable: "Admissions",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "NurseAssignments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    AdmissionId = table.Column<Guid>(type: "uuid", nullable: false),
                    NurseEmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                    NurseName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NurseAssignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NurseAssignments_Admissions_HospitalId_AdmissionId",
                        columns: x => new { x.HospitalId, x.AdmissionId },
                        principalTable: "Admissions",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_NurseAssignments_Employees_HospitalId_NurseEmployeeId",
                        columns: x => new { x.HospitalId, x.NurseEmployeeId },
                        principalTable: "Employees",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "NursingEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    AdmissionId = table.Column<Guid>(type: "uuid", nullable: false),
                    NurseEmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                    NurseName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    RecordedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Kind = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Text = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    RecordedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NursingEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NursingEntries_Admissions_HospitalId_AdmissionId",
                        columns: x => new { x.HospitalId, x.AdmissionId },
                        principalTable: "Admissions",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_NursingEntries_Employees_HospitalId_NurseEmployeeId",
                        columns: x => new { x.HospitalId, x.NurseEmployeeId },
                        principalTable: "Employees",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PharmacySales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    SaleNumber = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: true),
                    PatientName = table.Column<string>(type: "text", nullable: false),
                    CustomerPhone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    PrescriptionReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Subtotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    DiscountAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    DiscountReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    SoldAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    PaymentMode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    PaymentReference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    SaleType = table.Column<string>(type: "text", nullable: false),
                    AdmissionId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PharmacySales", x => x.Id);
                    table.UniqueConstraint("AK_PharmacySales_HospitalId_Id", x => new { x.HospitalId, x.Id });
                    table.ForeignKey(
                        name: "FK_PharmacySales_Admissions_HospitalId_AdmissionId",
                        columns: x => new { x.HospitalId, x.AdmissionId },
                        principalTable: "Admissions",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_PharmacySales_Patients_HospitalId_PatientId",
                        columns: x => new { x.HospitalId, x.PatientId },
                        principalTable: "Patients",
                        principalColumns: new[] { "HospitalId", "Id" });
                });

            migrationBuilder.CreateTable(
                name: "DiagnosticOrders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderNumber = table.Column<string>(type: "text", nullable: false),
                    AdmissionId = table.Column<Guid>(type: "uuid", nullable: true),
                    ConsultationId = table.Column<Guid>(type: "uuid", nullable: true),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientName = table.Column<string>(type: "text", nullable: false),
                    DoctorId = table.Column<Guid>(type: "uuid", nullable: true),
                    DoctorName = table.Column<string>(type: "text", nullable: false),
                    TestId = table.Column<string>(type: "text", nullable: true),
                    DiagnosticTestId = table.Column<Guid>(type: "uuid", nullable: true),
                    OpInvoiceId = table.Column<Guid>(type: "uuid", nullable: true),
                    ScheduledAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ResultsJson = table.Column<string>(type: "jsonb", nullable: false),
                    ReportsJson = table.Column<string>(type: "jsonb", nullable: false),
                    History = table.Column<string>(type: "text", nullable: true),
                    TestName = table.Column<string>(type: "text", nullable: false),
                    Department = table.Column<string>(type: "text", nullable: false),
                    DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    SampleType = table.Column<string>(type: "text", nullable: true),
                    SampleId = table.Column<string>(type: "text", nullable: true),
                    Barcode = table.Column<string>(type: "text", nullable: true),
                    Priority = table.Column<string>(type: "text", nullable: false),
                    IsCritical = table.Column<bool>(type: "boolean", nullable: false),
                    CollectionAttempts = table.Column<int>(type: "integer", nullable: false),
                    TestPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    AmountReceived = table.Column<bool>(type: "boolean", nullable: false),
                    PaidAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    ClinicalNotes = table.Column<string>(type: "text", nullable: true),
                    Findings = table.Column<string>(type: "text", nullable: true),
                    Impression = table.Column<string>(type: "text", nullable: true),
                    ReviewerName = table.Column<string>(type: "text", nullable: true),
                    ReportAttachmentUrls = table.Column<string>(type: "jsonb", nullable: false),
                    OutsideLabName = table.Column<string>(type: "text", nullable: true),
                    OutsideSentAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    OutsideExpectedOn = table.Column<DateOnly>(type: "date", nullable: true),
                    OutsideReceivedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiagnosticOrders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DiagnosticOrders_Admissions_HospitalId_AdmissionId",
                        columns: x => new { x.HospitalId, x.AdmissionId },
                        principalTable: "Admissions",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_DiagnosticOrders_ClinicalConsultations_HospitalId_Consultat~",
                        columns: x => new { x.HospitalId, x.ConsultationId },
                        principalTable: "ClinicalConsultations",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_DiagnosticOrders_DiagnosticDepartments_DepartmentId",
                        column: x => x.DepartmentId,
                        principalTable: "DiagnosticDepartments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_DiagnosticOrders_DiagnosticTests_HospitalId_DiagnosticTestId",
                        columns: x => new { x.HospitalId, x.DiagnosticTestId },
                        principalTable: "DiagnosticTests",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_DiagnosticOrders_Doctors_HospitalId_DoctorId",
                        columns: x => new { x.HospitalId, x.DoctorId },
                        principalTable: "Doctors",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_DiagnosticOrders_Hospitals_HospitalId",
                        column: x => x.HospitalId,
                        principalTable: "Hospitals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DiagnosticOrders_Patients_HospitalId_PatientId",
                        columns: x => new { x.HospitalId, x.PatientId },
                        principalTable: "Patients",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Prescriptions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    PrescriptionNumber = table.Column<string>(type: "text", nullable: false),
                    AdmissionId = table.Column<Guid>(type: "uuid", nullable: true),
                    ConsultationId = table.Column<Guid>(type: "uuid", nullable: true),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientName = table.Column<string>(type: "text", nullable: false),
                    DoctorId = table.Column<Guid>(type: "uuid", nullable: true),
                    DoctorName = table.Column<string>(type: "text", nullable: false),
                    PrescriptionDate = table.Column<DateOnly>(type: "date", nullable: false),
                    TotalAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    AmountReceived = table.Column<bool>(type: "boolean", nullable: false),
                    IsExternalPharmacy = table.Column<bool>(type: "boolean", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Prescriptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Prescriptions_Admissions_HospitalId_AdmissionId",
                        columns: x => new { x.HospitalId, x.AdmissionId },
                        principalTable: "Admissions",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_Prescriptions_ClinicalConsultations_HospitalId_Consultation~",
                        columns: x => new { x.HospitalId, x.ConsultationId },
                        principalTable: "ClinicalConsultations",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_Prescriptions_Doctors_HospitalId_DoctorId",
                        columns: x => new { x.HospitalId, x.DoctorId },
                        principalTable: "Doctors",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_Prescriptions_Hospitals_HospitalId",
                        column: x => x.HospitalId,
                        principalTable: "Hospitals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Prescriptions_Patients_HospitalId_PatientId",
                        columns: x => new { x.HospitalId, x.PatientId },
                        principalTable: "Patients",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PharmacySaleLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    SaleId = table.Column<Guid>(type: "uuid", nullable: false),
                    BatchId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicineName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    BatchNumber = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    ExpiryDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Rate = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    ReturnedQuantity = table.Column<int>(type: "integer", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PharmacySaleLines", x => x.Id);
                    table.UniqueConstraint("AK_PharmacySaleLines_HospitalId_Id", x => new { x.HospitalId, x.Id });
                    table.CheckConstraint("CK_PharmacySaleLines_Returned", "\"ReturnedQuantity\" >= 0 AND \"ReturnedQuantity\" <= \"Quantity\"");
                    table.ForeignKey(
                        name: "FK_PharmacySaleLines_MedicineBatches_BatchId",
                        column: x => x.BatchId,
                        principalTable: "MedicineBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacySaleLines_MedicineBatches_HospitalId_BatchId",
                        columns: x => new { x.HospitalId, x.BatchId },
                        principalTable: "MedicineBatches",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacySaleLines_PharmacySales_HospitalId_SaleId",
                        columns: x => new { x.HospitalId, x.SaleId },
                        principalTable: "PharmacySales",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacySaleLines_PharmacySales_SaleId",
                        column: x => x.SaleId,
                        principalTable: "PharmacySales",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PrescriptionItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PrescriptionId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicineName = table.Column<string>(type: "text", nullable: false),
                    Dose = table.Column<string>(type: "text", nullable: false),
                    Form = table.Column<string>(type: "text", nullable: false),
                    Route = table.Column<string>(type: "text", nullable: false),
                    Frequency = table.Column<string>(type: "text", nullable: false),
                    Duration = table.Column<string>(type: "text", nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    DispensedQuantity = table.Column<int>(type: "integer", nullable: false),
                    UnitPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    LineTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    BatchNumber = table.Column<string>(type: "text", nullable: true),
                    ExpiryDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Instructions = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PrescriptionItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PrescriptionItems_Prescriptions_PrescriptionId",
                        column: x => x.PrescriptionId,
                        principalTable: "Prescriptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PharmacyReturns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    SaleId = table.Column<Guid>(type: "uuid", nullable: false),
                    SaleLineId = table.Column<Guid>(type: "uuid", nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ReturnedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PharmacyReturns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PharmacyReturns_PharmacySaleLines_HospitalId_SaleLineId",
                        columns: x => new { x.HospitalId, x.SaleLineId },
                        principalTable: "PharmacySaleLines",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyReturns_PharmacySaleLines_SaleLineId",
                        column: x => x.SaleLineId,
                        principalTable: "PharmacySaleLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyReturns_PharmacySales_HospitalId_SaleId",
                        columns: x => new { x.HospitalId, x.SaleId },
                        principalTable: "PharmacySales",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyReturns_PharmacySales_SaleId",
                        column: x => x.SaleId,
                        principalTable: "PharmacySales",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionCharges_AdmissionId_Category",
                table: "AdmissionCharges",
                columns: new[] { "AdmissionId", "Category" });

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionCharges_HospitalId",
                table: "AdmissionCharges",
                column: "HospitalId");

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionCharges_HospitalId_AdmissionId",
                table: "AdmissionCharges",
                columns: new[] { "HospitalId", "AdmissionId" });

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionCharges_HospitalId_DoctorId",
                table: "AdmissionCharges",
                columns: new[] { "HospitalId", "DoctorId" });

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionPayments_AdmissionId",
                table: "AdmissionPayments",
                column: "AdmissionId");

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionPayments_HospitalId",
                table: "AdmissionPayments",
                column: "HospitalId");

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionPayments_HospitalId_AdmissionId",
                table: "AdmissionPayments",
                columns: new[] { "HospitalId", "AdmissionId" });

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionPayments_HospitalId_ReceiptNumber",
                table: "AdmissionPayments",
                columns: new[] { "HospitalId", "ReceiptNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_BedId",
                table: "Admissions",
                column: "BedId");

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_DoctorId",
                table: "Admissions",
                column: "DoctorId");

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_HospitalId_AdmissionNumber",
                table: "Admissions",
                columns: new[] { "HospitalId", "AdmissionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_HospitalId_BedId_Status",
                table: "Admissions",
                columns: new[] { "HospitalId", "BedId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_HospitalId_DoctorId",
                table: "Admissions",
                columns: new[] { "HospitalId", "DoctorId" });

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_HospitalId_PatientId",
                table: "Admissions",
                columns: new[] { "HospitalId", "PatientId" });

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_HospitalId_RoomId",
                table: "Admissions",
                columns: new[] { "HospitalId", "RoomId" });

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_HospitalId_Status",
                table: "Admissions",
                columns: new[] { "HospitalId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_PatientId",
                table: "Admissions",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_RoomId",
                table: "Admissions",
                column: "RoomId");

            migrationBuilder.CreateIndex(
                name: "IX_Appointments_HospitalId_AppointmentDate",
                table: "Appointments",
                columns: new[] { "HospitalId", "AppointmentDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Appointments_HospitalId_DoctorId_AppointmentDate_TokenNumber",
                table: "Appointments",
                columns: new[] { "HospitalId", "DoctorId", "AppointmentDate", "TokenNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Appointments_HospitalId_PatientId",
                table: "Appointments",
                columns: new[] { "HospitalId", "PatientId" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditEvents_ActorUserId_OccurredAtUtc",
                table: "AuditEvents",
                columns: new[] { "ActorUserId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditEvents_HospitalId_OccurredAtUtc",
                table: "AuditEvents",
                columns: new[] { "HospitalId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Beds_CurrentPatientId",
                table: "Beds",
                column: "CurrentPatientId");

            migrationBuilder.CreateIndex(
                name: "IX_Beds_HospitalId_BedNumber",
                table: "Beds",
                columns: new[] { "HospitalId", "BedNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Beds_HospitalId_CurrentPatientId",
                table: "Beds",
                columns: new[] { "HospitalId", "CurrentPatientId" });

            migrationBuilder.CreateIndex(
                name: "IX_Beds_HospitalId_RoomId",
                table: "Beds",
                columns: new[] { "HospitalId", "RoomId" });

            migrationBuilder.CreateIndex(
                name: "IX_Beds_HospitalId_Status",
                table: "Beds",
                columns: new[] { "HospitalId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Beds_HospitalId_WardId",
                table: "Beds",
                columns: new[] { "HospitalId", "WardId" });

            migrationBuilder.CreateIndex(
                name: "IX_Beds_RoomId",
                table: "Beds",
                column: "RoomId");

            migrationBuilder.CreateIndex(
                name: "IX_Beds_WardId",
                table: "Beds",
                column: "WardId");

            migrationBuilder.CreateIndex(
                name: "IX_BillableServices_HospitalId_Category_Name",
                table: "BillableServices",
                columns: new[] { "HospitalId", "Category", "Name" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_BillableServices_HospitalId_RegistrationFee",
                table: "BillableServices",
                column: "HospitalId",
                unique: true,
                filter: "\"IsRegistrationFee\" = true AND \"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_CareTasks_HospitalId_AdmissionId",
                table: "CareTasks",
                columns: new[] { "HospitalId", "AdmissionId" });

            migrationBuilder.CreateIndex(
                name: "IX_CareTasks_HospitalId_AssigneeEmployeeId",
                table: "CareTasks",
                columns: new[] { "HospitalId", "AssigneeEmployeeId" });

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalConsultations_AppointmentId",
                table: "ClinicalConsultations",
                column: "AppointmentId");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalConsultations_HospitalId_AdmissionId",
                table: "ClinicalConsultations",
                columns: new[] { "HospitalId", "AdmissionId" },
                unique: true,
                filter: "\"Kind\" = 'Discharge summary' AND \"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalConsultations_HospitalId_AppointmentId",
                table: "ClinicalConsultations",
                columns: new[] { "HospitalId", "AppointmentId" });

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalConsultations_HospitalId_ConsultationDate",
                table: "ClinicalConsultations",
                columns: new[] { "HospitalId", "ConsultationDate" });

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalConsultations_HospitalId_DoctorId",
                table: "ClinicalConsultations",
                columns: new[] { "HospitalId", "DoctorId" });

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalConsultations_HospitalId_PatientId",
                table: "ClinicalConsultations",
                columns: new[] { "HospitalId", "PatientId" });

            migrationBuilder.CreateIndex(
                name: "IX_DailyClosings_HospitalId_ClosingDate_Revision",
                table: "DailyClosings",
                columns: new[] { "HospitalId", "ClosingDate", "Revision" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticDepartments_HospitalId_Code",
                table: "DiagnosticDepartments",
                columns: new[] { "HospitalId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticOrders_AdmissionId",
                table: "DiagnosticOrders",
                column: "AdmissionId");

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticOrders_DepartmentId",
                table: "DiagnosticOrders",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticOrders_HospitalId_AdmissionId",
                table: "DiagnosticOrders",
                columns: new[] { "HospitalId", "AdmissionId" });

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticOrders_HospitalId_ConsultationId",
                table: "DiagnosticOrders",
                columns: new[] { "HospitalId", "ConsultationId" });

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticOrders_HospitalId_DiagnosticTestId",
                table: "DiagnosticOrders",
                columns: new[] { "HospitalId", "DiagnosticTestId" });

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticOrders_HospitalId_DoctorId",
                table: "DiagnosticOrders",
                columns: new[] { "HospitalId", "DoctorId" });

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticOrders_HospitalId_OrderNumber",
                table: "DiagnosticOrders",
                columns: new[] { "HospitalId", "OrderNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticOrders_HospitalId_PatientId",
                table: "DiagnosticOrders",
                columns: new[] { "HospitalId", "PatientId" });

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticOrders_HospitalId_Status",
                table: "DiagnosticOrders",
                columns: new[] { "HospitalId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticOrders_OpInvoiceId",
                table: "DiagnosticOrders",
                column: "OpInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticTestPriceSchedules_DiagnosticTestId_EffectiveFrom~",
                table: "DiagnosticTestPriceSchedules",
                columns: new[] { "DiagnosticTestId", "EffectiveFromDate" });

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticTestPriceSchedules_DiagnosticTestId_IsCurrent",
                table: "DiagnosticTestPriceSchedules",
                columns: new[] { "DiagnosticTestId", "IsCurrent" });

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticTestPriceSchedules_HospitalId_DiagnosticTestId",
                table: "DiagnosticTestPriceSchedules",
                columns: new[] { "HospitalId", "DiagnosticTestId" });

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticTests_DepartmentId",
                table: "DiagnosticTests",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticTests_HospitalId_Category",
                table: "DiagnosticTests",
                columns: new[] { "HospitalId", "Category" });

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticTests_HospitalId_TestCode",
                table: "DiagnosticTests",
                columns: new[] { "HospitalId", "TestCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticWorkflowTransitions_HospitalId_WorkflowType_FromS~",
                table: "DiagnosticWorkflowTransitions",
                columns: new[] { "HospitalId", "WorkflowType", "FromStatus", "ToStatus" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DiscountAuthorities_HospitalId_Name",
                table: "DiscountAuthorities",
                columns: new[] { "HospitalId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DoctorEarnings_HospitalId_DoctorId",
                table: "DoctorEarnings",
                columns: new[] { "HospitalId", "DoctorId" });

            migrationBuilder.CreateIndex(
                name: "IX_DoctorEarnings_HospitalId_EarningNumber",
                table: "DoctorEarnings",
                columns: new[] { "HospitalId", "EarningNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DoctorEarnings_HospitalId_SourceNumber",
                table: "DoctorEarnings",
                columns: new[] { "HospitalId", "SourceNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Doctors_EmployeeId",
                table: "Doctors",
                column: "EmployeeId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Doctors_HospitalId_DoctorCode",
                table: "Doctors",
                columns: new[] { "HospitalId", "DoctorCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Doctors_HospitalId_EmployeeId",
                table: "Doctors",
                columns: new[] { "HospitalId", "EmployeeId" });

            migrationBuilder.CreateIndex(
                name: "IX_DoctorTariffSchedules_DoctorId_EffectiveFromDate",
                table: "DoctorTariffSchedules",
                columns: new[] { "DoctorId", "EffectiveFromDate" });

            migrationBuilder.CreateIndex(
                name: "IX_DoctorTariffSchedules_DoctorId_IsCurrent",
                table: "DoctorTariffSchedules",
                columns: new[] { "DoctorId", "IsCurrent" });

            migrationBuilder.CreateIndex(
                name: "IX_DoctorTariffSchedules_HospitalId_DoctorId",
                table: "DoctorTariffSchedules",
                columns: new[] { "HospitalId", "DoctorId" });

            migrationBuilder.CreateIndex(
                name: "IX_DoctorWeeklySchedules_DoctorId_DayOfWeek_StartTime",
                table: "DoctorWeeklySchedules",
                columns: new[] { "DoctorId", "DayOfWeek", "StartTime" });

            migrationBuilder.CreateIndex(
                name: "IX_DoctorWeeklySchedules_HospitalId",
                table: "DoctorWeeklySchedules",
                column: "HospitalId");

            migrationBuilder.CreateIndex(
                name: "IX_DoctorWeeklySchedules_HospitalId_DoctorId",
                table: "DoctorWeeklySchedules",
                columns: new[] { "HospitalId", "DoctorId" });

            migrationBuilder.CreateIndex(
                name: "IX_Employees_HospitalId_Department",
                table: "Employees",
                columns: new[] { "HospitalId", "Department" });

            migrationBuilder.CreateIndex(
                name: "IX_Employees_HospitalId_EmployeeCode",
                table: "Employees",
                columns: new[] { "HospitalId", "EmployeeCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Employees_UserId",
                table: "Employees",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentChecks_HospitalId_RegisterRecordId_CheckDate",
                table: "EquipmentChecks",
                columns: new[] { "HospitalId", "RegisterRecordId", "CheckDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FloorDuties_HospitalId_FloorId_StartedAtUtc",
                table: "FloorDuties",
                columns: new[] { "HospitalId", "FloorId", "StartedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_FloorDuties_HospitalId_NurseEmployeeId",
                table: "FloorDuties",
                columns: new[] { "HospitalId", "NurseEmployeeId" });

            migrationBuilder.CreateIndex(
                name: "IX_FloorDuties_OneOpenPerFloor",
                table: "FloorDuties",
                columns: new[] { "HospitalId", "FloorId" },
                unique: true,
                filter: "\"EndedAtUtc\" IS NULL AND \"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Floors_HospitalId_Name",
                table: "Floors",
                columns: new[] { "HospitalId", "Name" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_HospitalListItems_HospitalId_Kind_Name",
                table: "HospitalListItems",
                columns: new[] { "HospitalId", "Kind", "Name" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Hospitals_Code",
                table: "Hospitals",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HospitalSubscriptionHistories_HospitalId",
                table: "HospitalSubscriptionHistories",
                column: "HospitalId");

            migrationBuilder.CreateIndex(
                name: "IX_HospitalSubscriptionHistories_HospitalSubscriptionId",
                table: "HospitalSubscriptionHistories",
                column: "HospitalSubscriptionId");

            migrationBuilder.CreateIndex(
                name: "IX_HospitalSubscriptions_HospitalId",
                table: "HospitalSubscriptions",
                column: "HospitalId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HospitalSubscriptions_PlanId",
                table: "HospitalSubscriptions",
                column: "PlanId");

            migrationBuilder.CreateIndex(
                name: "IX_HospitalSubscriptions_Status",
                table: "HospitalSubscriptions",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_HousekeepingTasks_HospitalId_AssigneeEmployeeId",
                table: "HousekeepingTasks",
                columns: new[] { "HospitalId", "AssigneeEmployeeId" });

            migrationBuilder.CreateIndex(
                name: "IX_HousekeepingTasks_HospitalId_BedId_CleaningCycle",
                table: "HousekeepingTasks",
                columns: new[] { "HospitalId", "BedId", "CleaningCycle" },
                unique: true,
                filter: "\"BedId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_HousekeepingTasks_HospitalId_Status",
                table: "HousekeepingTasks",
                columns: new[] { "HospitalId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_HousekeepingTasks_HospitalId_TaskNumber",
                table: "HousekeepingTasks",
                columns: new[] { "HospitalId", "TaskNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Indents_HospitalId_AdmissionId",
                table: "Indents",
                columns: new[] { "HospitalId", "AdmissionId" });

            migrationBuilder.CreateIndex(
                name: "IX_Indents_HospitalId_Department_Status",
                table: "Indents",
                columns: new[] { "HospitalId", "Department", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Indents_HospitalId_IndentNumber",
                table: "Indents",
                columns: new[] { "HospitalId", "IndentNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MedicineBatches_HospitalId_ExpiryDate",
                table: "MedicineBatches",
                columns: new[] { "HospitalId", "ExpiryDate" });

            migrationBuilder.CreateIndex(
                name: "IX_MedicineBatches_HospitalId_MedicineId_BatchNumber",
                table: "MedicineBatches",
                columns: new[] { "HospitalId", "MedicineId", "BatchNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MedicineBatches_HospitalId_SupplierId",
                table: "MedicineBatches",
                columns: new[] { "HospitalId", "SupplierId" });

            migrationBuilder.CreateIndex(
                name: "IX_MedicineBatches_MedicineId",
                table: "MedicineBatches",
                column: "MedicineId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicineCategories_HospitalId_ParentCategoryId_Name",
                table: "MedicineCategories",
                columns: new[] { "HospitalId", "ParentCategoryId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_Medicines_HospitalId_MajorCategoryId",
                table: "Medicines",
                columns: new[] { "HospitalId", "MajorCategoryId" });

            migrationBuilder.CreateIndex(
                name: "IX_Medicines_HospitalId_ManufacturerId",
                table: "Medicines",
                columns: new[] { "HospitalId", "ManufacturerId" });

            migrationBuilder.CreateIndex(
                name: "IX_Medicines_HospitalId_MedicineCode",
                table: "Medicines",
                columns: new[] { "HospitalId", "MedicineCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Medicines_HospitalId_MinorCategoryId",
                table: "Medicines",
                columns: new[] { "HospitalId", "MinorCategoryId" });

            migrationBuilder.CreateIndex(
                name: "IX_MembershipPlans_HospitalId_Name",
                table: "MembershipPlans",
                columns: new[] { "HospitalId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NavigationMenuItems_Key",
                table: "NavigationMenuItems",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NotificationCompactionStates_LastRunUtc",
                table: "NotificationCompactionStates",
                column: "LastRunUtc");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationReads_UserId",
                table: "NotificationReads",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_EntityType_EntityId",
                table: "Notifications",
                columns: new[] { "EntityType", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_HospitalId_CreatedAtUtc",
                table: "Notifications",
                columns: new[] { "HospitalId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_HospitalId_CreatedXid",
                table: "Notifications",
                columns: new[] { "HospitalId", "CreatedXid" });

            migrationBuilder.CreateIndex(
                name: "IX_NotificationUnreadExceptions_NotificationId",
                table: "NotificationUnreadExceptions",
                column: "NotificationId");

            migrationBuilder.CreateIndex(
                name: "IX_NurseAssignments_HospitalId_AdmissionId",
                table: "NurseAssignments",
                columns: new[] { "HospitalId", "AdmissionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NurseAssignments_HospitalId_NurseEmployeeId",
                table: "NurseAssignments",
                columns: new[] { "HospitalId", "NurseEmployeeId" });

            migrationBuilder.CreateIndex(
                name: "IX_NursingEntries_HospitalId_AdmissionId_RecordedAtUtc",
                table: "NursingEntries",
                columns: new[] { "HospitalId", "AdmissionId", "RecordedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_NursingEntries_HospitalId_NurseEmployeeId",
                table: "NursingEntries",
                columns: new[] { "HospitalId", "NurseEmployeeId" });

            migrationBuilder.CreateIndex(
                name: "IX_OperationsPayments_DoctorEarningId",
                table: "OperationsPayments",
                column: "DoctorEarningId");

            migrationBuilder.CreateIndex(
                name: "IX_OperationsPayments_HospitalId_DoctorEarningId",
                table: "OperationsPayments",
                columns: new[] { "HospitalId", "DoctorEarningId" });

            migrationBuilder.CreateIndex(
                name: "IX_OperationsPayments_HospitalId_VendorPayableId",
                table: "OperationsPayments",
                columns: new[] { "HospitalId", "VendorPayableId" });

            migrationBuilder.CreateIndex(
                name: "IX_OperationsPayments_VendorPayableId",
                table: "OperationsPayments",
                column: "VendorPayableId");

            migrationBuilder.CreateIndex(
                name: "IX_OpInvoiceLines_InvoiceId",
                table: "OpInvoiceLines",
                column: "InvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_OpInvoicePayments_HospitalId_InvoiceId",
                table: "OpInvoicePayments",
                columns: new[] { "HospitalId", "InvoiceId" });

            migrationBuilder.CreateIndex(
                name: "IX_OpInvoicePayments_HospitalId_PaymentDate",
                table: "OpInvoicePayments",
                columns: new[] { "HospitalId", "PaymentDate" });

            migrationBuilder.CreateIndex(
                name: "IX_OpInvoicePayments_HospitalId_ReceiptNumber",
                table: "OpInvoicePayments",
                columns: new[] { "HospitalId", "ReceiptNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OpInvoicePayments_InvoiceId",
                table: "OpInvoicePayments",
                column: "InvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_OpInvoices_HospitalId_InvoiceDate",
                table: "OpInvoices",
                columns: new[] { "HospitalId", "InvoiceDate" });

            migrationBuilder.CreateIndex(
                name: "IX_OpInvoices_HospitalId_InvoiceNumber",
                table: "OpInvoices",
                columns: new[] { "HospitalId", "InvoiceNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OpInvoices_HospitalId_PatientId",
                table: "OpInvoices",
                columns: new[] { "HospitalId", "PatientId" });

            migrationBuilder.CreateIndex(
                name: "IX_PatientMemberships_HospitalId_MembershipNumber",
                table: "PatientMemberships",
                columns: new[] { "HospitalId", "MembershipNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PatientMemberships_HospitalId_MembershipPlanId",
                table: "PatientMemberships",
                columns: new[] { "HospitalId", "MembershipPlanId" });

            migrationBuilder.CreateIndex(
                name: "IX_PatientMemberships_HospitalId_PatientId_MembershipPlanId",
                table: "PatientMemberships",
                columns: new[] { "HospitalId", "PatientId", "MembershipPlanId" });

            migrationBuilder.CreateIndex(
                name: "IX_PatientMemberships_HospitalId_RenewedFromMembershipId",
                table: "PatientMemberships",
                columns: new[] { "HospitalId", "RenewedFromMembershipId" });

            migrationBuilder.CreateIndex(
                name: "IX_PatientMemberships_PatientId",
                table: "PatientMemberships",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_Patients_HospitalId_CreatedAtUtc",
                table: "Patients",
                columns: new[] { "HospitalId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Patients_HospitalId_FullName",
                table: "Patients",
                columns: new[] { "HospitalId", "FullName" });

            migrationBuilder.CreateIndex(
                name: "IX_Patients_HospitalId_Phone",
                table: "Patients",
                columns: new[] { "HospitalId", "Phone" });

            migrationBuilder.CreateIndex(
                name: "IX_Patients_HospitalId_RegisteredDate",
                table: "Patients",
                columns: new[] { "HospitalId", "RegisteredDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Patients_HospitalId_Uhid",
                table: "Patients",
                columns: new[] { "HospitalId", "Uhid" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Permissions_Code",
                table: "Permissions",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyManufacturers_HospitalId_Name",
                table: "PharmacyManufacturers",
                columns: new[] { "HospitalId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReturns_HospitalId_SaleId",
                table: "PharmacyReturns",
                columns: new[] { "HospitalId", "SaleId" });

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReturns_HospitalId_SaleLineId",
                table: "PharmacyReturns",
                columns: new[] { "HospitalId", "SaleLineId" });

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReturns_SaleId",
                table: "PharmacyReturns",
                column: "SaleId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReturns_SaleLineId",
                table: "PharmacyReturns",
                column: "SaleLineId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacySaleLines_BatchId",
                table: "PharmacySaleLines",
                column: "BatchId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacySaleLines_HospitalId_BatchId",
                table: "PharmacySaleLines",
                columns: new[] { "HospitalId", "BatchId" });

            migrationBuilder.CreateIndex(
                name: "IX_PharmacySaleLines_HospitalId_SaleId",
                table: "PharmacySaleLines",
                columns: new[] { "HospitalId", "SaleId" });

            migrationBuilder.CreateIndex(
                name: "IX_PharmacySaleLines_SaleId",
                table: "PharmacySaleLines",
                column: "SaleId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacySales_HospitalId_AdmissionId",
                table: "PharmacySales",
                columns: new[] { "HospitalId", "AdmissionId" });

            migrationBuilder.CreateIndex(
                name: "IX_PharmacySales_HospitalId_PatientId",
                table: "PharmacySales",
                columns: new[] { "HospitalId", "PatientId" });

            migrationBuilder.CreateIndex(
                name: "IX_PharmacySales_HospitalId_SaleNumber",
                table: "PharmacySales",
                columns: new[] { "HospitalId", "SaleNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PharmacySales_HospitalId_SoldAtUtc",
                table: "PharmacySales",
                columns: new[] { "HospitalId", "SoldAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PharmacySuppliers_HospitalId_Name",
                table: "PharmacySuppliers",
                columns: new[] { "HospitalId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_PrescriptionItems_PrescriptionId",
                table: "PrescriptionItems",
                column: "PrescriptionId");

            migrationBuilder.CreateIndex(
                name: "IX_Prescriptions_AdmissionId",
                table: "Prescriptions",
                column: "AdmissionId");

            migrationBuilder.CreateIndex(
                name: "IX_Prescriptions_HospitalId_AdmissionId",
                table: "Prescriptions",
                columns: new[] { "HospitalId", "AdmissionId" });

            migrationBuilder.CreateIndex(
                name: "IX_Prescriptions_HospitalId_ConsultationId",
                table: "Prescriptions",
                columns: new[] { "HospitalId", "ConsultationId" });

            migrationBuilder.CreateIndex(
                name: "IX_Prescriptions_HospitalId_DoctorId",
                table: "Prescriptions",
                columns: new[] { "HospitalId", "DoctorId" });

            migrationBuilder.CreateIndex(
                name: "IX_Prescriptions_HospitalId_PatientId",
                table: "Prescriptions",
                columns: new[] { "HospitalId", "PatientId" });

            migrationBuilder.CreateIndex(
                name: "IX_Prescriptions_HospitalId_PrescriptionNumber",
                table: "Prescriptions",
                columns: new[] { "HospitalId", "PrescriptionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Prescriptions_HospitalId_Status",
                table: "Prescriptions",
                columns: new[] { "HospitalId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_RegisterRecords_HospitalId_Module_Status",
                table: "RegisterRecords",
                columns: new[] { "HospitalId", "Module", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_RegisterRecords_HospitalId_RecordNumber",
                table: "RegisterRecords",
                columns: new[] { "HospitalId", "RecordNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_HospitalId_RoleId",
                table: "RolePermissions",
                columns: new[] { "HospitalId", "RoleId" });

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_PermissionId",
                table: "RolePermissions",
                column: "PermissionId");

            migrationBuilder.CreateIndex(
                name: "IX_Roles_HospitalId_NormalizedName",
                table: "Roles",
                columns: new[] { "HospitalId", "NormalizedName" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Rooms_AssignedDoctorId",
                table: "Rooms",
                column: "AssignedDoctorId");

            migrationBuilder.CreateIndex(
                name: "IX_Rooms_HospitalId_AssignedDoctorId",
                table: "Rooms",
                columns: new[] { "HospitalId", "AssignedDoctorId" });

            migrationBuilder.CreateIndex(
                name: "IX_Rooms_HospitalId_PricingTier",
                table: "Rooms",
                columns: new[] { "HospitalId", "PricingTier" });

            migrationBuilder.CreateIndex(
                name: "IX_Rooms_HospitalId_RoomNumber",
                table: "Rooms",
                columns: new[] { "HospitalId", "RoomNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Rooms_HospitalId_RoomType",
                table: "Rooms",
                columns: new[] { "HospitalId", "RoomType" });

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPlans_Code",
                table: "SubscriptionPlans",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserRoles_HospitalId_RoleId",
                table: "UserRoles",
                columns: new[] { "HospitalId", "RoleId" });

            migrationBuilder.CreateIndex(
                name: "IX_UserRoles_HospitalId_UserId",
                table: "UserRoles",
                columns: new[] { "HospitalId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_Users_Email",
                table: "Users",
                column: "Email");

            migrationBuilder.CreateIndex(
                name: "IX_Users_HospitalId_Id",
                table: "Users",
                columns: new[] { "HospitalId", "Id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_HospitalId_IsActive",
                table: "Users",
                columns: new[] { "HospitalId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_Users_Username",
                table: "Users",
                column: "Username",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VendorPayables_HospitalId_PayableNumber",
                table: "VendorPayables",
                columns: new[] { "HospitalId", "PayableNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VendorPayables_HospitalId_VendorId_Reference",
                table: "VendorPayables",
                columns: new[] { "HospitalId", "VendorId", "Reference" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VendorPayables_VendorId",
                table: "VendorPayables",
                column: "VendorId");

            migrationBuilder.CreateIndex(
                name: "IX_Vendors_HospitalId_Name",
                table: "Vendors",
                columns: new[] { "HospitalId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Wards_HospitalId_Name",
                table: "Wards",
                columns: new[] { "HospitalId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_Wards_HospitalId_WardCode",
                table: "Wards",
                columns: new[] { "HospitalId", "WardCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkTasks_HospitalId_EmployeeId_Status",
                table: "WorkTasks",
                columns: new[] { "HospitalId", "EmployeeId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkTasks_HospitalId_TaskNumber",
                table: "WorkTasks",
                columns: new[] { "HospitalId", "TaskNumber" },
                unique: true);

            // ---- Schema objects that exist in deployed databases but are not part of the EF model (they were created with raw SQL in the old migrations).
            // Taken from the fully migrated reference schema so a new database ends up identical to an upgraded one.
            migrationBuilder.Sql(@"CREATE EXTENSION IF NOT EXISTS pg_trgm;");
            migrationBuilder.Sql(@"ALTER TABLE ""Beds"" ALTER COLUMN ""IsDeleted"" SET DEFAULT false;");
            migrationBuilder.Sql(@"ALTER TABLE ""BillableServices"" ALTER COLUMN ""IsRegistrationFee"" SET DEFAULT false;");
            migrationBuilder.Sql(@"ALTER TABLE ""ClinicalConsultations"" ALTER COLUMN ""Kind"" SET DEFAULT 'Consultation'::character varying;");
            migrationBuilder.Sql(@"ALTER TABLE ""ClinicalConsultations"" ALTER COLUMN ""MedicinesJson"" SET DEFAULT '[]'::jsonb;");
            migrationBuilder.Sql(@"ALTER TABLE ""DiagnosticOrders"" ALTER COLUMN ""ReportsJson"" SET DEFAULT '[]'::jsonb;");
            migrationBuilder.Sql(@"ALTER TABLE ""DiagnosticOrders"" ALTER COLUMN ""ResultsJson"" SET DEFAULT '[]'::jsonb;");
            migrationBuilder.Sql(@"ALTER TABLE ""DiagnosticTestPriceSchedules"" ALTER COLUMN ""IsDeleted"" SET DEFAULT false;");
            migrationBuilder.Sql(@"ALTER TABLE ""DiagnosticTests"" ALTER COLUMN ""IsDeleted"" SET DEFAULT false;");
            migrationBuilder.Sql(@"ALTER TABLE ""DiagnosticTests"" ALTER COLUMN ""ParametersJson"" SET DEFAULT '[]'::jsonb;");
            migrationBuilder.Sql(@"ALTER TABLE ""DoctorEarnings"" ALTER COLUMN ""PaidTotal"" SET DEFAULT 0.0;");
            migrationBuilder.Sql(@"ALTER TABLE ""DoctorTariffSchedules"" ALTER COLUMN ""IsDeleted"" SET DEFAULT false;");
            migrationBuilder.Sql(@"ALTER TABLE ""DoctorWeeklySchedules"" ALTER COLUMN ""HospitalId"" SET DEFAULT '00000000-0000-0000-0000-000000000000'::uuid;");
            migrationBuilder.Sql(@"ALTER TABLE ""DoctorWeeklySchedules"" ALTER COLUMN ""IsDeleted"" SET DEFAULT false;");
            migrationBuilder.Sql(@"ALTER TABLE ""Doctors"" ALTER COLUMN ""IsDeleted"" SET DEFAULT false;");
            migrationBuilder.Sql(@"ALTER TABLE ""Employees"" ALTER COLUMN ""IsDeleted"" SET DEFAULT false;");
            migrationBuilder.Sql(@"ALTER TABLE ""Employees"" ALTER COLUMN ""LicenceFileKeys"" SET DEFAULT ARRAY[]::text[];");
            migrationBuilder.Sql(@"ALTER TABLE ""Hospitals"" ALTER COLUMN ""IsDeleted"" SET DEFAULT false;");
            migrationBuilder.Sql(@"ALTER TABLE ""Medicines"" ALTER COLUMN ""DrugSchedule"" SET DEFAULT ''::text;");
            migrationBuilder.Sql(@"ALTER TABLE ""Medicines"" ALTER COLUMN ""IsDeleted"" SET DEFAULT false;");
            migrationBuilder.Sql(@"ALTER TABLE ""Medicines"" ALTER COLUMN ""StockQuantity"" SET DEFAULT 0;");
            migrationBuilder.Sql(@"ALTER TABLE ""PatientMemberships"" ALTER COLUMN ""PaymentMode"" SET DEFAULT 'Not recorded'::character varying;");
            migrationBuilder.Sql(@"ALTER TABLE ""PatientMemberships"" ALTER COLUMN ""PaymentReference"" SET DEFAULT ''::character varying;");
            migrationBuilder.Sql(@"ALTER TABLE ""Patients"" ALTER COLUMN ""IsDeleted"" SET DEFAULT false;");
            migrationBuilder.Sql(@"ALTER TABLE ""PharmacySales"" ALTER COLUMN ""PaymentMode"" SET DEFAULT 'Not recorded'::character varying;");
            migrationBuilder.Sql(@"ALTER TABLE ""PharmacySales"" ALTER COLUMN ""PaymentReference"" SET DEFAULT ''::character varying;");
            migrationBuilder.Sql(@"ALTER TABLE ""PharmacySales"" ALTER COLUMN ""SaleType"" SET DEFAULT 'Walk-in'::text;");
            migrationBuilder.Sql(@"ALTER TABLE ""Users"" ALTER COLUMN ""IsDeleted"" SET DEFAULT false;");
            migrationBuilder.Sql(@"ALTER TABLE ""Users"" ALTER COLUMN ""IsPlatformAdmin"" SET DEFAULT false;");
            migrationBuilder.Sql(@"ALTER TABLE ""VendorPayables"" ALTER COLUMN ""PaidTotal"" SET DEFAULT 0.0;");
            migrationBuilder.Sql(@"ALTER TABLE ""Wards"" ALTER COLUMN ""IsDeleted"" SET DEFAULT false;");
            migrationBuilder.Sql(@"ALTER INDEX IF EXISTS ""IX_DiagnosticWorkflowTransitions_HospitalId_WorkflowType_FromS~"" RENAME TO ""IX_DiagnosticWorkflowTransitions_HospitalId_WorkflowType_FromSt"";");
            migrationBuilder.Sql(@"CREATE INDEX IF NOT EXISTS ""IX_Appointments_HospitalId_Live"" ON public.""Appointments"" USING btree (""HospitalId"") WHERE (NOT ""IsDeleted"");");
            migrationBuilder.Sql(@"CREATE INDEX IF NOT EXISTS ""IX_CareTasks_HospitalId_Done_DueAtUtc_Id"" ON public.""CareTasks"" USING btree (""HospitalId"", ""Done"", ""DueAtUtc"", ""Id"");");
            migrationBuilder.Sql(@"CREATE INDEX IF NOT EXISTS ""IX_DoctorEarnings_HospitalId_CreatedAtUtc_Id"" ON public.""DoctorEarnings"" USING btree (""HospitalId"", ""CreatedAtUtc"" DESC, ""Id"");");
            migrationBuilder.Sql(@"CREATE INDEX IF NOT EXISTS ""IX_NursingEntries_HospitalId_RecordedAtUtc_Id"" ON public.""NursingEntries"" USING btree (""HospitalId"", ""RecordedAtUtc"" DESC, ""Id"");");
            migrationBuilder.Sql(@"CREATE INDEX IF NOT EXISTS ""IX_Patients_HospitalId_CreatedAt_Live"" ON public.""Patients"" USING btree (""HospitalId"", ""CreatedAtUtc"" DESC, ""Id"") WHERE (NOT ""IsDeleted"");");
            migrationBuilder.Sql(@"CREATE INDEX IF NOT EXISTS ""IX_Patients_HospitalId_Gender_Live"" ON public.""Patients"" USING btree (""HospitalId"", ""Gender"") INCLUDE (""RegisteredDate"") WHERE (NOT ""IsDeleted"");");
            migrationBuilder.Sql(@"CREATE INDEX IF NOT EXISTS ""IX_Prescriptions_HospitalId_CreatedAtUtc_Id"" ON public.""Prescriptions"" USING btree (""HospitalId"", ""CreatedAtUtc"" DESC, ""Id"");");
            migrationBuilder.Sql(@"CREATE INDEX IF NOT EXISTS ""IX_Users_Email_lower"" ON public.""Users"" USING btree (lower((""Email"")::text));");
            migrationBuilder.Sql(@"CREATE UNIQUE INDEX IF NOT EXISTS ""IX_Users_Username_lower"" ON public.""Users"" USING btree (lower((""Username"")::text));");
            migrationBuilder.Sql(@"CREATE INDEX IF NOT EXISTS ""IX_VendorPayables_HospitalId_CreatedAtUtc_Id"" ON public.""VendorPayables"" USING btree (""HospitalId"", ""CreatedAtUtc"" DESC, ""Id"");");
            migrationBuilder.Sql(@"CREATE INDEX IF NOT EXISTS ""IX_WorkTasks_HospitalId_CreatedAtUtc_Id"" ON public.""WorkTasks"" USING btree (""HospitalId"", ""CreatedAtUtc"" DESC, ""Id"");");
            migrationBuilder.Sql(@"CREATE INDEX IF NOT EXISTS ""IX_Patients_Trgm_City"" ON public.""Patients"" USING gin (lower(""City"") gin_trgm_ops) WHERE (NOT ""IsDeleted"");");
            migrationBuilder.Sql(@"CREATE INDEX IF NOT EXISTS ""IX_Patients_Trgm_FullName"" ON public.""Patients"" USING gin (lower((""FullName"")::text) gin_trgm_ops) WHERE (NOT ""IsDeleted"");");
            migrationBuilder.Sql(@"CREATE INDEX IF NOT EXISTS ""IX_Patients_Trgm_Phone"" ON public.""Patients"" USING gin (""Phone"" gin_trgm_ops) WHERE (NOT ""IsDeleted"");");
            migrationBuilder.Sql(@"CREATE INDEX IF NOT EXISTS ""IX_Patients_Trgm_Uhid"" ON public.""Patients"" USING gin (lower((""Uhid"")::text) gin_trgm_ops) WHERE (NOT ""IsDeleted"");");
            migrationBuilder.Sql(@"ALTER TABLE ""Employees"" ADD CONSTRAINT ""CK_Employees_IdentityAndBankRequired"" CHECK ((""IsDeleted"" OR ((COALESCE(btrim(""NationalId""), ''::text) ~ '^[0-9]{12}$'::text) AND (COALESCE(btrim(""PanNumber""), ''::text) ~ '^[A-Z]{5}[0-9]{4}[A-Z]$'::text) AND (length(COALESCE(btrim(""BankName""), ''::text)) >= 2) AND (COALESCE(btrim(""BankAccountNumber""), ''::text) ~ '^[0-9]{9,18}$'::text) AND (COALESCE(btrim(""BankIfsc""), ''::text) ~ '^[A-Z]{4}0[A-Z0-9]{6}$'::text)))) NOT VALID;");
            migrationBuilder.Sql(@"ALTER TABLE ""Employees"" ADD CONSTRAINT ""FK_Employees_Users_HospitalId_UserId"" FOREIGN KEY (""HospitalId"", ""UserId"") REFERENCES ""Users""(""HospitalId"", ""Id"") ON DELETE RESTRICT;");
            migrationBuilder.Sql(@"ALTER TABLE ""UserRoles"" ADD CONSTRAINT ""FK_UserRoles_Users_HospitalId_UserId"" FOREIGN KEY (""HospitalId"", ""UserId"") REFERENCES ""Users""(""HospitalId"", ""Id"") ON DELETE RESTRICT;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AdmissionCharges");

            migrationBuilder.DropTable(
                name: "AdmissionPayments");

            migrationBuilder.DropTable(
                name: "AuditEvents");

            migrationBuilder.DropTable(
                name: "BillableServices");

            migrationBuilder.DropTable(
                name: "CareTasks");

            migrationBuilder.DropTable(
                name: "DailyClosings");

            migrationBuilder.DropTable(
                name: "DiagnosticOrders");

            migrationBuilder.DropTable(
                name: "DiagnosticTestPriceSchedules");

            migrationBuilder.DropTable(
                name: "DiagnosticWorkflowTransitions");

            migrationBuilder.DropTable(
                name: "DiscountAuthorities");

            migrationBuilder.DropTable(
                name: "DoctorTariffSchedules");

            migrationBuilder.DropTable(
                name: "DoctorWeeklySchedules");

            migrationBuilder.DropTable(
                name: "EquipmentChecks");

            migrationBuilder.DropTable(
                name: "FloorDuties");

            migrationBuilder.DropTable(
                name: "HospitalListItems");

            migrationBuilder.DropTable(
                name: "HospitalSubscriptionHistories");

            migrationBuilder.DropTable(
                name: "HousekeepingTasks");

            migrationBuilder.DropTable(
                name: "Indents");

            migrationBuilder.DropTable(
                name: "NavigationMenuItems");

            migrationBuilder.DropTable(
                name: "NotificationCompactionStates");

            migrationBuilder.DropTable(
                name: "NotificationReadMarks");

            migrationBuilder.DropTable(
                name: "NotificationReads");

            migrationBuilder.DropTable(
                name: "NotificationUnreadExceptions");

            migrationBuilder.DropTable(
                name: "NumberSequences");

            migrationBuilder.DropTable(
                name: "NurseAssignments");

            migrationBuilder.DropTable(
                name: "NursingEntries");

            migrationBuilder.DropTable(
                name: "OperationsPayments");

            migrationBuilder.DropTable(
                name: "OpInvoiceLines");

            migrationBuilder.DropTable(
                name: "OpInvoicePayments");

            migrationBuilder.DropTable(
                name: "PatientMemberships");

            migrationBuilder.DropTable(
                name: "PharmacyReturns");

            migrationBuilder.DropTable(
                name: "PlatformSettings");

            migrationBuilder.DropTable(
                name: "PrescriptionItems");

            migrationBuilder.DropTable(
                name: "ReferralDoctors");

            migrationBuilder.DropTable(
                name: "RolePermissions");

            migrationBuilder.DropTable(
                name: "UserRoles");

            migrationBuilder.DropTable(
                name: "WorkTasks");

            migrationBuilder.DropTable(
                name: "DiagnosticTests");

            migrationBuilder.DropTable(
                name: "RegisterRecords");

            migrationBuilder.DropTable(
                name: "Floors");

            migrationBuilder.DropTable(
                name: "HospitalSubscriptions");

            migrationBuilder.DropTable(
                name: "Notifications");

            migrationBuilder.DropTable(
                name: "DoctorEarnings");

            migrationBuilder.DropTable(
                name: "VendorPayables");

            migrationBuilder.DropTable(
                name: "OpInvoices");

            migrationBuilder.DropTable(
                name: "MembershipPlans");

            migrationBuilder.DropTable(
                name: "PharmacySaleLines");

            migrationBuilder.DropTable(
                name: "Prescriptions");

            migrationBuilder.DropTable(
                name: "Permissions");

            migrationBuilder.DropTable(
                name: "Roles");

            migrationBuilder.DropTable(
                name: "DiagnosticDepartments");

            migrationBuilder.DropTable(
                name: "SubscriptionPlans");

            migrationBuilder.DropTable(
                name: "Vendors");

            migrationBuilder.DropTable(
                name: "MedicineBatches");

            migrationBuilder.DropTable(
                name: "PharmacySales");

            migrationBuilder.DropTable(
                name: "ClinicalConsultations");

            migrationBuilder.DropTable(
                name: "Medicines");

            migrationBuilder.DropTable(
                name: "PharmacySuppliers");

            migrationBuilder.DropTable(
                name: "Admissions");

            migrationBuilder.DropTable(
                name: "Appointments");

            migrationBuilder.DropTable(
                name: "MedicineCategories");

            migrationBuilder.DropTable(
                name: "PharmacyManufacturers");

            migrationBuilder.DropTable(
                name: "Beds");

            migrationBuilder.DropTable(
                name: "Patients");

            migrationBuilder.DropTable(
                name: "Rooms");

            migrationBuilder.DropTable(
                name: "Wards");

            migrationBuilder.DropTable(
                name: "Doctors");

            migrationBuilder.DropTable(
                name: "Employees");

            migrationBuilder.DropTable(
                name: "Users");

            migrationBuilder.DropTable(
                name: "Hospitals");
        }
    }
}
