using System.Net;
using System.Text.Json;
using HMS.Tests.Infrastructure;
using Xunit;

namespace HMS.Tests;

[Collection("api")]
public sealed class CreationsTests
{
    private readonly TestEnvironment _env;
    public CreationsTests(TestEnvironment env) => _env = env;

    private const string Base = "/api/v1/superadmin/creations";

    private static HashSet<string> Strings(JsonElement array) => array.EnumerateArray().Select(e => e.GetString()!).ToHashSet();

    [Fact]
    public async Task Hospital_admins_cannot_reach_the_creations_endpoints()
    {
        var h = await _env.CreateHospitalAsync("CrNoAccess", releaseAll: false);
        Assert.Equal(HttpStatusCode.Forbidden, (await h.Admin.SendAsync(HttpMethod.Get, $"{Base}/role-templates")).Item1);
    }

    [Fact]
    public async Task The_catalog_lists_both_new_modules_with_their_permissions_and_screens()
    {
        var (s, b) = await _env.SuperAdmin.SendAsync(HttpMethod.Get, $"{Base}/catalog");
        Assert.Equal(HttpStatusCode.OK, s);
        var modules = JsonDocument.Parse(b).RootElement.GetProperty("modules").EnumerateArray().ToList();
        var referral = modules.Single(m => m.GetProperty("key").GetString() == "referral-doctors");
        Assert.Equal(new[] { "referraldoctors.manage", "referraldoctors.read" }, referral.GetProperty("permissions").EnumerateArray().Select(p => p.GetProperty("code").GetString()!).OrderBy(x => x));
        var workspace = modules.Single(m => m.GetProperty("key").GetString() == "doctor-workspace");
        Assert.Equal("Doctor workspace", workspace.GetProperty("screens")[0].GetProperty("label").GetString());
        Assert.Contains(modules, m => m.GetProperty("key").GetString() == "core");
    }

    [Fact]
    public async Task A_role_template_is_stored_validated_and_applied_only_with_released_permissions()
    {
        var name = "Template " + Guid.NewGuid().ToString("N")[..6];
        var (bad, _) = await _env.SuperAdmin.SendAsync(HttpMethod.Post, $"{Base}/role-templates", new { name, permissions = new[] { "not.a.permission" } });
        Assert.Equal(HttpStatusCode.BadRequest, bad);

        var (cs, cb) = await _env.SuperAdmin.SendAsync(HttpMethod.Post, $"{Base}/role-templates",
            new { name, description = "Front desk", responsibilities = new[] { "Register patients", "Book appointments" }, permissions = new[] { "patients.read", "referraldoctors.read" } });
        Assert.True(cs == HttpStatusCode.Created, cb);
        var created = JsonDocument.Parse(cb).RootElement;
        Assert.Equal(2, created.GetProperty("responsibilities").GetArrayLength());
        var id = created.GetProperty("id").GetGuid();

        var (dup, _) = await _env.SuperAdmin.SendAsync(HttpMethod.Post, $"{Base}/role-templates", new { name = name.ToLowerInvariant(), permissions = Array.Empty<string>() });
        Assert.Equal(HttpStatusCode.Conflict, dup);

        var h = await _env.CreateHospitalAsync("CrApply", releaseAll: false);
        await _env.SuperAdmin.SendAsync(HttpMethod.Post, "/api/v1/superadmin/modules/release", new { hospitalIds = new[] { h.HospitalId }, moduleKeys = new[] { "patients" }, enable = true });

        var (ps, pb) = await _env.SuperAdmin.SendAsync(HttpMethod.Post, $"{Base}/role-templates/{id}/apply", new { hospitalIds = new[] { h.HospitalId } });
        Assert.True(ps == HttpStatusCode.OK, pb);
        var result = JsonDocument.Parse(pb).RootElement[0];
        Assert.Equal("created", result.GetProperty("status").GetString());
        Assert.Equal(1, result.GetProperty("granted").GetInt32());
        Assert.Equal(1, result.GetProperty("notReleased").GetInt32());

        var (rs, rb) = await h.Admin.SendAsync(HttpMethod.Get, "/api/v1/access/roles");
        Assert.Equal(HttpStatusCode.OK, rs);
        var role = JsonDocument.Parse(rb).RootElement.EnumerateArray().Single(r => r.GetProperty("name").GetString() == name);
        Assert.Equal(new[] { "patients.read" }, Strings(role.GetProperty("permissions")));

        var (again, ab) = await _env.SuperAdmin.SendAsync(HttpMethod.Post, $"{Base}/role-templates/{id}/apply", new { hospitalIds = new[] { h.HospitalId } });
        Assert.Equal(HttpStatusCode.OK, again);
        Assert.Equal("exists", JsonDocument.Parse(ab).RootElement[0].GetProperty("status").GetString());

        Assert.Equal(HttpStatusCode.NoContent, (await _env.SuperAdmin.SendAsync(HttpMethod.Delete, $"{Base}/role-templates/{id}")).Item1);
    }

    [Fact]
    public async Task Platform_roles_include_the_built_ins_and_a_custom_role_can_be_assigned_then_protected_from_deletion()
    {
        var (ls, lb) = await _env.SuperAdmin.SendAsync(HttpMethod.Get, $"{Base}/platform-roles");
        Assert.Equal(HttpStatusCode.OK, ls);
        var roles = JsonDocument.Parse(lb).RootElement.EnumerateArray().ToList();
        var owner = roles.Single(r => r.GetProperty("name").GetString() == "Platform Owner");
        Assert.True(owner.GetProperty("isSystem").GetBoolean());

        var (os, _) = await _env.SuperAdmin.SendAsync(HttpMethod.Put, $"{Base}/platform-roles/{owner.GetProperty("id").GetGuid()}", new { permissions = new[] { "platform.dashboard.view" } });
        Assert.Equal(HttpStatusCode.BadRequest, os);
        var (ds, _) = await _env.SuperAdmin.SendAsync(HttpMethod.Delete, $"{Base}/platform-roles/{owner.GetProperty("id").GetGuid()}");
        Assert.Equal(HttpStatusCode.BadRequest, ds);

        var name = "Auditor+ " + Guid.NewGuid().ToString("N")[..6];
        var (bad, _) = await _env.SuperAdmin.SendAsync(HttpMethod.Post, $"{Base}/platform-roles", new { name, permissions = new[] { "patients.read" } });
        Assert.Equal(HttpStatusCode.BadRequest, bad);
        var (cs, cb) = await _env.SuperAdmin.SendAsync(HttpMethod.Post, $"{Base}/platform-roles", new { name, permissions = new[] { "platform.dashboard.view", "platform.audits.view" } });
        Assert.True(cs == HttpStatusCode.Created, cb);
        var id = JsonDocument.Parse(cb).RootElement.GetProperty("id").GetGuid();

        var (rs, rb) = await _env.SuperAdmin.SendAsync(HttpMethod.Get, "/api/v1/superadmin/platform-roles");
        Assert.Equal(HttpStatusCode.OK, rs);
        Assert.Contains(JsonDocument.Parse(rb).RootElement.EnumerateArray(), r => r.GetProperty("roleName").GetString() == name);

        var username = "cr" + Guid.NewGuid().ToString("N")[..8];
        var (us, ub) = await _env.SuperAdmin.SendAsync(HttpMethod.Post, "/api/v1/superadmin/administrators",
            new { username, fullName = "Custom Role", email = username + "@example.test", phone = "9000000002", platformRole = name });
        Assert.True(us == HttpStatusCode.Created, ub);

        var (del, _) = await _env.SuperAdmin.SendAsync(HttpMethod.Delete, $"{Base}/platform-roles/{id}");
        Assert.Equal(HttpStatusCode.BadRequest, del);
    }
}
