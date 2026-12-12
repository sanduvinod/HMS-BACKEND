using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HMS.API.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AdmissionBedStays : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsAuto",
                table: "AdmissionCharges",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "AdmissionBedStays",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    AdmissionId = table.Column<Guid>(type: "uuid", nullable: false),
                    BedId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoomId = table.Column<Guid>(type: "uuid", nullable: true),
                    BedNumber = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    WardName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    RoomLabel = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    DailyRate = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    FromUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ToUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_AdmissionBedStays", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdmissionBedStays_Admissions_AdmissionId",
                        column: x => x.AdmissionId,
                        principalTable: "Admissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdmissionBedStays_Admissions_HospitalId_AdmissionId",
                        columns: x => new { x.HospitalId, x.AdmissionId },
                        principalTable: "Admissions",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdmissionBedStays_Beds_HospitalId_BedId",
                        columns: x => new { x.HospitalId, x.BedId },
                        principalTable: "Beds",
                        principalColumns: new[] { "HospitalId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdmissionBedStays_Rooms_HospitalId_RoomId",
                        columns: x => new { x.HospitalId, x.RoomId },
                        principalTable: "Rooms",
                        principalColumns: new[] { "HospitalId", "Id" });
                });

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionBedStays_AdmissionId_FromUtc",
                table: "AdmissionBedStays",
                columns: new[] { "AdmissionId", "FromUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionBedStays_HospitalId",
                table: "AdmissionBedStays",
                column: "HospitalId");

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionBedStays_HospitalId_AdmissionId",
                table: "AdmissionBedStays",
                columns: new[] { "HospitalId", "AdmissionId" });

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionBedStays_HospitalId_BedId",
                table: "AdmissionBedStays",
                columns: new[] { "HospitalId", "BedId" });

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionBedStays_HospitalId_RoomId",
                table: "AdmissionBedStays",
                columns: new[] { "HospitalId", "RoomId" });

            // Existing admissions get one stay for the bed they are in (or left from), and their room-day charges become automatic ones.
            migrationBuilder.Sql(@"
INSERT INTO ""AdmissionBedStays"" (""Id"", ""CreatedAtUtc"", ""UpdatedAtUtc"", ""IsDeleted"", ""HospitalId"", ""AdmissionId"", ""BedId"", ""RoomId"", ""BedNumber"", ""WardName"", ""RoomLabel"", ""DailyRate"", ""FromUtc"", ""ToUtc"")
SELECT gen_random_uuid(), now() at time zone 'utc', now() at time zone 'utc', false, a.""HospitalId"", a.""Id"", a.""BedId"", a.""RoomId"", b.""BedNumber"", w.""Name"",
       CASE WHEN r.""Id"" IS NULL THEN NULL ELSE 'Room ' || r.""RoomNumber"" || ' (' || r.""PricingTier"" || ' ' || CASE WHEN r.""IsAc"" THEN 'AC' ELSE 'Non-AC' END || ')' END,
       a.""DailyRoomRate"", a.""AdmissionDate"", a.""DischargeDate""
FROM ""Admissions"" a
JOIN ""Beds"" b ON b.""Id"" = a.""BedId""
LEFT JOIN ""Wards"" w ON w.""Id"" = b.""WardId""
LEFT JOIN ""Rooms"" r ON r.""Id"" = a.""RoomId""
WHERE NOT a.""IsDeleted"";
UPDATE ""AdmissionCharges"" SET ""IsAuto"" = true WHERE ""Category"" = 'Room';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AdmissionBedStays");

            migrationBuilder.DropColumn(
                name: "IsAuto",
                table: "AdmissionCharges");
        }
    }
}
