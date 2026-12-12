using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HMS.API.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class DoctorPatientAssignments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PatientDoctorAssignments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    DoctorId = table.Column<Guid>(type: "uuid", nullable: false),
                    CareType = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    Source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    AssignedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AssignedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    EndedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    EndedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    EndReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ReplacedByAssignmentId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_PatientDoctorAssignments", x => x.Id);
                    table.CheckConstraint("CK_PatientDoctorAssignments_CareType", "\"CareType\" IN ('OP','IP')");
                    table.ForeignKey(
                        name: "FK_PatientDoctorAssignments_Doctors_DoctorId",
                        column: x => x.DoctorId,
                        principalTable: "Doctors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PatientDoctorAssignments_Doctors_HospitalId_DoctorId",
                        columns: x => new { x.HospitalId, x.DoctorId },
                        principalTable: "Doctors",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PatientDoctorAssignments_Patients_HospitalId_PatientId",
                        columns: x => new { x.HospitalId, x.PatientId },
                        principalTable: "Patients",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PatientDoctorAssignments_Patients_PatientId",
                        column: x => x.PatientId,
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PatientDoctorAssignments_DoctorId",
                table: "PatientDoctorAssignments",
                column: "DoctorId");

            migrationBuilder.CreateIndex(
                name: "IX_PatientDoctorAssignments_HospitalId_DoctorId_EndedAtUtc",
                table: "PatientDoctorAssignments",
                columns: new[] { "HospitalId", "DoctorId", "EndedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PatientDoctorAssignments_HospitalId_PatientId_DoctorId_Care~",
                table: "PatientDoctorAssignments",
                columns: new[] { "HospitalId", "PatientId", "DoctorId", "CareType" },
                unique: true,
                filter: "\"EndedAtUtc\" IS NULL AND NOT \"IsDeleted\"");

            migrationBuilder.CreateIndex(
                name: "IX_PatientDoctorAssignments_PatientId_AssignedAtUtc",
                table: "PatientDoctorAssignments",
                columns: new[] { "PatientId", "AssignedAtUtc" });

            // Existing relationships become assignments so doctors keep seeing the patients they already work with.
            migrationBuilder.Sql("""
                INSERT INTO "PatientDoctorAssignments" ("Id","HospitalId","PatientId","DoctorId","CareType","Source","Reason","AssignedAtUtc","CreatedAtUtc","UpdatedAtUtc","IsDeleted")
                SELECT gen_random_uuid(), x."HospitalId", x."PatientId", x."DoctorId", x."CareType", 'Migration', 'Existing booking, admission or hand-off', now(), now(), now(), false
                FROM (
                    SELECT DISTINCT "HospitalId", "PatientId", "DoctorId", 'OP' AS "CareType" FROM "Appointments"
                        WHERE NOT "IsDeleted" AND "Status" NOT IN ('Cancelled','No Show')
                    UNION
                    SELECT DISTINCT "HospitalId", "PatientId", "DoctorId", 'IP' FROM "Admissions"
                        WHERE NOT "IsDeleted" AND "Status" = 'Admitted'
                    UNION
                    SELECT DISTINCT "HospitalId", "PatientId", "DoctorId", "PatientType" FROM "PatientAssignments"
                        WHERE NOT "IsDeleted" AND "DoctorId" IS NOT NULL AND "PatientType" IN ('OP','IP')
                ) x
                WHERE EXISTS (SELECT 1 FROM "Doctors" d WHERE d."Id" = x."DoctorId" AND d."HospitalId" = x."HospitalId")
                ON CONFLICT DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PatientDoctorAssignments");
        }
    }
}
