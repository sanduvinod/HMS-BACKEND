using HMS.Infrastructure.Persistence;
using HMS.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;

namespace HMS.Tests;

[Collection("api")]
public sealed class BaselineTransitionTests
{
    private readonly TestEnvironment _env;
    public BaselineTransitionTests(TestEnvironment env) => _env = env;

    private async Task<(string Name, string Connection, string Admin)> NewDatabaseAsync()
    {
        var name = "hms_test_" + Guid.NewGuid().ToString("N")[..12];
        var admin = new NpgsqlConnectionStringBuilder(_env.ConnectionString) { Database = "postgres" }.ConnectionString;
        await Exec(admin, $"CREATE DATABASE \"{name}\"");
        return (name, new NpgsqlConnectionStringBuilder(_env.ConnectionString) { Database = name }.ConnectionString, admin);
    }

    private static async Task DropAsync(string name, string admin)
    {
        NpgsqlConnection.ClearAllPools();
        await Exec(admin, $"DROP DATABASE IF EXISTS \"{name}\" WITH (FORCE)");
    }

    private static async Task<object?> Exec(string connection, string sql)
    {
        await using var conn = new NpgsqlConnection(connection);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        return await cmd.ExecuteScalarAsync();
    }

    private static AppDbContext Context(string connection) => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options, new NoUser());

    private static async Task MigrateAsync(string connection)
    {
        await using var c = Context(connection);
        await c.GetService<IMigrator>().MigrateAsync();
    }

    private static async Task<string> HistoryAsync(string connection) =>
        (string)(await Exec(connection, "SELECT coalesce(string_agg(\"MigrationId\", ',' ORDER BY \"MigrationId\"), '') FROM \"__EFMigrationsHistory\"") ?? "");

    private static async Task PretendOldAsync(string connection, IEnumerable<string> ids)
    {
        await Exec(connection, "DELETE FROM \"__EFMigrationsHistory\"");
        foreach (var id in ids) await Exec(connection, $"INSERT INTO \"__EFMigrationsHistory\" (\"MigrationId\", \"ProductVersion\") VALUES ('{id}', '8.0.11')");
    }

    [Fact]
    public async Task Fresh_database_gets_the_baseline_and_matches_the_model()
    {
        var db = await NewDatabaseAsync();
        try
        {
            await using (var c = Context(db.Connection)) Assert.Equal(BaselineTransition.Outcome.NotNeeded, await BaselineTransition.EnsureAsync(c));
            await MigrateAsync(db.Connection);
            Assert.StartsWith(BaselineTransition.BaselineId, await HistoryAsync(db.Connection));
            await using var ctx = Context(db.Connection);
            Assert.Empty(await ctx.Database.GetPendingMigrationsAsync());
            Assert.Empty(await BaselineTransition.SchemaProblemsAsync(ctx));
        }
        finally { await DropAsync(db.Name, db.Admin); }
    }

    [Fact]
    public async Task Old_database_is_switched_to_the_baseline_without_touching_data_and_a_repeat_does_nothing()
    {
        var db = await NewDatabaseAsync();
        try
        {
            await MigrateAsync(db.Connection);
            await using (var seed = Context(db.Connection))
            {
                seed.Hospitals.Add(new HMS.Domain.Entities.Hospital { Id = Guid.NewGuid(), Code = "KEEP", Name = "Keep Me", ContactEmail = "a@b.c", ContactPhone = "1", AddressLine1 = "x", City = "c", State = "s", PostalCode = "1", IsActive = true });
                await seed.SaveChangesAsync();
            }
            var before = await Exec(db.Connection, "SELECT md5(string_agg(h::text, ',' ORDER BY \"Id\")) FROM \"Hospitals\" h");
            await Exec(db.Connection, "ALTER TABLE \"RegisterRecords\" DROP COLUMN \"PatientId\"");
            await Exec(db.Connection, "ALTER TABLE \"Patients\" DROP COLUMN \"RegistrationName\", DROP COLUMN \"RegistrationPhone\"");
            await Exec(db.Connection, "ALTER TABLE \"Employees\" DROP COLUMN \"BankDetailFileKeys\", DROP COLUMN \"CertificateFileKeys\"");
            await Exec(db.Connection, "ALTER TABLE \"DoctorTariffSchedules\" DROP COLUMN \"IpConsultationDoctorAmount\", DROP COLUMN \"IpConsultationHospitalAmount\", DROP COLUMN \"IpLaboratorySharePercentage\", DROP COLUMN \"IpPharmacySharePercentage\", DROP COLUMN \"IpRadiologySharePercentage\", DROP COLUMN \"IpServicesSharePercentage\", DROP COLUMN \"OpConsultationDoctorAmount\", DROP COLUMN \"OpConsultationHospitalAmount\", DROP COLUMN \"OpLaboratorySharePercentage\", DROP COLUMN \"OpPharmacySharePercentage\", DROP COLUMN \"OpRadiologySharePercentage\", DROP COLUMN \"OpServicesSharePercentage\"");
            await Exec(db.Connection, "ALTER TABLE \"ReferralDoctors\" DROP COLUMN \"AadhaarNumber\", DROP COLUMN \"BankAccountNumber\", DROP COLUMN \"BankDetailFileKeys\", DROP COLUMN \"BankIfsc\", DROP COLUMN \"BankName\", DROP COLUMN \"CertificateFileKeys\", DROP COLUMN \"IpConsultationAmount\", DROP COLUMN \"IpConsultationSharePercentage\", DROP COLUMN \"IpHospitalAmount\", DROP COLUMN \"IpHospitalSharePercentage\", DROP COLUMN \"IpLaboratorySharePercentage\", DROP COLUMN \"IpPharmacySharePercentage\", DROP COLUMN \"IpRadiologySharePercentage\", DROP COLUMN \"IpServicesSharePercentage\", DROP COLUMN \"OpConsultationAmount\", DROP COLUMN \"OpConsultationSharePercentage\", DROP COLUMN \"OpHospitalAmount\", DROP COLUMN \"OpHospitalSharePercentage\", DROP COLUMN \"OpLaboratorySharePercentage\", DROP COLUMN \"OpPharmacySharePercentage\", DROP COLUMN \"OpRadiologySharePercentage\", DROP COLUMN \"OpServicesSharePercentage\", DROP COLUMN \"PanNumber\"");
            await Exec(db.Connection, "DROP TABLE \"RoleTemplates\"");
            await Exec(db.Connection, "DROP TABLE \"PlatformRoles\"");
            await Exec(db.Connection, "DROP TABLE \"PayoutEntries\"");
            await Exec(db.Connection, "DROP TABLE \"PayoutSettlements\"");
            await Exec(db.Connection, "DROP TABLE \"PayoutCollectionMarks\"");
            await Exec(db.Connection, "ALTER TABLE \"OpInvoices\" DROP COLUMN \"DoctorId\"");
            await Exec(db.Connection, "DROP TABLE \"DoctorOrderBatches\"");
            await Exec(db.Connection, "DROP TABLE \"PatientDoctorAssignments\"");
            await Exec(db.Connection, "DROP TABLE \"PatientAssignments\"");
            await Exec(db.Connection, "DROP TABLE \"PatientVitals\"");
            await Exec(db.Connection, "DROP TABLE \"VitalsRequests\"");
            await Exec(db.Connection, "DROP TABLE \"NursingServiceRequests\"");
            await Exec(db.Connection, "ALTER TABLE \"Floors\" DROP COLUMN \"ServesOutpatients\"");
            await Exec(db.Connection, "DROP TABLE \"HospitalModules\"");
            await Exec(db.Connection, "ALTER TABLE \"Users\" DROP COLUMN \"FailedLoginCount\", DROP COLUMN \"LockedUntilUtc\"");
            await Exec(db.Connection, "ALTER TABLE \"OpInvoices\" DROP COLUMN \"AdvanceHeld\"");
            await Exec(db.Connection, "ALTER TABLE \"Appointments\" DROP COLUMN \"InvoiceId\"");
            await Exec(db.Connection, "DROP TABLE \"AdmissionBedStays\"");
            await Exec(db.Connection, "ALTER TABLE \"AdmissionCharges\" DROP COLUMN \"IsAuto\"");
            await Exec(db.Connection, "DROP TABLE \"DiagnosticOrders\"");
            await Exec(db.Connection, "DROP TABLE \"DiagnosticCatalogTests\"");
            await Exec(db.Connection, "ALTER TABLE \"Patients\" DROP COLUMN \"Title\"");
            await Exec(db.Connection, "ALTER TABLE \"Patients\" DROP COLUMN \"ReferralDoctorId\", ADD COLUMN \"ReferredBy\" text");
            await Exec(db.Connection, "ALTER TABLE \"PharmacySales\" DROP COLUMN \"ReportIssuedAtUtc\", DROP COLUMN \"ReportIssuedBy\"");
            await Exec(db.Connection, "ALTER TABLE \"OpInvoices\" DROP COLUMN \"ReportIssuedAtUtc\", DROP COLUMN \"ReportIssuedBy\"");
            await Exec(db.Connection, "ALTER TABLE \"Admissions\" DROP COLUMN \"ReportIssuedAtUtc\", DROP COLUMN \"ReportIssuedBy\"");
            await Exec(db.Connection, "DROP TABLE \"ExternalProviders\"");
            await PretendOldAsync(db.Connection, BaselineTransition.LegacyIds);

            await using (var c = Context(db.Connection)) Assert.Equal(BaselineTransition.Outcome.Converted, await BaselineTransition.EnsureAsync(c));
            Assert.Equal(BaselineTransition.BaselineId, await HistoryAsync(db.Connection));
            Assert.Equal(before, await Exec(db.Connection, "SELECT md5(string_agg(h::text, ',' ORDER BY \"Id\")) FROM \"Hospitals\" h"));

            await using (var c = Context(db.Connection)) Assert.Equal(BaselineTransition.Outcome.NotNeeded, await BaselineTransition.EnsureAsync(c));
            Assert.Equal(BaselineTransition.BaselineId, await HistoryAsync(db.Connection));
            await using (var ctx = Context(db.Connection)) Assert.Equal(new[] { "20261209035418_AddHospitalModules", "20261209142003_DropLaboratoryAndRadiology", "20261209155353_LaboratoryAndRadiology", "20261209160953_DiagnosticsWorkflow", "20261209165722_AdmissionBedStays", "20261209174833_AppointmentInvoiceLink", "20261209175808_OpInvoiceAdvanceHeld", "20261209190010_LoginLockoutInDatabase", "20261211210605_CreationsRoleTemplates", "20261211212743_DoctorShareConfigAndFiles", "20261211213843_ReferralDoctorFeesIdentityDocs", "20261212090000_PatientRegistration", "20261212100000_NursingCareWorkflow", "20261212110000_PatientAssignments", "20261212120000_DoctorPatientAssignments", "20261212130000_DoctorWorkspace", "20261212140000_RegisterPatientLink", "20261212150000_SyncPayoutsAndWorkspaceSchema", "20261212200000_PatientTitle", "20261212210000_ReferralDoctorLink", "20261213000000_ReportIssued", "20261213000100_ReportIssuedDiagnostics", "20261213010000_ExternalProviders", "20261213020000_PatientGenderKept" }, (await ctx.Database.GetPendingMigrationsAsync()).ToArray());

            await MigrateAsync(db.Connection);
            Assert.Equal(before, await Exec(db.Connection, "SELECT md5(string_agg(h::text, ',' ORDER BY \"Id\")) FROM \"Hospitals\" h"));
            Assert.Equal(21L, Convert.ToInt64(await Exec(db.Connection, "SELECT count(*) FROM \"HospitalModules\" WHERE \"IsEnabled\"")));
        }
        finally { await DropAsync(db.Name, db.Admin); }
    }

    [Fact]
    public async Task Partly_migrated_old_database_is_refused_and_left_unchanged()
    {
        var db = await NewDatabaseAsync();
        try
        {
            await MigrateAsync(db.Connection);
            await PretendOldAsync(db.Connection, BaselineTransition.LegacyIds.Take(BaselineTransition.LegacyIds.Count - 1));
            var before = await HistoryAsync(db.Connection);
            await using (var c = Context(db.Connection)) await Assert.ThrowsAsync<InvalidOperationException>(() => BaselineTransition.EnsureAsync(c));
            Assert.Equal(before, await HistoryAsync(db.Connection));
        }
        finally { await DropAsync(db.Name, db.Admin); }
    }

    [Fact]
    public async Task Unknown_migration_id_is_refused_and_left_unchanged()
    {
        var db = await NewDatabaseAsync();
        try
        {
            await MigrateAsync(db.Connection);
            await PretendOldAsync(db.Connection, BaselineTransition.LegacyIds.Append("29990101000000_Unknown"));
            var before = await HistoryAsync(db.Connection);
            await using (var c = Context(db.Connection)) await Assert.ThrowsAsync<InvalidOperationException>(() => BaselineTransition.EnsureAsync(c));
            Assert.Equal(before, await HistoryAsync(db.Connection));
        }
        finally { await DropAsync(db.Name, db.Admin); }
    }

    [Fact]
    public async Task Old_database_whose_schema_does_not_match_is_refused_and_left_unchanged()
    {
        var db = await NewDatabaseAsync();
        try
        {
            await MigrateAsync(db.Connection);
            await Exec(db.Connection, "DROP INDEX \"IX_Users_Username_lower\"");
            await PretendOldAsync(db.Connection, BaselineTransition.LegacyIds);
            var before = await HistoryAsync(db.Connection);
            await using (var c = Context(db.Connection)) await Assert.ThrowsAsync<InvalidOperationException>(() => BaselineTransition.EnsureAsync(c));
            Assert.Equal(before, await HistoryAsync(db.Connection));
        }
        finally { await DropAsync(db.Name, db.Admin); }
    }
}
