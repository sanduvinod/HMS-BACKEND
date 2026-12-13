using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HMS.API.Infrastructure.Migrations
{
    /// <summary>
    /// Gender stays a real column next to the new title. An earlier draft of the title migration dropped it, so a database that already ran that
    /// draft gets the column (and its index) back here, filled from the title. A database that never lost it is left as it is.
    /// </summary>
    [DbContext(typeof(HMS.Infrastructure.Persistence.AppDbContext))]
    [Migration("20261213020000_PatientGenderKept")]
    public partial class PatientGenderKept : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"ALTER TABLE ""Patients"" ADD COLUMN IF NOT EXISTS ""Gender"" text NOT NULL DEFAULT '';");
            migrationBuilder.Sql(@"
UPDATE ""Patients"" SET ""Gender"" = CASE
    WHEN ""Title"" IN ('Mr.', 'Master') THEN 'Male'
    WHEN ""Title"" IN ('Mrs.', 'Ms.') THEN 'Female'
    ELSE 'Other' END
WHERE trim(""Gender"") = '';");
            migrationBuilder.Sql(@"ALTER TABLE ""Patients"" ALTER COLUMN ""Gender"" DROP DEFAULT;");
            migrationBuilder.Sql(@"CREATE INDEX IF NOT EXISTS ""IX_Patients_HospitalId_Gender_Live"" ON public.""Patients"" USING btree (""HospitalId"", ""Gender"") INCLUDE (""RegisteredDate"") WHERE (NOT ""IsDeleted"");");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Nothing to undo: the column is part of the baseline.
        }
    }
}
