using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HMS.API.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class NursingCareWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ServesOutpatients",
                table: "Floors",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "NursingServiceRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestKey = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    PatientType = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    AdmissionId = table.Column<Guid>(type: "uuid", nullable: true),
                    AppointmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    InvoiceId = table.Column<Guid>(type: "uuid", nullable: true),
                    ServiceId = table.Column<Guid>(type: "uuid", nullable: true),
                    Category = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ServiceName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    UnitPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    NurseEmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                    NurseName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    RequestedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    FloorName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    DiagnosticOrderIds = table.Column<Guid[]>(type: "uuid[]", nullable: false),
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
                    table.PrimaryKey("PK_NursingServiceRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NursingServiceRequests_Admissions_HospitalId_AdmissionId",
                        columns: x => new { x.HospitalId, x.AdmissionId },
                        principalTable: "Admissions",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_NursingServiceRequests_Appointments_HospitalId_AppointmentId",
                        columns: x => new { x.HospitalId, x.AppointmentId },
                        principalTable: "Appointments",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_NursingServiceRequests_Employees_HospitalId_NurseEmployeeId",
                        columns: x => new { x.HospitalId, x.NurseEmployeeId },
                        principalTable: "Employees",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_NursingServiceRequests_OpInvoices_HospitalId_InvoiceId",
                        columns: x => new { x.HospitalId, x.InvoiceId },
                        principalTable: "OpInvoices",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_NursingServiceRequests_Patients_HospitalId_PatientId",
                        columns: x => new { x.HospitalId, x.PatientId },
                        principalTable: "Patients",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PatientVitals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    PatientType = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    AdmissionId = table.Column<Guid>(type: "uuid", nullable: true),
                    AppointmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    FloorId = table.Column<Guid>(type: "uuid", nullable: true),
                    FloorName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    NurseEmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                    NurseName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    RecordedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    RecordedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    TemperatureC = table.Column<decimal>(type: "numeric(4,1)", precision: 4, scale: 1, nullable: true),
                    PulseRate = table.Column<int>(type: "integer", nullable: true),
                    RespiratoryRate = table.Column<int>(type: "integer", nullable: true),
                    SystolicBp = table.Column<int>(type: "integer", nullable: true),
                    DiastolicBp = table.Column<int>(type: "integer", nullable: true),
                    Spo2 = table.Column<int>(type: "integer", nullable: true),
                    WeightKg = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: true),
                    HeightCm = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: true),
                    BloodSugar = table.Column<decimal>(type: "numeric(6,1)", precision: 6, scale: 1, nullable: true),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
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
                    table.PrimaryKey("PK_PatientVitals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PatientVitals_Admissions_HospitalId_AdmissionId",
                        columns: x => new { x.HospitalId, x.AdmissionId },
                        principalTable: "Admissions",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_PatientVitals_Appointments_HospitalId_AppointmentId",
                        columns: x => new { x.HospitalId, x.AppointmentId },
                        principalTable: "Appointments",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_PatientVitals_Employees_HospitalId_NurseEmployeeId",
                        columns: x => new { x.HospitalId, x.NurseEmployeeId },
                        principalTable: "Employees",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PatientVitals_Patients_HospitalId_PatientId",
                        columns: x => new { x.HospitalId, x.PatientId },
                        principalTable: "Patients",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "VitalsRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    PatientType = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    AdmissionId = table.Column<Guid>(type: "uuid", nullable: true),
                    AppointmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    AssignedNurseEmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                    AssignedNurseName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    RequestedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CompletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    VitalId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_VitalsRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VitalsRequests_Admissions_HospitalId_AdmissionId",
                        columns: x => new { x.HospitalId, x.AdmissionId },
                        principalTable: "Admissions",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_VitalsRequests_Appointments_HospitalId_AppointmentId",
                        columns: x => new { x.HospitalId, x.AppointmentId },
                        principalTable: "Appointments",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_VitalsRequests_Patients_HospitalId_PatientId",
                        columns: x => new { x.HospitalId, x.PatientId },
                        principalTable: "Patients",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_NursingServiceRequests_HospitalId_AdmissionId",
                table: "NursingServiceRequests",
                columns: new[] { "HospitalId", "AdmissionId" });

            migrationBuilder.CreateIndex(
                name: "IX_NursingServiceRequests_HospitalId_AppointmentId",
                table: "NursingServiceRequests",
                columns: new[] { "HospitalId", "AppointmentId" });

            migrationBuilder.CreateIndex(
                name: "IX_NursingServiceRequests_HospitalId_InvoiceId",
                table: "NursingServiceRequests",
                columns: new[] { "HospitalId", "InvoiceId" });

            migrationBuilder.CreateIndex(
                name: "IX_NursingServiceRequests_HospitalId_NurseEmployeeId",
                table: "NursingServiceRequests",
                columns: new[] { "HospitalId", "NurseEmployeeId" });

            migrationBuilder.CreateIndex(
                name: "IX_NursingServiceRequests_HospitalId_PatientId_CreatedAtUtc",
                table: "NursingServiceRequests",
                columns: new[] { "HospitalId", "PatientId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_NursingServiceRequests_HospitalId_RequestKey",
                table: "NursingServiceRequests",
                columns: new[] { "HospitalId", "RequestKey" });

            migrationBuilder.CreateIndex(
                name: "IX_PatientVitals_HospitalId_AdmissionId",
                table: "PatientVitals",
                columns: new[] { "HospitalId", "AdmissionId" });

            migrationBuilder.CreateIndex(
                name: "IX_PatientVitals_HospitalId_AppointmentId",
                table: "PatientVitals",
                columns: new[] { "HospitalId", "AppointmentId" });

            migrationBuilder.CreateIndex(
                name: "IX_PatientVitals_HospitalId_NurseEmployeeId",
                table: "PatientVitals",
                columns: new[] { "HospitalId", "NurseEmployeeId" });

            migrationBuilder.CreateIndex(
                name: "IX_PatientVitals_HospitalId_PatientId_RecordedAtUtc",
                table: "PatientVitals",
                columns: new[] { "HospitalId", "PatientId", "RecordedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PatientVitals_HospitalId_RecordedAtUtc",
                table: "PatientVitals",
                columns: new[] { "HospitalId", "RecordedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_VitalsRequests_HospitalId_AdmissionId",
                table: "VitalsRequests",
                columns: new[] { "HospitalId", "AdmissionId" });

            migrationBuilder.CreateIndex(
                name: "IX_VitalsRequests_HospitalId_AppointmentId",
                table: "VitalsRequests",
                columns: new[] { "HospitalId", "AppointmentId" });

            migrationBuilder.CreateIndex(
                name: "IX_VitalsRequests_HospitalId_PatientId_Status",
                table: "VitalsRequests",
                columns: new[] { "HospitalId", "PatientId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_VitalsRequests_HospitalId_Status_AssignedNurseEmployeeId",
                table: "VitalsRequests",
                columns: new[] { "HospitalId", "Status", "AssignedNurseEmployeeId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "NursingServiceRequests");

            migrationBuilder.DropTable(
                name: "PatientVitals");

            migrationBuilder.DropTable(
                name: "VitalsRequests");

            migrationBuilder.DropColumn(
                name: "ServesOutpatients",
                table: "Floors");
        }
    }
}
