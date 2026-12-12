using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HMS.API.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class DoctorShareConfigAndFiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string[]>(
                name: "BankDetailFileKeys",
                table: "Employees",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            migrationBuilder.AddColumn<string[]>(
                name: "CertificateFileKeys",
                table: "Employees",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            migrationBuilder.AddColumn<decimal>(
                name: "IpConsultationDoctorAmount",
                table: "DoctorTariffSchedules",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "IpConsultationHospitalAmount",
                table: "DoctorTariffSchedules",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "IpLaboratorySharePercentage",
                table: "DoctorTariffSchedules",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "IpPharmacySharePercentage",
                table: "DoctorTariffSchedules",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "IpRadiologySharePercentage",
                table: "DoctorTariffSchedules",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "IpServicesSharePercentage",
                table: "DoctorTariffSchedules",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OpConsultationDoctorAmount",
                table: "DoctorTariffSchedules",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OpConsultationHospitalAmount",
                table: "DoctorTariffSchedules",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OpLaboratorySharePercentage",
                table: "DoctorTariffSchedules",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OpPharmacySharePercentage",
                table: "DoctorTariffSchedules",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OpRadiologySharePercentage",
                table: "DoctorTariffSchedules",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OpServicesSharePercentage",
                table: "DoctorTariffSchedules",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BankDetailFileKeys",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "CertificateFileKeys",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "IpConsultationDoctorAmount",
                table: "DoctorTariffSchedules");

            migrationBuilder.DropColumn(
                name: "IpConsultationHospitalAmount",
                table: "DoctorTariffSchedules");

            migrationBuilder.DropColumn(
                name: "IpLaboratorySharePercentage",
                table: "DoctorTariffSchedules");

            migrationBuilder.DropColumn(
                name: "IpPharmacySharePercentage",
                table: "DoctorTariffSchedules");

            migrationBuilder.DropColumn(
                name: "IpRadiologySharePercentage",
                table: "DoctorTariffSchedules");

            migrationBuilder.DropColumn(
                name: "IpServicesSharePercentage",
                table: "DoctorTariffSchedules");

            migrationBuilder.DropColumn(
                name: "OpConsultationDoctorAmount",
                table: "DoctorTariffSchedules");

            migrationBuilder.DropColumn(
                name: "OpConsultationHospitalAmount",
                table: "DoctorTariffSchedules");

            migrationBuilder.DropColumn(
                name: "OpLaboratorySharePercentage",
                table: "DoctorTariffSchedules");

            migrationBuilder.DropColumn(
                name: "OpPharmacySharePercentage",
                table: "DoctorTariffSchedules");

            migrationBuilder.DropColumn(
                name: "OpRadiologySharePercentage",
                table: "DoctorTariffSchedules");

            migrationBuilder.DropColumn(
                name: "OpServicesSharePercentage",
                table: "DoctorTariffSchedules");
        }
    }
}
