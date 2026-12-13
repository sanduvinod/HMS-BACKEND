using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HMS.API.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ReferralDoctorLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ReferralDoctorId",
                table: "Patients",
                type: "uuid",
                nullable: true);

            // Link patients already saved under a registration (by the name and phone copied at the time) to that registration, so their shares keep flowing to it.
            // A name shared by two registrations is only linked when the phone also matches.
            migrationBuilder.Sql(@"
UPDATE ""Patients"" p SET ""ReferralDoctorId"" = r.""Id""
FROM ""ReferralDoctors"" r
WHERE p.""RegistrationName"" IS NOT NULL AND r.""HospitalId"" = p.""HospitalId"" AND lower(r.""Name"") = lower(p.""RegistrationName"")
  AND (COALESCE(p.""RegistrationPhone"", '') = '' OR regexp_replace(COALESCE(r.""Phone"", ''), '\D', '', 'g') = regexp_replace(p.""RegistrationPhone"", '\D', '', 'g'));");

            // The separate free-text Referral Doctor field is gone; the registration is the only referral record.
            migrationBuilder.DropColumn(
                name: "ReferredBy",
                table: "Patients");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ReferralDoctorId",
                table: "Patients");

            migrationBuilder.AddColumn<string>(
                name: "ReferredBy",
                table: "Patients",
                type: "text",
                nullable: true);
        }
    }
}
