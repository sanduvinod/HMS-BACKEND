using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HMS.API.Infrastructure.Migrations
{
    /// <summary>Patients get a title (Mr., Mrs., Ms., Master). Gender stays as its own column.</summary>
    [DbContext(typeof(HMS.Infrastructure.Persistence.AppDbContext))]
    [Migration("20261212200000_PatientTitle")]
    public partial class PatientTitle : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(name: "Title", table: "Patients", type: "character varying(10)", maxLength: 10, nullable: false, defaultValue: "");

            // Gender stays as its own column; the title only pre-fills it in the form. Old rows get a title that matches their gender.
            // Girls and women get Ms. (the old data cannot tell Mrs. from Ms.), boys under 13 get Master, and rows whose gender was
            // Other / Not specified keep an empty title until someone picks one.
            migrationBuilder.Sql(@"
UPDATE ""Patients"" SET ""Title"" = CASE
    WHEN lower(trim(""Gender"")) = 'female' THEN 'Ms.'
    WHEN lower(trim(""Gender"")) = 'male' AND COALESCE(""AgeYears"", CASE WHEN ""Dob"" IS NULL THEN NULL ELSE date_part('year', age(""Dob""))::int END, 99) < 13 THEN 'Master'
    WHEN lower(trim(""Gender"")) = 'male' THEN 'Mr.'
    ELSE '' END;");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "Title", table: "Patients");
        }
    }
}
