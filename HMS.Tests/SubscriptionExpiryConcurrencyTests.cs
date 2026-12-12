using HMS.Application.Services;
using HMS.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Xunit;

namespace HMS.Tests;

[Collection("api")]
public sealed class SubscriptionExpiryConcurrencyTests
{
    private readonly TestEnvironment _env;
    public SubscriptionExpiryConcurrencyTests(TestEnvironment env) => _env = env;

    [Fact]
    public async Task Concurrent_runs_raise_each_alert_once()
    {
        var h = await _env.CreateHospitalAsync("Expiry");
        await using var conn = new NpgsqlConnection(_env.ConnectionString);
        await conn.OpenAsync();
        await using (var cmd = new NpgsqlCommand(@"UPDATE ""HospitalSubscriptions"" SET ""EndDate"" = now() at time zone 'utc' + interval '3 days', ""Status"" = 'Active' WHERE ""HospitalId"" = @h", conn))
        {
            cmd.Parameters.AddWithValue("h", h.HospitalId);
            Assert.True(await cmd.ExecuteNonQueryAsync() >= 1, "The seeded hospital has no subscription row to expire.");
        }

        var notifier = _env.Factory.Services.GetServices<IHostedService>().OfType<SubscriptionExpiryNotifier>().Single();
        var results = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => Task.Run(() => notifier.RunOnce(CancellationToken.None))));
        Assert.Contains(true, results);

        await using var count = new NpgsqlCommand(@"SELECT count(*) FROM ""Notifications"" WHERE ""EntityType"" = 'SubscriptionExpiry' AND (""HospitalId"" = @h OR (""HospitalId"" IS NULL AND ""EntityId"" IN (SELECT ""Id""::text || ':' || to_char(""EndDate"" at time zone 'UTC', 'YYYYMMDD') FROM ""HospitalSubscriptions"" WHERE ""HospitalId"" = @h)))", conn);
        count.Parameters.AddWithValue("h", h.HospitalId);
        Assert.Equal(2L, (long)(await count.ExecuteScalarAsync())!);
    }
}
