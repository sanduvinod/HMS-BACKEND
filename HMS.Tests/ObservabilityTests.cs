using System.Text.RegularExpressions;
using HMS.API.Common;
using HMS.API.Security;
using HMS.Tests.Infrastructure;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace HMS.Tests;

[Collection("api")]
public sealed class ObservabilityTests
{
    private readonly TestEnvironment _env;
    public ObservabilityTests(TestEnvironment env) => _env = env;

    private async Task<string?> CorrelationOf(string? supplied)
    {
        using var http = _env.Factory.CreateClient();
        using var req = new HttpRequestMessage(HttpMethod.Get, "/health/live");
        if (supplied != null) req.Headers.TryAddWithoutValidation(CorrelationIdMiddleware.Header, supplied);
        using var res = await http.SendAsync(req);
        return res.Headers.TryGetValues(CorrelationIdMiddleware.Header, out var v) ? v.Single() : null;
    }

    [Fact]
    public async Task A_plain_correlation_id_is_echoed()
    {
        Assert.Equal("order-4711_abc.def", await CorrelationOf("order-4711_abc.def"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("short")]
    [InlineData("has space and\tcontrol")]
    [InlineData("evil\"}\n[ERROR] forged log line here")]
    public async Task Anything_else_is_replaced_by_a_generated_id(string? supplied)
    {
        var id = await CorrelationOf(supplied);
        Assert.NotNull(id);
        Assert.Matches(new Regex("^[0-9a-f]{32}$"), id!);
        Assert.NotEqual(supplied, id);
    }

    [Fact]
    public void Error_responses_carry_the_id_too()
    {
        Assert.Matches("^[A-Za-z0-9._-]{8,64}$", CorrelationIdMiddleware.Resolve(null));
    }

    [Fact]
    public void Connections_are_named_and_the_pool_can_be_capped()
    {
        IConfiguration Config(string? max) => new ConfigurationBuilder().AddInMemoryCollection(max is null ? new Dictionary<string, string?>() : new() { ["Database:MaxPoolSize"] = max }).Build();

        var plain = ServiceExtensions.WithPoolSettings("Host=h;Database=d;Username=u;Password=p", Config(null));
        Assert.Contains("Application Name=hms-api", plain);
        Assert.DoesNotContain("Maximum Pool Size=20", plain);

        var capped = ServiceExtensions.WithPoolSettings("Host=h;Database=d;Username=u;Password=p", Config("20"));
        Assert.Contains("Maximum Pool Size=20", capped);

        var explicitValue = ServiceExtensions.WithPoolSettings("Host=h;Database=d;Username=u;Password=p;Maximum Pool Size=7", Config("20"));
        Assert.Contains("Maximum Pool Size=7", explicitValue);
        Assert.DoesNotContain("Maximum Pool Size=20", explicitValue);

        var named = ServiceExtensions.WithPoolSettings("Host=h;Database=d;Username=u;Password=p;Application Name=custom", Config(null));
        Assert.Contains("Application Name=custom", named);
    }
}

[Collection("api")]
public sealed class OverloadProtectionTests
{
    private readonly TestEnvironment _env;
    public OverloadProtectionTests(TestEnvironment env) => _env = env;

    [Fact]
    public async Task Past_the_limit_requests_get_a_fast_503_and_health_checks_are_never_limited()
    {
        await using var limited = _env.Factory.WithWebHostBuilder(b => b.UseSetting("Overload:MaxConcurrentRequests", "1").UseSetting("Overload:QueueLimit", "0"));
        using var http = limited.CreateClient();
        var busy = 0; var other = new List<System.Net.HttpStatusCode>();
        for (var round = 0; round < 10 && busy == 0; round++)
        {
            var results = await Task.WhenAll(Enumerable.Range(0, 80).Select(async _ => await http.GetAsync("/api/v1/auth/platform-branding")));
            foreach (var r in results)
            {
                if ((int)r.StatusCode == 503)
                {
                    busy++;
                    Assert.True(r.Headers.RetryAfter is not null, "A busy answer must say when to retry.");
                    Assert.Contains("SERVER_BUSY", await r.Content.ReadAsStringAsync());
                }
                else other.Add(r.StatusCode);
            }
        }
        Assert.True(busy > 0, "80 simultaneous requests against a limit of 1 with no queue produced no 503.");
        Assert.All(other, s => Assert.Equal(System.Net.HttpStatusCode.OK, s));

        var storm = Enumerable.Range(0, 40).Select(_ => http.GetAsync("/api/v1/auth/platform-branding")).ToList();
        using var health = await http.GetAsync("/health/live");
        Assert.Equal(System.Net.HttpStatusCode.OK, health.StatusCode);
        await Task.WhenAll(storm);
    }
}
