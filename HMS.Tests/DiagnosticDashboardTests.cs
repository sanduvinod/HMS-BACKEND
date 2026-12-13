using System.Text.Json;
using HMS.Domain.Entities;
using HMS.Infrastructure.Persistence;
using HMS.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace HMS.Tests;

/// <summary>The Laboratory and Radiology dashboards count real orders by the day they were received, and outside providers are registered once.</summary>
[Collection("api")]
public sealed class DiagnosticDashboardTests
{
    private readonly TestEnvironment _env;
    public DiagnosticDashboardTests(TestEnvironment env) => _env = env;

    private AppDbContext Db() => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_env.ConnectionString).Options, new NoUser());

    private static async Task<JsonElement> Ok(ApiClient c, HttpMethod m, string path, object? body = null)
    {
        var (status, text) = await c.SendAsync(m, path, body);
        Assert.True((int)status is >= 200 and < 300, $"{m} {path} -> {(int)status} {text}");
        return string.IsNullOrWhiteSpace(text) ? default : JsonDocument.Parse(text).RootElement.Clone();
    }

    private static DiagnosticOrder Order(SeededHospital h, string department, int daysAgo, string status, int n) => new()
    {
        HospitalId = h.HospitalId, Department = department, PatientId = h.PatientId, PatientName = h.PatientName, OrderNumber = $"{(department == "Radiology" ? "RD" : "LB")}-{daysAgo:D2}{n:D3}{Guid.NewGuid().ToString("N")[..4]}",
        TestName = "Test", Source = "OP", Status = status, CreatedAtUtc = DateTime.Now.Date.AddDays(-daysAgo).AddHours(10).ToUniversalTime(),
    };

    [Fact]
    public async Task Dashboard_counts_each_period_from_the_orders_of_that_department_only()
    {
        var h = await _env.CreateHospitalAsync("Dash");
        await using (var db = Db())
        {
            var orders = new[] {
                Order(h, "Laboratory", 0, "Ordered", 1), Order(h, "Laboratory", 0, "Completed", 2), Order(h, "Laboratory", 0, "Cancelled", 3), Order(h, "Laboratory", 0, "AwaitingPayment", 4),
                Order(h, "Laboratory", 1, "Ordered", 5), Order(h, "Laboratory", 3, "Completed", 6), Order(h, "Laboratory", 6, "Ordered", 7),
                Order(h, "Laboratory", 7, "Ordered", 8), Order(h, "Laboratory", 29, "Completed", 9), Order(h, "Laboratory", 30, "Ordered", 10),
                Order(h, "Radiology", 0, "Ordered", 11), Order(h, "Radiology", 2, "Completed", 12) };
            var days = orders.ToDictionary(o => o.Id, o => o.CreatedAtUtc);
            db.DiagnosticOrders.AddRange(orders);
            await db.SaveChangesAsync();
            // Saving stamps the creation time, so the received day is set afterwards.
            foreach (var o in orders) await db.DiagnosticOrders.IgnoreQueryFilters().Where(x => x.Id == o.Id).ExecuteUpdateAsync(u => u.SetProperty(x => x.CreatedAtUtc, days[o.Id]));
        }

        var lab = await Ok(h.Admin, HttpMethod.Get, "/api/v1/diagnostics/orders/dashboard?department=Laboratory");
        int Received(JsonElement d, string key) => d.GetProperty("periods").EnumerateArray().Single(p => p.GetProperty("key").GetString() == key).GetProperty("received").GetInt32();
        Assert.Equal(2, Received(lab, "today"));       // cancelled and still-unpaid orders are not counted
        Assert.Equal(1, Received(lab, "yesterday"));
        Assert.Equal(5, Received(lab, "last7"));       // today (2), yesterday, 3 days ago, 6 days ago
        Assert.Equal(7, Received(lab, "last30"));      // + 7 days ago and 29 days ago; 30 days ago is outside
        var done = lab.GetProperty("periods").EnumerateArray().Single(p => p.GetProperty("key").GetString() == "last7");
        Assert.Equal(2, done.GetProperty("completed").GetInt32());
        Assert.Equal(3, done.GetProperty("pending").GetInt32());

        var rad = await Ok(h.Admin, HttpMethod.Get, "/api/v1/diagnostics/orders/dashboard?department=Radiology");
        Assert.Equal(1, Received(rad, "today"));
        Assert.Equal(2, Received(rad, "last7"));

        var other = await Ok(_env.B.Admin, HttpMethod.Get, "/api/v1/diagnostics/orders/dashboard?department=Laboratory");
        Assert.Equal(0, Received(other, "last30"));
    }

    [Fact]
    public async Task An_outside_provider_is_registered_once_and_can_be_picked_again()
    {
        var h = await _env.CreateHospitalAsync("Ext");
        Guid first, second;
        await using (var db = Db())
        {
            var a = Order(h, "Laboratory", 0, "Collected", 1); var b = Order(h, "Laboratory", 0, "Collected", 2);
            db.DiagnosticOrders.AddRange(a, b); await db.SaveChangesAsync(); first = a.Id; second = b.Id;
        }

        Assert.Empty((await Ok(h.Admin, HttpMethod.Get, "/api/v1/diagnostics/orders/providers?department=Laboratory")).EnumerateArray());
        var sent = await Ok(h.Admin, HttpMethod.Post, $"/api/v1/diagnostics/orders/{first}/transition",
            new { to = "ExternalSent", newProvider = new { name = "City Path Labs", phone = "9876543210", contactPerson = "Mr Rao", address = "MG Road" } });
        Assert.Equal("City Path Labs", sent.GetProperty("externalLabName").GetString());

        var list = (await Ok(h.Admin, HttpMethod.Get, "/api/v1/diagnostics/orders/providers?department=Laboratory&search=city")).EnumerateArray().ToList();
        var provider = Assert.Single(list);
        Assert.Equal("9876543210", provider.GetProperty("phone").GetString());
        Assert.Empty((await Ok(h.Admin, HttpMethod.Get, "/api/v1/diagnostics/orders/providers?department=Radiology")).EnumerateArray());

        var again = await Ok(h.Admin, HttpMethod.Post, $"/api/v1/diagnostics/orders/{second}/transition", new { to = "ExternalSent", externalProviderId = provider.GetProperty("id").GetGuid() });
        Assert.Equal("City Path Labs", again.GetProperty("externalLabName").GetString());

        // Typing the same name again must not create a duplicate registration.
        await using (var db = Db())
        {
            var c = Order(h, "Laboratory", 0, "Collected", 3); db.DiagnosticOrders.Add(c); await db.SaveChangesAsync();
            await Ok(h.Admin, HttpMethod.Post, $"/api/v1/diagnostics/orders/{c.Id}/transition", new { to = "ExternalSent", newProvider = new { name = "  city path LABS " } });
        }
        Assert.Single((await Ok(h.Admin, HttpMethod.Get, "/api/v1/diagnostics/orders/providers?department=Laboratory")).EnumerateArray());

        var (status, _) = await h.Admin.SendAsync(HttpMethod.Post, $"/api/v1/diagnostics/orders/{first}/transition", new { to = "Collected", boxNumber = "1" });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, status);
        var fresh = Guid.Empty;
        await using (var db = Db()) { var d = Order(h, "Laboratory", 0, "Collected", 4); db.DiagnosticOrders.Add(d); await db.SaveChangesAsync(); fresh = d.Id; }
        (status, _) = await h.Admin.SendAsync(HttpMethod.Post, $"/api/v1/diagnostics/orders/{fresh}/transition", new { to = "ExternalSent", externalProviderId = Guid.NewGuid() });
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, status);
    }
}
