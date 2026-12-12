using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HMS.API.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class LaboratoryAndRadiology : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DiagnosticCatalogTests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Department = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    NameKey = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    Method = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Sample = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Schedule = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    ReportingTime = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    ParametersJson = table.Column<string>(type: "jsonb", nullable: false, defaultValue: "[]"),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiagnosticCatalogTests", x => x.Id);
                    table.CheckConstraint("CK_DiagnosticCatalogTests_Department", "\"Department\" IN ('Laboratory', 'Radiology')");
                });

            migrationBuilder.CreateTable(
                name: "DiagnosticOrders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderNumber = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Department = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    TestName = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    CatalogTestId = table.Column<Guid>(type: "uuid", nullable: true),
                    Source = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uuid", nullable: true),
                    AdmissionId = table.Column<Guid>(type: "uuid", nullable: true),
                    DoctorName = table.Column<string>(type: "text", nullable: true),
                    Priority = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    SampleId = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    ResultsJson = table.Column<string>(type: "jsonb", nullable: false, defaultValue: "[]"),
                    Findings = table.Column<string>(type: "text", nullable: true),
                    Impression = table.Column<string>(type: "text", nullable: true),
                    ReleasedBy = table.Column<string>(type: "text", nullable: true),
                    ReleasedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_DiagnosticOrders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DiagnosticOrders_Admissions_HospitalId_AdmissionId",
                        columns: x => new { x.HospitalId, x.AdmissionId },
                        principalTable: "Admissions",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_DiagnosticOrders_Hospitals_HospitalId",
                        column: x => x.HospitalId,
                        principalTable: "Hospitals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DiagnosticOrders_OpInvoices_HospitalId_InvoiceId",
                        columns: x => new { x.HospitalId, x.InvoiceId },
                        principalTable: "OpInvoices",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_DiagnosticOrders_Patients_HospitalId_PatientId",
                        columns: x => new { x.HospitalId, x.PatientId },
                        principalTable: "Patients",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticCatalogTests_Department_NameKey",
                table: "DiagnosticCatalogTests",
                columns: new[] { "Department", "NameKey" });

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticOrders_HospitalId_AdmissionId",
                table: "DiagnosticOrders",
                columns: new[] { "HospitalId", "AdmissionId" });

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticOrders_HospitalId_Department_Status_CreatedAtUtc",
                table: "DiagnosticOrders",
                columns: new[] { "HospitalId", "Department", "Status", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticOrders_HospitalId_InvoiceId",
                table: "DiagnosticOrders",
                columns: new[] { "HospitalId", "InvoiceId" });

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticOrders_HospitalId_OrderNumber",
                table: "DiagnosticOrders",
                columns: new[] { "HospitalId", "OrderNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticOrders_HospitalId_PatientId",
                table: "DiagnosticOrders",
                columns: new[] { "HospitalId", "PatientId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DiagnosticCatalogTests");

            migrationBuilder.DropTable(
                name: "DiagnosticOrders");
        }
    }
}
