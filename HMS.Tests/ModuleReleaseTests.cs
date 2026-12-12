using System.Net;
using System.Text.Json;
using HMS.Tests.Infrastructure;
using Xunit;

namespace HMS.Tests;

[Collection("api")]
public sealed class ModuleReleaseTests
{
    private readonly TestEnvironment _env;
    public ModuleReleaseTests(TestEnvironment env) => _env = env;

    private static HashSet<string> Strings(JsonElement array) => array.EnumerateArray().Select(e => e.GetString()!).ToHashSet();

    private async Task<JsonElement> Profile(SeededHospital h)
    {
        var (s, b) = await h.Admin.SendAsync(HttpMethod.Get, "/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.OK, s);
        return JsonDocument.Parse(b).RootElement.Clone();
    }

    private Task<(HttpStatusCode, string)> Release(SeededHospital h, bool enable, params string[] modules) =>
        _env.SuperAdmin.SendAsync(HttpMethod.Post, "/api/v1/superadmin/modules/release", new { hospitalIds = new[] { h.HospitalId }, moduleKeys = modules, enable });

    [Fact]
    public async Task A_new_hospital_gets_only_the_core_until_modules_are_released()
    {
        var h = await _env.CreateHospitalAsync("Bare", releaseAll: false);
        var profile = await Profile(h);
        Assert.Empty(profile.GetProperty("releasedModules").EnumerateArray());

        var menu = profile.GetProperty("navigationMenu").EnumerateArray().Select(m => m.GetProperty("key").GetString()!).ToHashSet();
        Assert.Contains("dashboard", menu); Assert.Contains("settings", menu);
        Assert.DoesNotContain("directory", menu); Assert.DoesNotContain("pharmacy", menu); Assert.DoesNotContain("equipment", menu);

        var perms = Strings(profile.GetProperty("permissions"));
        Assert.Contains("roles.read", perms);
        Assert.DoesNotContain("patients.read", perms);

        var (status, _) = await h.Admin.SendAsync(HttpMethod.Get, "/api/v1/patients");
        Assert.Equal(HttpStatusCode.Forbidden, status);

        var (ps, pb) = await h.Admin.SendAsync(HttpMethod.Get, "/api/v1/access/permissions");
        Assert.Equal(HttpStatusCode.OK, ps);
        var groups = JsonDocument.Parse(pb).RootElement.EnumerateArray().Select(p => p.GetProperty("module").GetString()!).ToHashSet();
        Assert.Contains("Administration", groups);
        Assert.DoesNotContain("Patients", groups); Assert.DoesNotContain("Pharmacy", groups);
    }

    [Fact]
    public async Task Releasing_and_withdrawing_a_module_changes_what_the_hospital_can_use_and_only_for_that_hospital()
    {
        var a = await _env.CreateHospitalAsync("RelA", releaseAll: false);
        var b = await _env.CreateHospitalAsync("RelB", releaseAll: false);

        var (rs, rb) = await Release(a, true, "patients", "pharmacy");
        Assert.True(rs == HttpStatusCode.OK, rb);

        var pa = await Profile(a);
        Assert.Equal(new[] { "patients", "pharmacy" }.ToHashSet(), Strings(pa.GetProperty("releasedModules")));
        Assert.Contains("patients.read", Strings(pa.GetProperty("permissions")));
        Assert.Equal(HttpStatusCode.OK, (await a.Admin.SendAsync(HttpMethod.Get, "/api/v1/patients")).Item1);

        Assert.Equal(HttpStatusCode.Forbidden, (await b.Admin.SendAsync(HttpMethod.Get, "/api/v1/patients")).Item1);

        var (okRole, okBody) = await a.Admin.SendAsync(HttpMethod.Post, "/api/v1/access/roles", new { name = "Front desk", permissions = new[] { "patients.read" } });
        Assert.True(okRole is HttpStatusCode.Created or HttpStatusCode.OK, okBody);
        var roleId = JsonDocument.Parse(okBody).RootElement.GetProperty("id").GetGuid();
        var (blocked, blockedBody) = await a.Admin.SendAsync(HttpMethod.Post, "/api/v1/access/roles", new { name = "Nurse only", permissions = new[] { "nursing.read" } });
        Assert.Equal(HttpStatusCode.BadRequest, blocked);
        Assert.Contains("Not available", blockedBody);

        Assert.Equal(HttpStatusCode.OK, (await Release(a, false, "patients")).Item1);
        Assert.Equal(HttpStatusCode.Forbidden, (await a.Admin.SendAsync(HttpMethod.Get, "/api/v1/patients")).Item1);
        var pw = await Profile(a);
        Assert.DoesNotContain("directory", pw.GetProperty("navigationMenu").EnumerateArray().Select(m => m.GetProperty("key").GetString()!));
        var (_, hidden) = await a.Admin.SendAsync(HttpMethod.Get, $"/api/v1/access/roles/{roleId}");
        Assert.DoesNotContain("patients.read", hidden);

        Assert.Equal(HttpStatusCode.OK, (await Release(a, true, "patients")).Item1);
        var (_, back) = await a.Admin.SendAsync(HttpMethod.Get, $"/api/v1/access/roles/{roleId}");
        Assert.Contains("patients.read", back);
    }

    [Fact]
    public async Task Only_the_platform_owner_can_release_and_bad_requests_are_refused()
    {
        var h = await _env.CreateHospitalAsync("Guard");
        Assert.Equal(HttpStatusCode.Forbidden, (await h.Admin.SendAsync(HttpMethod.Get, "/api/v1/superadmin/modules")).Item1);
        Assert.Equal(HttpStatusCode.Forbidden, (await h.Admin.SendAsync(HttpMethod.Post, "/api/v1/superadmin/modules/release",
            new { hospitalIds = new[] { h.HospitalId }, moduleKeys = new[] { "pharmacy" }, enable = true })).Item1);
        Assert.Equal(HttpStatusCode.BadRequest, (await Release(h, true, "no-such-module")).Item1);
        Assert.Equal(HttpStatusCode.BadRequest, (await _env.SuperAdmin.SendAsync(HttpMethod.Post, "/api/v1/superadmin/modules/release",
            new { hospitalIds = Array.Empty<Guid>(), moduleKeys = new[] { "pharmacy" }, enable = true })).Item1);
        Assert.Equal(HttpStatusCode.NotFound, (await _env.SuperAdmin.SendAsync(HttpMethod.Post, "/api/v1/superadmin/modules/release",
            new { hospitalIds = new[] { Guid.NewGuid() }, moduleKeys = new[] { "pharmacy" }, enable = true })).Item1);

        var (s, body) = await _env.SuperAdmin.SendAsync(HttpMethod.Get, "/api/v1/superadmin/modules");
        Assert.Equal(HttpStatusCode.OK, s);
        var root = JsonDocument.Parse(body).RootElement;
        Assert.True(root.GetProperty("modules").GetArrayLength() >= 16);
        Assert.Contains(root.GetProperty("hospitals").EnumerateArray(), x => x.GetProperty("id").GetGuid() == h.HospitalId && x.GetProperty("released").GetArrayLength() >= 16);
    }

    [Fact]
    public async Task The_dashboard_shows_only_the_sections_of_released_modules()
    {
        var h = await _env.CreateHospitalAsync("Dash", releaseAll: false);

        async Task<(JsonElement Overview, JsonElement Live)> Load()
        {
            var (os, ob) = await h.Admin.SendAsync(HttpMethod.Get, $"/api/v1/analytics/overview?from={DateTime.UtcNow.AddDays(-30):yyyy-MM-dd}&to={DateTime.UtcNow.AddDays(1):yyyy-MM-dd}");
            var (ls, lb) = await h.Admin.SendAsync(HttpMethod.Get, "/api/v1/analytics/live");
            Assert.Equal(HttpStatusCode.OK, os); Assert.Equal(HttpStatusCode.OK, ls);
            return (JsonDocument.Parse(ob).RootElement.Clone(), JsonDocument.Parse(lb).RootElement.Clone());
        }
        static bool Null(JsonElement e, string name) => e.GetProperty(name).ValueKind == JsonValueKind.Null;

        var (o, l) = await Load();
        foreach (var name in new[] { "patients", "appointments", "ipOpTrend", "admissions", "beds", "revenue", "outstanding" }) Assert.True(Null(o, name), "overview." + name);
        foreach (var name in new[] { "totalPatients", "appointments", "admissions", "beds", "pharmacy", "nursing", "finance", "activity", "doctorsActive" }) Assert.True(Null(l, name), "live." + name);
        Assert.Empty(l.GetProperty("alerts").EnumerateArray());

        Assert.Equal(HttpStatusCode.OK, (await Release(h, true, "patients")).Item1);
        (o, l) = await Load();
        Assert.False(Null(o, "patients")); Assert.False(Null(l, "totalPatients"));
        Assert.True(Null(o, "beds")); Assert.True(Null(o, "revenue")); Assert.True(Null(l, "pharmacy")); Assert.True(Null(l, "beds"));
    }
}
