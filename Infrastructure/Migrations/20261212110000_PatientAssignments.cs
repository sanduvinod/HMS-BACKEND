using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HMS.API.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PatientAssignments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PatientAssignments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    PatientType = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    AdmissionId = table.Column<Guid>(type: "uuid", nullable: true),
                    AppointmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    DoctorId = table.Column<Guid>(type: "uuid", nullable: true),
                    DoctorName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    NurseEmployeeId = table.Column<Guid>(type: "uuid", nullable: true),
                    NurseName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    AssignedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    AssignedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ReassignCount = table.Column<int>(type: "integer", nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_PatientAssignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PatientAssignments_Admissions_HospitalId_AdmissionId",
                        columns: x => new { x.HospitalId, x.AdmissionId },
                        principalTable: "Admissions",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_PatientAssignments_Appointments_HospitalId_AppointmentId",
                        columns: x => new { x.HospitalId, x.AppointmentId },
                        principalTable: "Appointments",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_PatientAssignments_Doctors_HospitalId_DoctorId",
                        columns: x => new { x.HospitalId, x.DoctorId },
                        principalTable: "Doctors",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_PatientAssignments_Employees_HospitalId_NurseEmployeeId",
                        columns: x => new { x.HospitalId, x.NurseEmployeeId },
                        principalTable: "Employees",
                        principalColumns: new[] { "HospitalId", "Id" });
                    table.ForeignKey(
                        name: "FK_PatientAssignments_Patients_HospitalId_PatientId",
                        columns: x => new { x.HospitalId, x.PatientId },
                        principalTable: "Patients",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PatientAssignments_HospitalId_AdmissionId",
                table: "PatientAssignments",
                columns: new[] { "HospitalId", "AdmissionId" },
                unique: true,
                filter: "\"AdmissionId\" IS NOT NULL AND \"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PatientAssignments_HospitalId_AppointmentId",
                table: "PatientAssignments",
                columns: new[] { "HospitalId", "AppointmentId" },
                unique: true,
                filter: "\"AppointmentId\" IS NOT NULL AND \"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PatientAssignments_HospitalId_DoctorId_AssignedAtUtc",
                table: "PatientAssignments",
                columns: new[] { "HospitalId", "DoctorId", "AssignedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PatientAssignments_HospitalId_NurseEmployeeId",
                table: "PatientAssignments",
                columns: new[] { "HospitalId", "NurseEmployeeId" });

            migrationBuilder.CreateIndex(
                name: "IX_PatientAssignments_HospitalId_PatientId",
                table: "PatientAssignments",
                columns: new[] { "HospitalId", "PatientId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PatientAssignments");
        }
    }
}
