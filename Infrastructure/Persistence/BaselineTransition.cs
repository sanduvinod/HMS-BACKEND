using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Logging;

namespace HMS.Infrastructure.Persistence;

public static class BaselineTransition
{
    /// <summary>Columns and indexes the baseline had that a later migration removed on purpose (ReferredBy became a referral-doctor link).</summary>
    private static readonly HashSet<string> ColumnsDroppedLater = new(StringComparer.Ordinal) { "Patients.ReferredBy" };
    private static readonly HashSet<string> IndexesDroppedLater = new(StringComparer.Ordinal);

    private static readonly HashSet<string> DroppedLater = new(StringComparer.Ordinal) { "DiagnosticOrders", "DiagnosticTests", "DiagnosticTestPriceSchedules", "DiagnosticDepartments", "DiagnosticWorkflowTransitions" };

    public const string BaselineId = "20261208171421_Baseline";
    private const string ProductVersion = "8.0.11";

    public static readonly IReadOnlyList<string> LegacyIds = new[]
    {
        "20261112200209_InitialCreate",
        "20261118152800_AccessControlFoundation",
        "20261118153843_TenantKeysSafeDeletesNumbering",
        "20261118165824_OpReceipts",
        "20261118170634_AdmissionsWardBedsHistory",
        "20261118171528_DiagnosticsWorkflow",
        "20261118172806_PharmacyBatchesSales",
        "20261118173537_ClinicalRecords",
        "20261119015635_NursingAndIndents",
        "20261119024512_HousekeepingTasks",
        "20261119064545_Memberships",
        "20261119071206_OperationsModules",
        "20261119074722_PaymentConcurrency",
        "20261119075037_BackfillPaidTotals",
        "20261119075342_HospitalSettings",
        "20261120001934_CashLedger",
        "20261120041224_BillableServices",
        "20261122211000_DiagnosticDepartmentsAndWorkflows",
        "20261123001000_UserPasswordResetToken",
        "20261123010000_PlatformAdminUserRoles",
        "20261127164246_DynamicRoleBasedNavigation",
        "20261127173825_AddHospitalOnboardingDocuments",
        "20261127180546_AddPlatformSettings",
        "20261127181426_RemoveMenuAccessOverrides",
        "20261128184724_NotificationsFloorsLogoStaffRule",
        "20261203065931_PatientAlternatePhone",
        "20261203070021_BillableServiceUniquePerCategory",
        "20261203071351_EmployeeRemoveAssignedFloor",
        "20261203163340_PatientAgeOptionalDob",
        "20261203163405_PatientListIndexes",
        "20261203184511_DiscountAuthorities",
        "20261203201500_AdmissionChargeDoctor",
        "20261204173027_OutsideLabTracking",
        "20261204181822_PharmacyMasters",
        "20261205015119_PharmacyBatchSupplier",
        "20261205032030_PharmacySaleType",
        "20261206120000_UserLoginLookupIndexes",
        "20261206130000_NursingListIndexes",
        "20261206140000_PrescriptionListIndex",
        "20261206150000_ManagementListIndexes",
        "20261206160000_NotificationReadWatermark",
        "20261206170000_NotificationCompaction",
        "20261207100000_PlatformPermissionBackfill",
        "20261207100100_PlatformSettingsPermission",
        "20261207120000_LiveRowCountIndexes",
        "20261208145808_PharmacyWalkInCustomer",
        "20261208150321_DoctorRegistrationAndServiceDelete",
        "20261209000000_RegistrationFeeService",
        "20261209010000_AppointmentPaymentReference",
        "20261209010000_PatientListSortAndSearchIndexes",
        "20261209020000_BilledDiagnosticOrders"
    };

    private static readonly string[] RawIndexes =
    {
        "IX_Appointments_HospitalId_Live",
        "IX_CareTasks_HospitalId_Done_DueAtUtc_Id",
        "IX_DoctorEarnings_HospitalId_CreatedAtUtc_Id",
        "IX_NursingEntries_HospitalId_RecordedAtUtc_Id",
        "IX_Patients_HospitalId_CreatedAt_Live",
        "IX_Patients_HospitalId_Gender_Live",
        "IX_Patients_Trgm_City",
        "IX_Patients_Trgm_FullName",
        "IX_Patients_Trgm_Phone",
        "IX_Patients_Trgm_Uhid",
        "IX_Prescriptions_HospitalId_CreatedAtUtc_Id",
        "IX_Users_Email_lower",
        "IX_Users_Username_lower",
        "IX_VendorPayables_HospitalId_CreatedAtUtc_Id",
        "IX_WorkTasks_HospitalId_CreatedAtUtc_Id"
    };

    private static readonly string[] RawConstraints =
    {
        "CK_Employees_IdentityAndBankRequired",
        "FK_Employees_Users_HospitalId_UserId",
        "FK_UserRoles_Users_HospitalId_UserId"
    };

    public enum Outcome { NotNeeded, Converted }

    public static async Task<Outcome> EnsureAsync(AppDbContext context, ILogger? log = null)
    {
        var db = context.Database;
        var hasHistory = (await db.SqlQuery<bool>($"SELECT to_regclass('\"__EFMigrationsHistory\"') IS NOT NULL AS \"Value\"").ToListAsync()).Single();
        if (!hasHistory) return Outcome.NotNeeded;

        var applied = (await db.SqlQuery<string>($"SELECT \"MigrationId\" AS \"Value\" FROM \"__EFMigrationsHistory\"").ToListAsync()).ToHashSet(StringComparer.Ordinal);
        if (applied.Contains(BaselineId)) return Outcome.NotNeeded;
        var legacy = LegacyIds.ToHashSet(StringComparer.Ordinal);
        if (!applied.Any(legacy.Contains)) return Outcome.NotNeeded;

        var unknown = applied.Where(a => !legacy.Contains(a)).OrderBy(a => a).ToList();
        if (unknown.Count > 0)
            throw new InvalidOperationException($"The database has migration(s) this release does not know: {string.Join(", ", unknown)}. Nothing was changed.");
        var missing = LegacyIds.Where(l => !applied.Contains(l)).ToList();
        if (missing.Count > 0)
            throw new InvalidOperationException(
                $"The database is at '{LegacyIds.TakeWhile(applied.Contains).LastOrDefault() ?? "none"}' and is missing {missing.Count} earlier migration(s), starting with '{missing[0]}'. " +
                $"The old migrations were replaced by one baseline, so this database must first be brought up to '{LegacyIds[^1]}' with the previous release (run its `HMS.API migrate`). Nothing was changed.");

        var problems = await SchemaProblemsAsync(context);
        if (problems.Count > 0)
            throw new InvalidOperationException("The database has every old migration but its schema does not match the baseline, so its migration history was not changed:\n - " + string.Join("\n - ", problems.Take(25)));

        await using var tx = await db.BeginTransactionAsync();
        var removed = await db.ExecuteSqlRawAsync("DELETE FROM \"__EFMigrationsHistory\" WHERE \"MigrationId\" = ANY({0})", new object[] { LegacyIds.ToArray() });
        await db.ExecuteSqlRawAsync("INSERT INTO \"__EFMigrationsHistory\" (\"MigrationId\", \"ProductVersion\") VALUES ({0}, {1})", BaselineId, ProductVersion);
        await tx.CommitAsync();
        log?.LogInformation("[DB MIGRATION] Replaced {Count} old migration history row(s) with the baseline '{Baseline}'. No table or data was changed.", removed, BaselineId);
        return Outcome.Converted;
    }

    public static async Task<List<string>> SchemaProblemsAsync(AppDbContext context)
    {
        var db = context.Database;
        var problems = new List<string>();
        static string Norm(string n) => n.Length > 62 ? n[..62] : n;

        var columns = (await db.SqlQuery<string>($"SELECT table_name || '.' || column_name AS \"Value\" FROM information_schema.columns WHERE table_schema = 'public'").ToListAsync()).ToHashSet(StringComparer.Ordinal);
        var indexes = (await db.SqlQuery<string>($"SELECT indexname AS \"Value\" FROM pg_indexes WHERE schemaname = 'public'").ToListAsync()).Select(Norm).ToHashSet(StringComparer.Ordinal);
        var constraints = (await db.SqlQuery<string>($"SELECT conname AS \"Value\" FROM pg_constraint WHERE connamespace = 'public'::regnamespace").ToListAsync()).Select(Norm).ToHashSet(StringComparer.Ordinal);
        var trgm = (await db.SqlQuery<bool>($"SELECT EXISTS (SELECT 1 FROM pg_extension WHERE extname = 'pg_trgm') AS \"Value\"").ToListAsync()).Single();
        if (!trgm) problems.Add("extension pg_trgm");

        foreach (var entity in new HMS.API.Infrastructure.Migrations.Baseline().TargetModel.GetEntityTypes())
        {
            var table = entity.GetTableName();
            if (table == null || DroppedLater.Contains(table)) continue;
            var storeObject = StoreObjectIdentifier.Table(table, entity.GetSchema());
            foreach (var p in entity.GetProperties())
            {
                var col = p.GetColumnName(storeObject);
                if (col != null && col != "xmin" && !ColumnsDroppedLater.Contains(table + "." + col) && !columns.Contains(table + "." + col)) problems.Add($"column {table}.{col}");
            }
            foreach (var i in entity.GetIndexes())
            {
                var name = i.GetDatabaseName(storeObject);
                if (name != null && !indexes.Contains(Norm(name))) problems.Add($"index {name}");
            }
            foreach (var fk in entity.GetForeignKeys())
            {
                var name = fk.GetConstraintName(storeObject, StoreObjectIdentifier.Table(fk.PrincipalEntityType.GetTableName()!, fk.PrincipalEntityType.GetSchema()));
                if (name != null && !constraints.Contains(Norm(name))) problems.Add($"foreign key {name}");
            }
            foreach (var c in entity.GetCheckConstraints())
                if (!constraints.Contains(Norm(c.Name))) problems.Add($"check constraint {c.Name}");
        }
        foreach (var i in RawIndexes) if (!IndexesDroppedLater.Contains(i) && !indexes.Contains(Norm(i))) problems.Add($"index {i}");
        foreach (var c in RawConstraints) if (!constraints.Contains(Norm(c))) problems.Add($"constraint {c}");
        return problems.Distinct().OrderBy(p => p).ToList();
    }
}
