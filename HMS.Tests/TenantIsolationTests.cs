using System.Net;
using System.Text.RegularExpressions;
using HMS.Tests.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Abstractions;

namespace HMS.Tests;

[Collection("api")]
public sealed class TenantIsolationTests
{
    private readonly TestEnvironment _env;
    private readonly ITestOutputHelper _output;

    public TenantIsolationTests(TestEnvironment env, ITestOutputHelper output) { _env = env; _output = output; }

    [Fact]
    public async Task Own_patient_is_visible_to_own_hospital()
    {
        var (status, body) = await _env.A.Admin.GetAsync($"/api/v1/patients/{_env.A.PatientId}");
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains(_env.A.PatientName, body);
    }

    [Fact]
    public async Task Other_hospitals_patient_cannot_be_read_by_id()
    {
        var (status, body) = await _env.A.Admin.GetAsync($"/api/v1/patients/{_env.B.PatientId}");
        Assert.NotEqual(HttpStatusCode.OK, status);
        Assert.DoesNotContain(_env.B.PatientName, body);
    }

    [Fact]
    public async Task Patient_lists_contain_only_own_hospital()
    {
        foreach (var path in new[] { "/api/v1/patients", "/api/v1/patients?page=1&pageSize=100", "/api/v1/patients?search=Zz&page=1&pageSize=100" })
        {
            var (status, body) = await _env.A.Admin.GetAsync(path);
            Assert.Equal(HttpStatusCode.OK, status);
            Assert.Contains(_env.A.PatientName, body);
            Assert.DoesNotContain(_env.B.PatientName, body);
            Assert.DoesNotContain(_env.B.PatientId.ToString(), body);
        }
    }

    [Fact]
    public async Task Other_hospitals_patient_cannot_be_changed_or_deleted()
    {
        var update = await _env.A.Admin.SendAsync(HttpMethod.Put, $"/api/v1/patients/{_env.B.PatientId}",
            new { fullName = "Hijacked Name", gender = "Male", age = 30, phone = "9123456780" });
        Assert.False((int)update.Status is >= 200 and < 300, $"Update of another hospital's patient returned {(int)update.Status}");

        var delete = await _env.A.Admin.SendAsync(HttpMethod.Delete, $"/api/v1/patients/{_env.B.PatientId}");
        Assert.False((int)delete.Status is >= 200 and < 300, $"Delete of another hospital's patient returned {(int)delete.Status}");

        var (status, body) = await _env.B.Admin.GetAsync($"/api/v1/patients/{_env.B.PatientId}");
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains(_env.B.PatientName, body);
    }

    [Fact]
    public async Task Hospital_header_sent_by_the_client_is_ignored()
    {
        var headers = new Dictionary<string, string> { ["X-Hospital-Id"] = _env.B.HospitalId.ToString() };
        var (status, body) = await _env.A.Admin.GetAsync("/api/v1/patients?page=1&pageSize=100", headers);
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains(_env.A.PatientName, body);
        Assert.DoesNotContain(_env.B.PatientName, body);
    }

    [Fact]
    public async Task Token_claiming_another_hospital_is_rejected()
    {
        var stamp = await _env.SecurityStampOfAsync(_env.A.AdminUserId);
        var forged = _env.MintToken(_env.A.AdminUserId, stamp, _env.B.HospitalId);
        var (status, body) = await _env.Client(forged).GetAsync("/api/v1/patients?page=1&pageSize=100");
        Assert.Equal(HttpStatusCode.Unauthorized, status);
        Assert.DoesNotContain(_env.B.PatientName, body);

        var genuine = _env.MintToken(_env.A.AdminUserId, stamp, _env.A.HospitalId);
        Assert.Equal(HttpStatusCode.OK, (await _env.Client(genuine).GetAsync("/api/v1/patients?page=1&pageSize=1")).Status);
    }

    [Fact]
    public async Task Token_with_a_stale_security_stamp_is_rejected()
    {
        var forged = _env.MintToken(_env.A.AdminUserId, "not-the-current-stamp", _env.A.HospitalId);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _env.Client(forged).GetAsync("/api/v1/patients")).Status);
    }

    [Fact]
    public async Task Hospital_users_cannot_use_the_platform_api_and_anonymous_users_cannot_use_anything()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await _env.A.Admin.GetAsync("/api/v1/superadmin/hospitals")).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _env.Client().GetAsync("/api/v1/patients")).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _env.Client().GetAsync("/api/v1/superadmin/hospitals")).Status);
    }

    [Fact]
    public async Task Platform_administrator_gets_no_hospital_data_from_hospital_endpoints()
    {
        var (status, body) = await _env.SuperAdmin.GetAsync("/api/v1/patients?page=1&pageSize=100");
        Assert.DoesNotContain(_env.A.PatientName, body);
        Assert.DoesNotContain(_env.B.PatientName, body);
        Assert.NotEqual(HttpStatusCode.InternalServerError, status);
    }

    [Fact]
    public async Task No_get_endpoint_leaks_another_hospitals_data()
    {
        var b = _env.B;
        var markers = new[] { b.HospitalId.ToString(), b.AdminUserId.ToString(), b.PatientId.ToString(), b.PatientName, b.AdminUsername, b.Name };
        var routes = _env.Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods.Contains("GET") == true)
            .Select(e => e.RoutePattern.RawText!)
            .Where(p => p.StartsWith("api/v1/", StringComparison.OrdinalIgnoreCase))
            .Distinct()
            .OrderBy(p => p)
            .ToList();
        Assert.True(routes.Count > 40, $"Expected the full route table, found {routes.Count} GET routes.");

        var leaks = new List<string>();
        var serverErrors = new List<string>();
        var ownDataSeen = false;
        foreach (var route in routes)
        {
            var path = "/" + Regex.Replace(route, @"\{\*?\w+(:[^}]*)?\??\}", b.PatientId.ToString());
            var (status, body) = await _env.A.Admin.GetAsync(path);
            foreach (var marker in markers)
                if (body.Contains(marker, StringComparison.OrdinalIgnoreCase)) leaks.Add($"{route} -> {(int)status} leaks '{marker[..Math.Min(12, marker.Length)]}…'");
            if ((int)status >= 500) serverErrors.Add($"{route} -> {(int)status}");
            if (body.Contains(_env.A.PatientName, StringComparison.Ordinal)) ownDataSeen = true;
        }

        _output.WriteLine($"Scanned {routes.Count} GET routes as hospital A.");
        foreach (var e in serverErrors) _output.WriteLine("SERVER ERROR (not a leak, to review): " + e);
        Assert.True(ownDataSeen, "Control failed: hospital A's own data never appeared, so the scan proves nothing.");
        Assert.Empty(leaks);
    }
}
