using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HMS.API.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AppointmentInvoiceLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "InvoiceId",
                table: "Appointments",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Appointments_HospitalId_InvoiceId",
                table: "Appointments",
                columns: new[] { "HospitalId", "InvoiceId" });

            migrationBuilder.AddForeignKey(
                name: "FK_Appointments_OpInvoices_HospitalId_InvoiceId",
                table: "Appointments",
                columns: new[] { "HospitalId", "InvoiceId" },
                principalTable: "OpInvoices",
                principalColumns: new[] { "HospitalId", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Appointments_OpInvoices_HospitalId_InvoiceId",
                table: "Appointments");

            migrationBuilder.DropIndex(
                name: "IX_Appointments_HospitalId_InvoiceId",
                table: "Appointments");

            migrationBuilder.DropColumn(
                name: "InvoiceId",
                table: "Appointments");
        }
    }
}
