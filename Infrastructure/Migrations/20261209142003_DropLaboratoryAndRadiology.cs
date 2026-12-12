using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HMS.API.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class DropLaboratoryAndRadiology : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Laboratory and Radiology are removed: their services, billing categories and ward requests go with the tables.
            migrationBuilder.Sql("DELETE FROM \"BillableServices\" WHERE \"Category\" IN ('Laboratory', 'Radiology') AND \"IsRegistrationFee\" = false;");
            migrationBuilder.Sql("DELETE FROM \"HospitalListItems\" WHERE \"Kind\" = 'Category' AND \"Name\" IN ('Laboratory', 'Radiology');");
            migrationBuilder.Sql("DELETE FROM \"Indents\" WHERE \"Department\" IN ('Laboratory', 'Radiology');");

            // IF EXISTS keeps this safe to run on a database where the tables are already gone.
            foreach (var table in new[] { "DiagnosticOrders", "DiagnosticTestPriceSchedules", "DiagnosticWorkflowTransitions", "DiagnosticTests", "DiagnosticDepartments" })
                migrationBuilder.Sql($"DROP TABLE IF EXISTS \"{table}\" CASCADE;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DiagnosticDepartments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true),
                    Description = table.Column<string>(type: "text", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ReportType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ServiceType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    WorkflowType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false)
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
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true),
                    FromStatus = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    RequiredPermission = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ToStatus = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    WorkflowType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false)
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
                name: "DiagnosticTests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    Category = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true),
                    Department = table.Column<string>(type: "text", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    NormalRanges = table.Column<string>(type: "text", nullable: true),
                    ParametersJson = table.Column<string>(type: "jsonb", nullable: false),
                    SampleType = table.Column<string>(type: "text", nullable: true),
                    StandardTurnaroundHours = table.Column<int>(type: "integer", nullable: false),
                    TestCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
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
                name: "DiagnosticOrders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    AdmissionId = table.Column<Guid>(type: "uuid", nullable: true),
                    AmountReceived = table.Column<bool>(type: "boolean", nullable: false),
                    Barcode = table.Column<string>(type: "text", nullable: true),
                    ClinicalNotes = table.Column<string>(type: "text", nullable: true),
                    CollectionAttempts = table.Column<int>(type: "integer", nullable: false),
                    ConsultationId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true),
                    Department = table.Column<string>(type: "text", nullable: false),
                    DiagnosticTestId = table.Column<Guid>(type: "uuid", nullable: true),
                    DoctorId = table.Column<Guid>(type: "uuid", nullable: true),
                    DoctorName = table.Column<string>(type: "text", nullable: false),
                    Findings = table.Column<string>(type: "text", nullable: true),
                    History = table.Column<string>(type: "text", nullable: true),
                    Impression = table.Column<string>(type: "text", nullable: true),
                    IsCritical = table.Column<bool>(type: "boolean", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    OpInvoiceId = table.Column<Guid>(type: "uuid", nullable: true),
                    OrderNumber = table.Column<string>(type: "text", nullable: false),
                    OutsideExpectedOn = table.Column<DateOnly>(type: "date", nullable: true),
                    OutsideLabName = table.Column<string>(type: "text", nullable: true),
                    OutsideReceivedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    OutsideSentAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PaidAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientName = table.Column<string>(type: "text", nullable: false),
                    Priority = table.Column<string>(type: "text", nullable: false),
                    ReportAttachmentUrls = table.Column<string>(type: "jsonb", nullable: false),
                    ReportsJson = table.Column<string>(type: "jsonb", nullable: false),
                    ResultsJson = table.Column<string>(type: "jsonb", nullable: false),
                    ReviewerName = table.Column<string>(type: "text", nullable: true),
                    SampleId = table.Column<string>(type: "text", nullable: true),
                    SampleType = table.Column<string>(type: "text", nullable: true),
                    ScheduledAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Status = table.Column<string>(type: "text", nullable: false),
                    TestId = table.Column<string>(type: "text", nullable: true),
                    TestName = table.Column<string>(type: "text", nullable: false),
                    TestPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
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
                name: "DiagnosticTestPriceSchedules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DiagnosticTestId = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true),
                    EffectiveFromDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveToDate = table.Column<DateOnly>(type: "date", nullable: true),
                    IpPrice = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    IsCurrent = table.Column<bool>(type: "boolean", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    OpPrice = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    RevisionNote = table.Column<string>(type: "text", nullable: true),
                    TaxPercentage = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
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
        }
    }
}
