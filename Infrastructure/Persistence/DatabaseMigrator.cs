using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace HMS.Infrastructure.Persistence;

public static class DatabaseMigrator
{
    public static async Task<int> RunAsync()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("HMS_MIGRATIONS_CONNECTION")))
        {
            Console.Error.WriteLine("Set HMS_MIGRATIONS_CONNECTION to the schema-owner connection string.");
            return 2;
        }

        await using var context = new DesignTimeDbContextFactory().CreateDbContext(Array.Empty<string>());
        await DbInitializer.WithMaintenanceLockAsync(context, async () =>
        {
            var transition = await BaselineTransition.EnsureAsync(context);
            if (transition == BaselineTransition.Outcome.Converted) Console.WriteLine($"Migration history switched to the baseline '{BaselineTransition.BaselineId}'. No table or data was changed.");
            var pending = (await context.Database.GetPendingMigrationsAsync()).ToList();
            Console.WriteLine(pending.Count == 0
                ? "Schema is up to date."
                : $"Applying {pending.Count} migration(s): {string.Join(", ", pending)}");
            await context.Database.MigrateAsync();
            await DbInitializer.SyncPermissionsAsync(context);
            await DbInitializer.SyncNavigationMenuAsync(context);
            Console.WriteLine($"Applied migrations: {string.Join(", ", await context.Database.GetAppliedMigrationsAsync())}");
        });
        return 0;
    }
}
