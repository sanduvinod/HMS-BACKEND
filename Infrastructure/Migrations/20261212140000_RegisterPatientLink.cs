using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HMS.API.Infrastructure.Migrations
{
    /// <summary>Patient registers (MRD, Insurance / TPA, Operation theatre) get a real PatientId column so doctor-level access can filter them in the database.</summary>
    [DbContext(typeof(HMS.Infrastructure.Persistence.AppDbContext))]
    [Migration("20261212140000_RegisterPatientLink")]
    public partial class RegisterPatientLink : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(name: "PatientId", table: "RegisterRecords", type: "uuid", nullable: true);
            migrationBuilder.CreateIndex(name: "IX_RegisterRecords_HospitalId_PatientId", table: "RegisterRecords", columns: new[] { "HospitalId", "PatientId" });

            // Existing records already keep the patient id inside FieldsJson; copy it into the column (only well-formed ids).
            migrationBuilder.Sql(@"
UPDATE ""RegisterRecords""
SET ""PatientId"" = (""FieldsJson""->>'patient')::uuid
WHERE ""Module"" IN ('MRD', 'Insurance / TPA', 'Operation theatre')
  AND ""FieldsJson""->>'patient' ~* '^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$';");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(name: "IX_RegisterRecords_HospitalId_PatientId", table: "RegisterRecords");
            migrationBuilder.DropColumn(name: "PatientId", table: "RegisterRecords");
        }
    }
}
