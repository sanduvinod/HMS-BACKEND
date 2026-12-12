using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HMS.API.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddHospitalModules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "HospitalModules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    ModuleKey = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    ChangedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ChangedBy = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HospitalModules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HospitalModules_Hospitals_HospitalId",
                        column: x => x.HospitalId,
                        principalTable: "Hospitals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_HospitalModules_HospitalId_ModuleKey",
                table: "HospitalModules",
                columns: new[] { "HospitalId", "ModuleKey" },
                unique: true);
            // Hospitals that exist today keep every module they use now (no behaviour change on upgrade). Hospitals created afterwards
            // start with the core only and are released from the Super Admin portal.
            migrationBuilder.Sql(@"
INSERT INTO ""HospitalModules"" (""Id"", ""HospitalId"", ""ModuleKey"", ""IsEnabled"", ""ChangedAtUtc"", ""ChangedBy"")
SELECT md5(random()::text || clock_timestamp()::text || h.""Id""::text || m.k)::uuid, h.""Id"", m.k, TRUE, now(), 'upgrade'
FROM ""Hospitals"" h CROSS JOIN (VALUES ('patients'),('appointments'),('op-billing'),('ip-billing'),('doctor-workspace'),('admissions'),('laboratory'),('radiology'),('pharmacy'),('memberships'),('nursing'),('housekeeping'),('doctors'),('employees'),('finance'),('doctor-payments'),('tasks'),('mrd'),('insurance'),('theatre'),('equipment')) AS m(k);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "HospitalModules");
        }
    }
}
