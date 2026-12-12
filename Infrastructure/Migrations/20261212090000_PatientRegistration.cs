using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HMS.API.Infrastructure.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(HMS.Infrastructure.Persistence.AppDbContext))]
    [Migration("20261212090000_PatientRegistration")]
    public partial class PatientRegistration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(name: "RegistrationName", table: "Patients", type: "text", nullable: true);
            migrationBuilder.AddColumn<string>(name: "RegistrationPhone", table: "Patients", type: "text", nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "RegistrationName", table: "Patients");
            migrationBuilder.DropColumn(name: "RegistrationPhone", table: "Patients");
        }
    }
}
