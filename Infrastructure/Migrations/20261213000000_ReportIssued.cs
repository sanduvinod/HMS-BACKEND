using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HMS.API.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ReportIssued : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ReportIssuedAtUtc",
                table: "PharmacySales",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReportIssuedBy",
                table: "PharmacySales",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReportIssuedAtUtc",
                table: "OpInvoices",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReportIssuedBy",
                table: "OpInvoices",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReportIssuedAtUtc",
                table: "Admissions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReportIssuedBy",
                table: "Admissions",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ReportIssuedAtUtc",
                table: "PharmacySales");

            migrationBuilder.DropColumn(
                name: "ReportIssuedBy",
                table: "PharmacySales");

            migrationBuilder.DropColumn(
                name: "ReportIssuedAtUtc",
                table: "OpInvoices");

            migrationBuilder.DropColumn(
                name: "ReportIssuedBy",
                table: "OpInvoices");

            migrationBuilder.DropColumn(
                name: "ReportIssuedAtUtc",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "ReportIssuedBy",
                table: "Admissions");
        }
    }
}
