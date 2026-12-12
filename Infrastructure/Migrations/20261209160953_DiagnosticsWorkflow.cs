using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HMS.API.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class DiagnosticsWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DiagnosticCatalogTests_Department_NameKey",
                table: "DiagnosticCatalogTests");

            migrationBuilder.DropColumn(
                name: "SampleId",
                table: "DiagnosticOrders");

            migrationBuilder.AlterColumn<string>(
                name: "ReleasedBy",
                table: "DiagnosticOrders",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BoxNumber",
                table: "DiagnosticOrders",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CollectedBy",
                table: "DiagnosticOrders",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ExternalExpectedOn",
                table: "DiagnosticOrders",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalLabName",
                table: "DiagnosticOrders",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalNote",
                table: "DiagnosticOrders",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExternalReceivedAtUtc",
                table: "DiagnosticOrders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExternalSentAtUtc",
                table: "DiagnosticOrders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SampleCollectedAtUtc",
                table: "DiagnosticOrders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VerifiedBy",
                table: "DiagnosticOrders",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VerifiedByTitle",
                table: "DiagnosticOrders",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "BaseTestId",
                table: "DiagnosticCatalogTests",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Category",
                table: "DiagnosticCatalogTests",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "HospitalId",
                table: "DiagnosticCatalogTests",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticCatalogTests_BaseTestId",
                table: "DiagnosticCatalogTests",
                column: "BaseTestId");

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticCatalogTests_HospitalId_Department_NameKey",
                table: "DiagnosticCatalogTests",
                columns: new[] { "HospitalId", "Department", "NameKey" });

            // The platform default list is re-read from the bundled seed (now with report headings, groups and choices).
            migrationBuilder.Sql("DELETE FROM \"DiagnosticCatalogTests\" WHERE \"HospitalId\" IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DiagnosticCatalogTests_BaseTestId",
                table: "DiagnosticCatalogTests");

            migrationBuilder.DropIndex(
                name: "IX_DiagnosticCatalogTests_HospitalId_Department_NameKey",
                table: "DiagnosticCatalogTests");

            migrationBuilder.DropColumn(
                name: "BoxNumber",
                table: "DiagnosticOrders");

            migrationBuilder.DropColumn(
                name: "CollectedBy",
                table: "DiagnosticOrders");

            migrationBuilder.DropColumn(
                name: "ExternalExpectedOn",
                table: "DiagnosticOrders");

            migrationBuilder.DropColumn(
                name: "ExternalLabName",
                table: "DiagnosticOrders");

            migrationBuilder.DropColumn(
                name: "ExternalNote",
                table: "DiagnosticOrders");

            migrationBuilder.DropColumn(
                name: "ExternalReceivedAtUtc",
                table: "DiagnosticOrders");

            migrationBuilder.DropColumn(
                name: "ExternalSentAtUtc",
                table: "DiagnosticOrders");

            migrationBuilder.DropColumn(
                name: "SampleCollectedAtUtc",
                table: "DiagnosticOrders");

            migrationBuilder.DropColumn(
                name: "VerifiedBy",
                table: "DiagnosticOrders");

            migrationBuilder.DropColumn(
                name: "VerifiedByTitle",
                table: "DiagnosticOrders");

            migrationBuilder.DropColumn(
                name: "BaseTestId",
                table: "DiagnosticCatalogTests");

            migrationBuilder.DropColumn(
                name: "Category",
                table: "DiagnosticCatalogTests");

            migrationBuilder.DropColumn(
                name: "HospitalId",
                table: "DiagnosticCatalogTests");

            migrationBuilder.AlterColumn<string>(
                name: "ReleasedBy",
                table: "DiagnosticOrders",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(150)",
                oldMaxLength: 150,
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SampleId",
                table: "DiagnosticOrders",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticCatalogTests_Department_NameKey",
                table: "DiagnosticCatalogTests",
                columns: new[] { "Department", "NameKey" });
        }
    }
}
