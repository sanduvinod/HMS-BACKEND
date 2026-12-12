using System.Net;
using HMS.Infrastructure.Persistence;
using HMS.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace HMS.Tests;

[Collection("api")]
public sealed class MigrationTests
{
    private readonly TestEnvironment _env;
    public MigrationTests(TestEnvironment env) => _env = env;

    private async Task<(string Name, string Connection, string Admin)> NewDatabaseAsync()
    {
        var name = "hms_test_" + Guid.NewGuid().ToString("N")[..12];
        var admin = new NpgsqlConnectionStringBuilder(_env.ConnectionString) { Database = "postgres" }.ConnectionString;
        await Scalar(admin, $"CREATE DATABASE \"{name}\"");
        return (name, new NpgsqlConnectionStringBuilder(_env.ConnectionString) { Database = name }.ConnectionString, admin);
    }

    private static async Task DropAsync(string name, string admin)
    {
        NpgsqlConnection.ClearAllPools();
        await Scalar(admin, $"DROP DATABASE IF EXISTS \"{name}\" WITH (FORCE)");
    }

    private static async Task<object?> Scalar(string connection, string sql)
    {
        await using var conn = new NpgsqlConnection(connection);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        return await cmd.ExecuteScalarAsync();
    }

    private static T WithEnvironment<T>(IDictionary<string, string> values, Func<T> run)
    {
        var saved = values.Keys.ToDictionary(k => k, Environment.GetEnvironmentVariable);
        try
        {
            foreach (var v in values) Environment.SetEnvironmentVariable(v.Key, v.Value);
            return run();
        }
        finally { foreach (var s in saved) Environment.SetEnvironmentVariable(s.Key, s.Value); }
    }

    private static async Task<T> WithEnvironmentAsync<T>(IDictionary<string, string> values, Func<Task<T>> run)
    {
        var saved = values.Keys.ToDictionary(k => k, Environment.GetEnvironmentVariable);
        try
        {
            foreach (var v in values) Environment.SetEnvironmentVariable(v.Key, v.Value);
            return await run();
        }
        finally { foreach (var s in saved) Environment.SetEnvironmentVariable(s.Key, s.Value); }
    }

    [Fact]
    public async Task Two_migrate_runs_at_once_finish_cleanly_and_leave_one_copy_of_the_reference_data()
    {
        var db = await NewDatabaseAsync();
        try
        {
            var codes = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Task.Run(() =>
                WithEnvironment(new Dictionary<string, string> { ["HMS_MIGRATIONS_CONNECTION"] = db.Connection }, () => DatabaseMigrator.RunAsync().GetAwaiter().GetResult()))));
            Assert.All(codes, c => Assert.Equal(0, c));

            await using var context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(db.Connection).Options, new NoUser());
            Assert.Empty(await context.Database.GetPendingMigrationsAsync());
            Assert.True(await context.Permissions.CountAsync() > 0);
            Assert.True(await context.NavigationMenuItems.CountAsync() > 0);
            Assert.Equal(await context.Permissions.CountAsync(), await context.Permissions.Select(p => p.Code).Distinct().CountAsync());
        }
        finally { await DropAsync(db.Name, db.Admin); }
    }

    private static Dictionary<string, string> Settings(string connection) => new()
    {
        ["ConnectionStrings__DefaultConnection"] = connection,
        ["ASPNETCORE_ENVIRONMENT"] = "Production",
    };

    private static WebApplicationFactory<Program> ProductionHost() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseEnvironment("Production"));

    [Fact]
    public async Task Production_start_refuses_a_database_with_pending_migrations_and_does_not_change_it()
    {
        var db = await NewDatabaseAsync();
        try
        {
            var ex = WithEnvironment(Settings(db.Connection), () =>
            {
                using var host = ProductionHost();
                return Assert.ThrowsAny<Exception>(() => host.CreateClient());
            });
            Assert.Contains("pending migration", ex.ToString());
            Assert.Equal(0L, await Scalar(db.Connection, "SELECT count(*) FROM information_schema.tables WHERE table_name = 'Users'"));
        }
        finally { await DropAsync(db.Name, db.Admin); }
    }

    [Fact]
    public async Task Production_start_on_a_migrated_database_only_verifies_it_and_two_instances_starting_together_seed_once()
    {
        var db = await NewDatabaseAsync();
        try
        {
            WithEnvironment(new Dictionary<string, string> { ["HMS_MIGRATIONS_CONNECTION"] = db.Connection }, () => DatabaseMigrator.RunAsync().GetAwaiter().GetResult());

            var results = await WithEnvironmentAsync(Settings(db.Connection), () => Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Task.Run(async () =>
            {
                using var host = ProductionHost();
                using var client = host.CreateClient();
                return (await client.GetAsync("/health/ready")).StatusCode;
            }))));
            Assert.All(results, r => Assert.Equal(HttpStatusCode.OK, r));
            Assert.Equal(1L, await Scalar(db.Connection, "SELECT count(*) FROM \"Users\" WHERE \"IsPlatformAdmin\""));
        }
        finally { await DropAsync(db.Name, db.Admin); }
    }
}
