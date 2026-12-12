using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HMS.API.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SyncPayoutsAndWorkspaceSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "DoctorId",
                table: "OpInvoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PayoutCollectionMarks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    RefId = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_PayoutCollectionMarks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PayoutSettlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    SettlementNumber = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    RecipientType = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    RecipientId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecipientName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    PaymentMode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Remarks = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    BilledAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    HospitalAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    EntryCount = table.Column<int>(type: "integer", nullable: false),
                    SettledAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    SettledByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    SettledByName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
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
                    table.PrimaryKey("PK_PayoutSettlements", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PayoutEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecipientType = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    RecipientId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecipientName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    SourceType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    SourceId = table.Column<Guid>(type: "uuid", nullable: false),
                    PaymentRefId = table.Column<Guid>(type: "uuid", nullable: false),
                    BillNumber = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    BillDateUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CollectedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    PatientUhid = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    PatientType = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    Category = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    BilledAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    RecipientPercent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    RecipientAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    HospitalPercent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    HospitalAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    SettlementId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_PayoutEntries", x => x.Id);
                    table.CheckConstraint("CK_PayoutEntries_Amounts", "\"RecipientAmount\" >= 0 AND \"HospitalAmount\" >= 0 AND \"BilledAmount\" >= 0");
                    table.CheckConstraint("CK_PayoutEntries_Type", "\"RecipientType\" IN ('Doctor','Referral')");
                    table.ForeignKey(
                        name: "FK_PayoutEntries_Patients_HospitalId_PatientId",
                        columns: x => new { x.HospitalId, x.PatientId },
                        principalTable: "Patients",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PayoutEntries_PayoutSettlements_SettlementId",
                        column: x => x.SettlementId,
                        principalTable: "PayoutSettlements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OpInvoices_HospitalId_DoctorId",
                table: "OpInvoices",
                columns: new[] { "HospitalId", "DoctorId" });

            migrationBuilder.CreateIndex(
                name: "IX_DoctorOrderBatches_HospitalId_AdmissionId",
                table: "DoctorOrderBatches",
                columns: new[] { "HospitalId", "AdmissionId" });

            migrationBuilder.CreateIndex(
                name: "IX_DoctorOrderBatches_HospitalId_AppointmentId",
                table: "DoctorOrderBatches",
                columns: new[] { "HospitalId", "AppointmentId" });

            migrationBuilder.CreateIndex(
                name: "IX_DoctorOrderBatches_HospitalId_ConsultationId",
                table: "DoctorOrderBatches",
                columns: new[] { "HospitalId", "ConsultationId" });

            migrationBuilder.CreateIndex(
                name: "IX_DoctorOrderBatches_HospitalId_DoctorId",
                table: "DoctorOrderBatches",
                columns: new[] { "HospitalId", "DoctorId" });

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticOrders_HospitalId_ConsultationId",
                table: "DiagnosticOrders",
                columns: new[] { "HospitalId", "ConsultationId" });

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticOrders_HospitalId_DoctorId",
                table: "DiagnosticOrders",
                columns: new[] { "HospitalId", "DoctorId" });

            migrationBuilder.CreateIndex(
                name: "IX_PayoutCollectionMarks_HospitalId_RefId",
                table: "PayoutCollectionMarks",
                columns: new[] { "HospitalId", "RefId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PayoutEntries_HospitalId_PatientId",
                table: "PayoutEntries",
                columns: new[] { "HospitalId", "PatientId" });

            migrationBuilder.CreateIndex(
                name: "IX_PayoutEntries_HospitalId_RecipientType_CollectedAtUtc",
                table: "PayoutEntries",
                columns: new[] { "HospitalId", "RecipientType", "CollectedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PayoutEntries_HospitalId_RecipientType_RecipientId_PaymentR~",
                table: "PayoutEntries",
                columns: new[] { "HospitalId", "RecipientType", "RecipientId", "PaymentRefId", "Category" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PayoutEntries_HospitalId_RecipientType_RecipientId_Settleme~",
                table: "PayoutEntries",
                columns: new[] { "HospitalId", "RecipientType", "RecipientId", "SettlementId" });

            migrationBuilder.CreateIndex(
                name: "IX_PayoutEntries_SettlementId",
                table: "PayoutEntries",
                column: "SettlementId");

            migrationBuilder.CreateIndex(
                name: "IX_PayoutSettlements_HospitalId_RecipientType_SettledAtUtc",
                table: "PayoutSettlements",
                columns: new[] { "HospitalId", "RecipientType", "SettledAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PayoutSettlements_HospitalId_SettlementNumber",
                table: "PayoutSettlements",
                columns: new[] { "HospitalId", "SettlementNumber" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_DiagnosticOrders_ClinicalConsultations_HospitalId_Consultat~",
                table: "DiagnosticOrders",
                columns: new[] { "HospitalId", "ConsultationId" },
                principalTable: "ClinicalConsultations",
                principalColumns: new[] { "HospitalId", "Id" });

            migrationBuilder.AddForeignKey(
                name: "FK_DiagnosticOrders_Doctors_HospitalId_DoctorId",
                table: "DiagnosticOrders",
                columns: new[] { "HospitalId", "DoctorId" },
                principalTable: "Doctors",
                principalColumns: new[] { "HospitalId", "Id" });

            migrationBuilder.AddForeignKey(
                name: "FK_DoctorOrderBatches_Admissions_HospitalId_AdmissionId",
                table: "DoctorOrderBatches",
                columns: new[] { "HospitalId", "AdmissionId" },
                principalTable: "Admissions",
                principalColumns: new[] { "HospitalId", "Id" });

            migrationBuilder.AddForeignKey(
                name: "FK_DoctorOrderBatches_Appointments_HospitalId_AppointmentId",
                table: "DoctorOrderBatches",
                columns: new[] { "HospitalId", "AppointmentId" },
                principalTable: "Appointments",
                principalColumns: new[] { "HospitalId", "Id" });

            migrationBuilder.AddForeignKey(
                name: "FK_DoctorOrderBatches_ClinicalConsultations_HospitalId_Consult~",
                table: "DoctorOrderBatches",
                columns: new[] { "HospitalId", "ConsultationId" },
                principalTable: "ClinicalConsultations",
                principalColumns: new[] { "HospitalId", "Id" });

            migrationBuilder.AddForeignKey(
                name: "FK_DoctorOrderBatches_Doctors_HospitalId_DoctorId",
                table: "DoctorOrderBatches",
                columns: new[] { "HospitalId", "DoctorId" },
                principalTable: "Doctors",
                principalColumns: new[] { "HospitalId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_DoctorOrderBatches_Patients_HospitalId_PatientId",
                table: "DoctorOrderBatches",
                columns: new[] { "HospitalId", "PatientId" },
                principalTable: "Patients",
                principalColumns: new[] { "HospitalId", "Id" },
                onDelete: ReferentialAction.Restrict);

            // Older rows may point at a doctor that no longer exists; clear the link so the foreign key can be added.
            migrationBuilder.Sql(@"
UPDATE ""OpInvoices"" i SET ""DoctorId"" = NULL
WHERE ""DoctorId"" IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM ""Doctors"" d WHERE d.""HospitalId"" = i.""HospitalId"" AND d.""Id"" = i.""DoctorId"");");

            migrationBuilder.AddForeignKey(
                name: "FK_OpInvoices_Doctors_HospitalId_DoctorId",
                table: "OpInvoices",
                columns: new[] { "HospitalId", "DoctorId" },
                principalTable: "Doctors",
                principalColumns: new[] { "HospitalId", "Id" });

            // Register records copied a patient id out of their JSON; ones naming a patient that no longer exists lose the link (the record itself stays).
            migrationBuilder.Sql(@"
UPDATE ""RegisterRecords"" r SET ""PatientId"" = NULL
WHERE ""PatientId"" IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM ""Patients"" p WHERE p.""HospitalId"" = r.""HospitalId"" AND p.""Id"" = r.""PatientId"");");

            migrationBuilder.AddForeignKey(
                name: "FK_RegisterRecords_Patients_HospitalId_PatientId",
                table: "RegisterRecords",
                columns: new[] { "HospitalId", "PatientId" },
                principalTable: "Patients",
                principalColumns: new[] { "HospitalId", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_DiagnosticOrders_ClinicalConsultations_HospitalId_Consultat~",
                table: "DiagnosticOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_DiagnosticOrders_Doctors_HospitalId_DoctorId",
                table: "DiagnosticOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_DoctorOrderBatches_Admissions_HospitalId_AdmissionId",
                table: "DoctorOrderBatches");

            migrationBuilder.DropForeignKey(
                name: "FK_DoctorOrderBatches_Appointments_HospitalId_AppointmentId",
                table: "DoctorOrderBatches");

            migrationBuilder.DropForeignKey(
                name: "FK_DoctorOrderBatches_ClinicalConsultations_HospitalId_Consult~",
                table: "DoctorOrderBatches");

            migrationBuilder.DropForeignKey(
                name: "FK_DoctorOrderBatches_Doctors_HospitalId_DoctorId",
                table: "DoctorOrderBatches");

            migrationBuilder.DropForeignKey(
                name: "FK_DoctorOrderBatches_Patients_HospitalId_PatientId",
                table: "DoctorOrderBatches");

            migrationBuilder.DropForeignKey(
                name: "FK_OpInvoices_Doctors_HospitalId_DoctorId",
                table: "OpInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_RegisterRecords_Patients_HospitalId_PatientId",
                table: "RegisterRecords");

            migrationBuilder.DropTable(
                name: "PayoutCollectionMarks");

            migrationBuilder.DropTable(
                name: "PayoutEntries");

            migrationBuilder.DropTable(
                name: "PayoutSettlements");

            migrationBuilder.DropIndex(
                name: "IX_OpInvoices_HospitalId_DoctorId",
                table: "OpInvoices");

            migrationBuilder.DropIndex(
                name: "IX_DoctorOrderBatches_HospitalId_AdmissionId",
                table: "DoctorOrderBatches");

            migrationBuilder.DropIndex(
                name: "IX_DoctorOrderBatches_HospitalId_AppointmentId",
                table: "DoctorOrderBatches");

            migrationBuilder.DropIndex(
                name: "IX_DoctorOrderBatches_HospitalId_ConsultationId",
                table: "DoctorOrderBatches");

            migrationBuilder.DropIndex(
                name: "IX_DoctorOrderBatches_HospitalId_DoctorId",
                table: "DoctorOrderBatches");

            migrationBuilder.DropIndex(
                name: "IX_DiagnosticOrders_HospitalId_ConsultationId",
                table: "DiagnosticOrders");

            migrationBuilder.DropIndex(
                name: "IX_DiagnosticOrders_HospitalId_DoctorId",
                table: "DiagnosticOrders");

            migrationBuilder.DropColumn(
                name: "DoctorId",
                table: "OpInvoices");
        }
    }
}
