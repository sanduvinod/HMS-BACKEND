using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HMS.API.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ReferralDoctorFeesIdentityDocs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AadhaarNumber",
                table: "ReferralDoctors",
                type: "character varying(12)",
                maxLength: 12,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BankAccountNumber",
                table: "ReferralDoctors",
                type: "character varying(18)",
                maxLength: 18,
                nullable: true);

            migrationBuilder.AddColumn<string[]>(
                name: "BankDetailFileKeys",
                table: "ReferralDoctors",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            migrationBuilder.AddColumn<string>(
                name: "BankIfsc",
                table: "ReferralDoctors",
                type: "character varying(11)",
                maxLength: 11,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BankName",
                table: "ReferralDoctors",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string[]>(
                name: "CertificateFileKeys",
                table: "ReferralDoctors",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            migrationBuilder.AddColumn<decimal>(
                name: "IpConsultationAmount",
                table: "ReferralDoctors",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "IpConsultationSharePercentage",
                table: "ReferralDoctors",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "IpHospitalAmount",
                table: "ReferralDoctors",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "IpHospitalSharePercentage",
                table: "ReferralDoctors",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "IpLaboratorySharePercentage",
                table: "ReferralDoctors",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "IpPharmacySharePercentage",
                table: "ReferralDoctors",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "IpRadiologySharePercentage",
                table: "ReferralDoctors",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "IpServicesSharePercentage",
                table: "ReferralDoctors",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OpConsultationAmount",
                table: "ReferralDoctors",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OpConsultationSharePercentage",
                table: "ReferralDoctors",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OpHospitalAmount",
                table: "ReferralDoctors",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OpHospitalSharePercentage",
                table: "ReferralDoctors",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OpLaboratorySharePercentage",
                table: "ReferralDoctors",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OpPharmacySharePercentage",
                table: "ReferralDoctors",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OpRadiologySharePercentage",
                table: "ReferralDoctors",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OpServicesSharePercentage",
                table: "ReferralDoctors",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PanNumber",
                table: "ReferralDoctors",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AadhaarNumber",
                table: "ReferralDoctors");

            migrationBuilder.DropColumn(
                name: "BankAccountNumber",
                table: "ReferralDoctors");

            migrationBuilder.DropColumn(
                name: "BankDetailFileKeys",
                table: "ReferralDoctors");

            migrationBuilder.DropColumn(
                name: "BankIfsc",
                table: "ReferralDoctors");

            migrationBuilder.DropColumn(
                name: "BankName",
                table: "ReferralDoctors");

            migrationBuilder.DropColumn(
                name: "CertificateFileKeys",
                table: "ReferralDoctors");

            migrationBuilder.DropColumn(
                name: "IpConsultationAmount",
                table: "ReferralDoctors");

            migrationBuilder.DropColumn(
                name: "IpConsultationSharePercentage",
                table: "ReferralDoctors");

            migrationBuilder.DropColumn(
                name: "IpHospitalAmount",
                table: "ReferralDoctors");

            migrationBuilder.DropColumn(
                name: "IpHospitalSharePercentage",
                table: "ReferralDoctors");

            migrationBuilder.DropColumn(
                name: "IpLaboratorySharePercentage",
                table: "ReferralDoctors");

            migrationBuilder.DropColumn(
                name: "IpPharmacySharePercentage",
                table: "ReferralDoctors");

            migrationBuilder.DropColumn(
                name: "IpRadiologySharePercentage",
                table: "ReferralDoctors");

            migrationBuilder.DropColumn(
                name: "IpServicesSharePercentage",
                table: "ReferralDoctors");

            migrationBuilder.DropColumn(
                name: "OpConsultationAmount",
                table: "ReferralDoctors");

            migrationBuilder.DropColumn(
                name: "OpConsultationSharePercentage",
                table: "ReferralDoctors");

            migrationBuilder.DropColumn(
                name: "OpHospitalAmount",
                table: "ReferralDoctors");

            migrationBuilder.DropColumn(
                name: "OpHospitalSharePercentage",
                table: "ReferralDoctors");

            migrationBuilder.DropColumn(
                name: "OpLaboratorySharePercentage",
                table: "ReferralDoctors");

            migrationBuilder.DropColumn(
                name: "OpPharmacySharePercentage",
                table: "ReferralDoctors");

            migrationBuilder.DropColumn(
                name: "OpRadiologySharePercentage",
                table: "ReferralDoctors");

            migrationBuilder.DropColumn(
                name: "OpServicesSharePercentage",
                table: "ReferralDoctors");

            migrationBuilder.DropColumn(
                name: "PanNumber",
                table: "ReferralDoctors");
        }
    }
}
