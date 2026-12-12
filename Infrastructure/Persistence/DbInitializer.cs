using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;
using HMS.Domain.Entities;
using HMS.Infrastructure.Services;

using HMS.Application.Common.Interfaces;
using HMS.Application.Security;

namespace HMS.Infrastructure.Persistence;

public static class DbInitializer
{
    public static bool IsLocalDatabase(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString)) return false;
        try
        {
            var host = new NpgsqlConnectionStringBuilder(connectionString).Host?.Trim().ToLowerInvariant();
            return host is "localhost" or "127.0.0.1" or "::1" or "[::1]";
        }
        catch { return false; }
    }

    public static string ResolveConnectionString(IConfiguration configuration)
    {
        var connStr = configuration.GetConnectionString("DefaultConnection");
        if (!string.IsNullOrWhiteSpace(connStr)) return connStr;

        connStr = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
               ?? Environment.GetEnvironmentVariable("ConnectionStrings:DefaultConnection")
               ?? Environment.GetEnvironmentVariable("HMS_DB_CONNECTION")
               ?? Environment.GetEnvironmentVariable("DATABASE_URL");
        if (!string.IsNullOrWhiteSpace(connStr)) return connStr;

        var pgHost = Environment.GetEnvironmentVariable("PGHOST") ?? "localhost";
        var pgPort = Environment.GetEnvironmentVariable("PGPORT");
        var pgDb = Environment.GetEnvironmentVariable("PGDATABASE") ?? "hms_local";
        var pgUser = Environment.GetEnvironmentVariable("PGUSER");
        var pgPassword = Environment.GetEnvironmentVariable("PGPASSWORD");

        if (!string.IsNullOrWhiteSpace(pgUser) && !string.IsNullOrWhiteSpace(pgPassword))
        {
            var port = int.TryParse(pgPort, out var p) ? p : 5432;
            return $"Host={pgHost};Port={port};Database={pgDb};Username={pgUser};Password={pgPassword}";
        }

        var env = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");
        if (!string.Equals(env, "Development", StringComparison.OrdinalIgnoreCase) && !string.Equals(env, "Testing", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Set ConnectionStrings__DefaultConnection (or PGUSER and PGPASSWORD) for the database. There is no built-in fallback outside Development.");
        // No password in source: Npgsql reads PGPASSWORD or the pgpass file.
        return "Host=localhost;Port=5432;Database=HMS_local;Username=postgres";
    }

    public static async Task EnsureDatabaseExistsAsync(string connectionString, ILogger? logger = null)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            logger?.LogWarning("[DB BOOTSTRAP] Connection string is empty. Skipping server-level database existence check.");
            return;
        }

        try
        {
            var targetBuilder = new NpgsqlConnectionStringBuilder(connectionString);
            var targetDatabase = targetBuilder.Database;
            if (string.IsNullOrWhiteSpace(targetDatabase))
            {
                logger?.LogWarning("[DB BOOTSTRAP] Target database name not specified in connection string.");
                return;
            }

            var maintenanceBuilder = new NpgsqlConnectionStringBuilder(connectionString)
            {
                Database = "postgres",
                Timeout = 10,
                CommandTimeout = 30
            };

            await using var conn = new NpgsqlConnection(maintenanceBuilder.ConnectionString);
            try
            {
                await conn.OpenAsync();
                logger?.LogInformation("[DB BOOTSTRAP] PostgreSQL server is accessible at {Host}:{Port}.", targetBuilder.Host, targetBuilder.Port);

                await using var checkCmd = new NpgsqlCommand("SELECT 1 FROM pg_database WHERE lower(datname) = lower(@dbName);", conn);
                checkCmd.Parameters.AddWithValue("dbName", targetDatabase);
                var exists = (await checkCmd.ExecuteScalarAsync()) != null;

                if (!exists)
                {
                    logger?.LogInformation("[DB BOOTSTRAP] Database '{Database}' does not exist. Creating database automatically...", targetDatabase);
                    var escapedDb = targetDatabase.Replace("\"", "\"\"");
                    await using var createCmd = new NpgsqlCommand($"CREATE DATABASE \"{escapedDb}\" ENCODING 'UTF8';", conn);
                    await createCmd.ExecuteNonQueryAsync();
                    logger?.LogInformation("[DB BOOTSTRAP] Database '{Database}' created successfully.", targetDatabase);
                }
                else
                {
                    logger?.LogInformation("[DB BOOTSTRAP] Database '{Database}' already exists. Preserving existing database and all records.", targetDatabase);
                }
            }
            catch (Exception ex)
            {
                logger?.LogInformation("[DB BOOTSTRAP] Maintenance check on 'postgres' skipped ({Message}). Connecting to target database '{Database}' directly.", ex.Message, targetDatabase);
            }
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "[DB BOOTSTRAP] Unexpected issue during database existence verification.");
        }
    }

    private const long MaintenanceLockKey = 0x484D5300_0001;

    public static async Task WithMaintenanceLockAsync(DbContext context, Func<Task> work)
    {
        await context.Database.OpenConnectionAsync();
        try
        {
            var deadline = DateTime.UtcNow.AddMinutes(15);
            while (!(await context.Database.SqlQuery<bool>($"SELECT pg_try_advisory_lock({MaintenanceLockKey}) AS \"Value\"").ToListAsync()).Single())
            {
                if (DateTime.UtcNow > deadline) throw new TimeoutException("Another HMS migration or start-up has held the database maintenance lock for 15 minutes.");
                await Task.Delay(500);
            }
            try { await work(); }
            finally
            {
                try { await context.Database.ExecuteSqlRawAsync($"SELECT pg_advisory_unlock({MaintenanceLockKey})"); }
                catch {  }
            }
        }
        finally { await context.Database.CloseConnectionAsync(); }
    }

    public static async Task InitializeAsync(
        AppDbContext context,
        IPasswordService passwordService,
        IConfiguration configuration,
        ILogger? logger = null,
        Microsoft.Extensions.Hosting.IHostEnvironment? hostEnvironment = null)
    {
        if (hostEnvironment?.IsDevelopment() == true)
        {
            var connectionString = context.Database.GetConnectionString();
            if (string.IsNullOrWhiteSpace(connectionString)) connectionString = ResolveConnectionString(configuration);
            await EnsureDatabaseExistsAsync(connectionString, logger);
        }
        await WithMaintenanceLockAsync(context, () => InitializeCoreAsync(context, passwordService, configuration, logger, hostEnvironment));
    }

    private static async Task InitializeCoreAsync(
        AppDbContext context,
        IPasswordService passwordService,
        IConfiguration configuration,
        ILogger? logger = null,
        Microsoft.Extensions.Hosting.IHostEnvironment? hostEnvironment = null)
    {
        var connectionString = context.Database.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            connectionString = ResolveConnectionString(configuration);
        }

        try
        {
            var isTesting = (hostEnvironment != null && hostEnvironment.IsEnvironment("Testing"))
                         || string.Equals(configuration["Environment"], "Testing", StringComparison.OrdinalIgnoreCase)
                         || string.Equals(configuration["ASPNETCORE_ENVIRONMENT"], "Testing", StringComparison.OrdinalIgnoreCase)
                         || string.Equals(Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"), "Testing", StringComparison.OrdinalIgnoreCase);

            var autoMigrate = !isTesting && configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup", hostEnvironment?.IsDevelopment() == true);

            if (autoMigrate) await BaselineTransition.EnsureAsync(context, logger);
            var pending = (await context.Database.GetPendingMigrationsAsync()).ToList();
            if (pending.Count > 0)
            {
                if (autoMigrate)
                {
                    logger?.LogInformation("[DB MIGRATION] Applying {Count} pending migration(s): {Migrations}", pending.Count, string.Join(", ", pending));
                    await context.Database.MigrateAsync();
                    logger?.LogInformation("[DB MIGRATION] Migrations applied successfully. Schema updated, existing data preserved.");
                }
                else
                {
                    throw new InvalidOperationException($"The database has {pending.Count} pending migration(s): {string.Join(", ", pending)}. Apply them first with `HMS.API migrate` (see docs/DATABASE_SETUP.md), then start the application.");
                }
            }
            else
            {
                var appliedCount = (await context.Database.GetAppliedMigrationsAsync()).Count();
                logger?.LogInformation("[DB MIGRATION] Database schema is up to date ({Count} applied migrations). All records preserved.", appliedCount);
            }
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "[DB MIGRATION] Database migration check or application failed: {Message}", ex.Message);
            throw;
        }

        await SyncPermissionsAsync(context);
        await SyncNavigationMenuAsync(context);

        var superAdmin = await context.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.IsPlatformAdmin);

        if (superAdmin == null)
        {
            var bootstrapPassword = configuration["Bootstrap:SuperAdminPassword"];
            if (string.IsNullOrWhiteSpace(bootstrapPassword))
                throw new InvalidOperationException("Set Bootstrap:SuperAdminPassword (at least 12 characters) to create the first platform administrator.");
            if (bootstrapPassword.Length < 12)
            {
                throw new InvalidOperationException("Bootstrap:SuperAdminPassword must be at least 12 characters.");
            }

            superAdmin = new User
            {
                Id = Guid.NewGuid(),
                HospitalId = null,
                Username = "superadmin",
                FullName = "Platform Super Admin",
                Email = "superadmin@hospital.org",
                Phone = "9000000000",
                IsPlatformAdmin = true,
                PlatformRole = HMS.Application.Security.PlatformPermissions.OwnerRole,
                PlatformPermissionsJson = System.Text.Json.JsonSerializer.Serialize(
                    HMS.Application.Security.PlatformPermissions.DefaultsForRole(HMS.Application.Security.PlatformPermissions.OwnerRole)),
                MustChangePassword = true,
                IsActive = true,
                SecurityStamp = Guid.NewGuid().ToString("N"),
                PasswordHash = passwordService.HashPassword(bootstrapPassword)
            };

            context.Users.Add(superAdmin);
            await context.SaveChangesAsync();
        }
        else
        {
        }

        if (!await context.SubscriptionPlans.AnyAsync())
        {
            context.SubscriptionPlans.AddRange(
                new SubscriptionPlan
                {
                    Id = Guid.Parse("11111111-1111-1111-1111-111111111101"),
                    Name = "Starter Plan",
                    Code = "PLAN-STARTER",
                    Description = "Basic plan for small clinics and nursing homes",
                    Price = 24999.00m,
                    BillingCycle = "Annual",
                    MaxBeds = 25,
                    MaxDoctors = 5,
                    MaxUsers = 15,
                    FeaturesJson = "[\"Outpatient Management\",\"Pharmacy\",\"Basic Billing\"]",
                    IsActive = true
                },
                new SubscriptionPlan
                {
                    Id = Guid.Parse("11111111-1111-1111-1111-111111111102"),
                    Name = "Professional Plan",
                    Code = "PLAN-PRO",
                    Description = "Comprehensive plan for mid-size multispecialty hospitals",
                    Price = 59999.00m,
                    BillingCycle = "Annual",
                    MaxBeds = 100,
                    MaxDoctors = 25,
                    MaxUsers = 60,
                    FeaturesJson = "[\"Outpatient Management\",\"Inpatient & Beds\",\"OT & Surgery\",\"Laboratory & Radiology\",\"Pharmacy\",\"Comprehensive Billing\"]",
                    IsActive = true
                },
                new SubscriptionPlan
                {
                    Id = Guid.Parse("11111111-1111-1111-1111-111111111103"),
                    Name = "Enterprise Diamond Plan",
                    Code = "PLAN-ENTERPRISE",
                    Description = "Unlimited capabilities for large hospital networks and medical centers",
                    Price = 119999.00m,
                    BillingCycle = "Annual",
                    MaxBeds = 500,
                    MaxDoctors = 100,
                    MaxUsers = 250,
                    FeaturesJson = "[\"All Modules\",\"Multi-branch\",\"Unlimited Records\",\"Advanced Analytics\",\"Dedicated SLA Support\"]",
                    IsActive = true
                }
            );
            await context.SaveChangesAsync();
        }

        var demoLoginsAllowed = hostEnvironment?.IsDevelopment() == true && configuration.GetValue<bool>("Seed:DemoLogins") && IsLocalDatabase(connectionString);
        if (hostEnvironment?.IsDevelopment() == true && !demoLoginsAllowed)
            logger?.LogWarning("[SEED] Demo hospital and logins skipped: they need Seed:DemoLogins=true and a database on this machine.");
        if (demoLoginsAllowed)
        {
        var defaultHospital = await context.Hospitals.IgnoreQueryFilters().FirstOrDefaultAsync(h => h.Code == "DEMO-A610")
            ?? await context.Hospitals.IgnoreQueryFilters().FirstOrDefaultAsync();
        if (defaultHospital == null)
        {
            defaultHospital = new Hospital
            {
                Id = Guid.NewGuid(),
                Code = "HOSP-001",
                Name = "City General Hospital",
                ContactEmail = "contact@hospital.org",
                ContactPhone = "9000000001",
                AddressLine1 = "123 Healthcare Blvd",
                City = "Metropolis",
                State = "State",
                PostalCode = "500001",
                IsActive = true
            };
            context.Hospitals.Add(defaultHospital);
            await context.SaveChangesAsync();
        }

        var releasedAlready = (await context.HospitalModules.Where(m => m.HospitalId == defaultHospital.Id).Select(m => m.ModuleKey).ToListAsync()).ToHashSet();
        foreach (var key in HMS.Application.Security.ModuleCatalog.Keys.Where(k => !releasedAlready.Contains(k)))
            context.HospitalModules.Add(new HospitalModule { HospitalId = defaultHospital.Id, ModuleKey = key, IsEnabled = true, ChangedBy = "demo seed" });
        await context.SaveChangesAsync();

        var activePlan = await context.SubscriptionPlans.FirstOrDefaultAsync(p => p.Code == "PLAN-PRO")
                         ?? await context.SubscriptionPlans.FirstOrDefaultAsync();

        if (activePlan != null && !await context.HospitalSubscriptions.IgnoreQueryFilters().AnyAsync(s => s.HospitalId == defaultHospital.Id && s.Status == "Active"))
        {
            context.HospitalSubscriptions.Add(new HospitalSubscription
            {
                Id = Guid.NewGuid(),
                HospitalId = defaultHospital.Id,
                PlanId = activePlan.Id,
                PlanName = activePlan.Name,
                StartDate = DateTime.UtcNow.AddMonths(-1),
                EndDate = DateTime.UtcNow.AddYears(1),
                Status = "Active",
                LastPaymentAmount = activePlan.Price,
                LastPaymentMethod = "Offline Agreement"
            });
            await context.SaveChangesAsync();
        }

        var hospitalAdmin = await context.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Username.ToLower() == "admin");
        if (hospitalAdmin == null)
        {
            hospitalAdmin = new User
            {
                Id = Guid.NewGuid(),
                HospitalId = defaultHospital.Id,
                Username = "admin",
                Email = "admin@hospital.org",
                Phone = "9000000002",
                MustChangePassword = false,
                IsActive = true,
                PasswordHash = passwordService.HashPassword("Admin@123")
            };
            context.Users.Add(hospitalAdmin);
            await context.SaveChangesAsync();

            var adminRole = await context.Roles.IgnoreQueryFilters()
                .FirstOrDefaultAsync(r => r.HospitalId == defaultHospital.Id && r.NormalizedName == PermissionCatalog.HospitalAdministratorRoleName.ToUpperInvariant());

            if (adminRole == null)
            {
                await HospitalAccessProvisioning.AddAdministratorAsync(context, defaultHospital.Id, hospitalAdmin.Id, superAdmin.Id);
            }
            else
            {
                var hasUserRole = await context.UserRoles.IgnoreQueryFilters()
                    .AnyAsync(ur => ur.HospitalId == defaultHospital.Id && ur.UserId == hospitalAdmin.Id && ur.RoleId == adminRole.Id);
                if (!hasUserRole)
                {
                    context.UserRoles.Add(new UserRole { HospitalId = defaultHospital.Id, UserId = hospitalAdmin.Id, RoleId = adminRole.Id, AssignedByUserId = superAdmin.Id });
                }
            }
            await context.SaveChangesAsync();
        }
        else
        {
            if (hospitalAdmin.HospitalId == null || hospitalAdmin.HospitalId == Guid.Empty)
            {
                hospitalAdmin.HospitalId = defaultHospital.Id;
            }
            hospitalAdmin.PasswordHash = passwordService.HashPassword("Admin@123");
            hospitalAdmin.MustChangePassword = false;
            hospitalAdmin.IsActive = true;
            await context.SaveChangesAsync();
        }

        var demoAdmin = await context.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Username.ToLower() == "admin_demo_a610");
        if (demoAdmin != null)
        {
            demoAdmin.PasswordHash = passwordService.HashPassword("Admin@123");
            demoAdmin.MustChangePassword = false;
            demoAdmin.IsActive = true;
            await context.SaveChangesAsync();
        }
        }

        await Application.Services.DiagnosticCatalogService.SeedAsync(context);
        var allHospitals = await context.Hospitals.IgnoreQueryFilters().ToListAsync();
        foreach (var h in allHospitals)
        {
            await Application.Services.RegistrationFee.EnsureAsync(context, h.Id);
        }
    }

    public static async Task SyncPermissionsAsync(AppDbContext context)
    {
        var existing = await context.Permissions.ToListAsync();
        var byCode = existing.ToDictionary(p => p.Code, StringComparer.Ordinal);
        foreach (var definition in PermissionCatalog.All)
        {
            if (byCode.TryGetValue(definition.Code, out var row))
            {
                row.Module = definition.Module;
                row.Name = definition.Name;
                row.Description = definition.Description;
                row.IsActive = true;
            }
            else
            {
                context.Permissions.Add(new Permission
                {
                    Id = Guid.NewGuid(),
                    Code = definition.Code,
                    Module = definition.Module,
                    Name = definition.Name,
                    Description = definition.Description,
                    IsActive = true
                });
            }
        }
        foreach (var row in existing.Where(p => !PermissionCatalog.Contains(p.Code)))
            row.IsActive = false;
        await context.SaveChangesAsync();

        var permissions = await context.Permissions.Where(p => p.IsActive).Select(p => new { p.Id }).ToListAsync();
        var systemRoles = await context.Roles.IgnoreQueryFilters().Where(r => r.IsSystem && !r.IsDeleted)
            .Select(r => new { r.Id, r.HospitalId, Granted = r.Permissions.Select(p => p.PermissionId).ToList() }).ToListAsync();
        foreach (var role in systemRoles)
            foreach (var p in permissions.Where(p => !role.Granted.Contains(p.Id)))
                context.RolePermissions.Add(new RolePermission { HospitalId = role.HospitalId, RoleId = role.Id, PermissionId = p.Id });
        await context.SaveChangesAsync();
    }

    public static async Task SyncNavigationMenuAsync(AppDbContext context)
    {
        var existing = await context.NavigationMenuItems.ToListAsync();
        var byKey = existing.ToDictionary(m => m.Key, StringComparer.Ordinal);
        foreach (var def in NavigationCatalog.All)
        {
            if (byKey.TryGetValue(def.Key, out var row))
            {
                row.Path = def.Path;
                row.Label = def.Label;
                row.Section = def.Section;
                row.Icon = def.Icon;
                row.SortOrder = def.SortOrder;
                row.IsPlatformAdmin = def.IsPlatformAdmin;
                row.ShowInSidebar = def.ShowInSidebar;
                row.RequiredPermissions = def.RequiredPermissions;
                row.IsActive = true;
            }
            else
            {
                context.NavigationMenuItems.Add(new NavigationMenuItem
                {
                    Id = Guid.NewGuid(),
                    Key = def.Key,
                    Path = def.Path,
                    Label = def.Label,
                    Section = def.Section,
                    Icon = def.Icon,
                    SortOrder = def.SortOrder,
                    IsPlatformAdmin = def.IsPlatformAdmin,
                    ShowInSidebar = def.ShowInSidebar,
                    RequiredPermissions = def.RequiredPermissions,
                    IsActive = true
                });
            }
        }
        foreach (var row in existing.Where(m => !NavigationCatalog.Contains(m.Key)))
            row.IsActive = false;
        await context.SaveChangesAsync();
    }
}
