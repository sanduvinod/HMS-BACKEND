using System.Net;
using HMS.Infrastructure.Persistence;
using HMS.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Xunit;

namespace HMS.Tests;

[Collection("api")]
public sealed class HealthTests
{
    private readonly TestEnvironment _env;
    public HealthTests(TestEnvironment env) => _env = env;

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task Probes_answer_without_sign_in_with_only_a_status(string path)
    {
        var (status, body) = await _env.Client().GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("{\"status\":\"Healthy\"}", body);
    }

    private static DatabaseReadyCheck CheckFor(string connectionString)
    {
        var services = new ServiceCollection();
        services.AddScoped<HMS.Application.Common.Interfaces.ICurrentUserService, NoUser>();
        services.AddDbContext<AppDbContext>(o => o.UseNpgsql(connectionString, n => n.CommandTimeout(3)));
        var provider = services.BuildServiceProvider();
        return new DatabaseReadyCheck(provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<DatabaseReadyCheck>.Instance,
            TimeSpan.Zero, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Ready_is_unhealthy_when_the_database_cannot_be_reached()
    {
        var unreachable = new NpgsqlConnectionStringBuilder(_env.ConnectionString) { Port = 1, Timeout = 2 }.ConnectionString;
        var result = await CheckFor(unreachable).CheckHealthAsync(new HealthCheckContext());
        Assert.Equal(HealthStatus.Unhealthy, result.Status);
        Assert.DoesNotContain("Host", result.Description ?? "");
        Assert.Null(result.Exception);
    }

    [Fact]
    public async Task Ready_is_unhealthy_while_migrations_are_pending()
    {
        var name = "hms_test_" + Guid.NewGuid().ToString("N")[..12];
        var admin = new NpgsqlConnectionStringBuilder(_env.ConnectionString) { Database = "postgres" }.ConnectionString;
        await using (var conn = new NpgsqlConnection(admin))
        {
            await conn.OpenAsync();
            await using var create = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", conn);
            await create.ExecuteNonQueryAsync();
        }
        try
        {
            var empty = new NpgsqlConnectionStringBuilder(_env.ConnectionString) { Database = name }.ConnectionString;
            var result = await CheckFor(empty).CheckHealthAsync(new HealthCheckContext());
            Assert.Equal(HealthStatus.Unhealthy, result.Status);
            Assert.Contains("pending migrations", result.Description);
        }
        finally
        {
            NpgsqlConnection.ClearAllPools();
            await using var conn = new NpgsqlConnection(admin);
            await conn.OpenAsync();
            await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{name}\" WITH (FORCE)", conn);
            await drop.ExecuteNonQueryAsync();
        }
    }
}
