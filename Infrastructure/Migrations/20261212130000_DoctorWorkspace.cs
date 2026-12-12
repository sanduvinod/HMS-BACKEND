using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HMS.API.Infrastructure.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(HMS.Infrastructure.Persistence.AppDbContext))]
    [Migration("20261212130000_DoctorWorkspace")]
    public partial class DoctorWorkspace : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(name: "ConsultationId", table: "DiagnosticOrders", type: "uuid", nullable: true);
            migrationBuilder.AddColumn<Guid>(name: "DoctorId", table: "DiagnosticOrders", type: "uuid", nullable: true);
            migrationBuilder.AddColumn<Guid>(name: "OrderBatchId", table: "DiagnosticOrders", type: "uuid", nullable: true);

            migrationBuilder.CreateTable(
                name: "DoctorOrderBatches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HospitalId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestKey = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    DoctorId = table.Column<Guid>(type: "uuid", nullable: false),
                    AppointmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    AdmissionId = table.Column<Guid>(type: "uuid", nullable: true),
                    ConsultationId = table.Column<Guid>(type: "uuid", nullable: true),
                    CareType = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    SummaryJson = table.Column<string>(type: "jsonb", nullable: false, defaultValue: "{}"),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table => { table.PrimaryKey("PK_DoctorOrderBatches", x => x.Id); });

            migrationBuilder.CreateIndex(name: "IX_DoctorOrderBatches_HospitalId_PatientId_CreatedAtUtc", table: "DoctorOrderBatches",
                columns: new[] { "HospitalId", "PatientId", "CreatedAtUtc" });
            migrationBuilder.CreateIndex(name: "IX_DoctorOrderBatches_HospitalId_RequestKey", table: "DoctorOrderBatches",
                columns: new[] { "HospitalId", "RequestKey" }, unique: true, filter: "NOT \"IsDeleted\"");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "DoctorOrderBatches");
            migrationBuilder.DropColumn(name: "ConsultationId", table: "DiagnosticOrders");
            migrationBuilder.DropColumn(name: "DoctorId", table: "DiagnosticOrders");
            migrationBuilder.DropColumn(name: "OrderBatchId", table: "DiagnosticOrders");
        }
    }
}
