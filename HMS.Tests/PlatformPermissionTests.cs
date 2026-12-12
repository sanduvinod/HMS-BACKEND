using System.Net;
using System.Reflection;
using System.Text.Json;
using HMS.API.Controllers;
using HMS.API.Security;
using HMS.Application.Security;
using HMS.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Npgsql;
using Xunit;

namespace HMS.Tests;

[Collection("api")]
public sealed class PlatformPermissionTests
{
    private readonly TestEnvironment _env;
    public PlatformPermissionTests(TestEnvironment env) => _env = env;

    private const string D = "platform.dashboard.view", HV = "platform.hospitals.view", HM = "platform.hospitals.manage",
        HS = "platform.hospitals.suspend", PV = "platform.plans.view", PM = "platform.plans.manage",
        SV = "platform.subscriptions.view", SM = "platform.subscriptions.manage", AV = "platform.audits.view",
        FV = "platform.finance.view", AM = "platform.admins.manage", ST = "platform.settings.manage";

    private static readonly string G = Guid.NewGuid().ToString();

    private static readonly (HttpMethod Method, string Path, string[] Any)[] Endpoints =
    {
        (HttpMethod.Get, "dashboard-stats", new[] { D }),
        (HttpMethod.Get, "hospitals", new[] { HV }),
        (HttpMethod.Get, $"hospitals/{G}", new[] { HV }),
        (HttpMethod.Get, "hospitals/file/none/none.png", new[] { HV }),
        (HttpMethod.Post, "hospitals", new[] { HM }),
        (HttpMethod.Put, $"hospitals/{G}", new[] { HM }),
        (HttpMethod.Post, $"hospitals/{G}/reissue-credentials", new[] { HM }),
        (HttpMethod.Post, "hospitals/upload-document", new[] { HM }),
        (HttpMethod.Put, $"hospitals/{G}/toggle-status", new[] { HS }),
        (HttpMethod.Get, "subscription-plans", new[] { PV }),
        (HttpMethod.Post, "subscription-plans", new[] { PM }),
        (HttpMethod.Put, $"subscription-plans/{G}", new[] { PM }),
        (HttpMethod.Put, $"subscription-plans/{G}/toggle-status", new[] { PM }),
        (HttpMethod.Get, "administrators", new[] { AM }),
        (HttpMethod.Post, "administrators", new[] { AM }),
        (HttpMethod.Put, $"administrators/{G}", new[] { AM }),
        (HttpMethod.Put, $"administrators/{G}/toggle-status", new[] { AM }),
        (HttpMethod.Post, $"administrators/{G}/reset-credentials", new[] { AM }),
        (HttpMethod.Get, "platform-roles", new[] { AM }),
        (HttpMethod.Get, "modules", new[] { HV }),
        (HttpMethod.Post, "modules/release", new[] { HM }),
        (HttpMethod.Get, $"hospitals/{G}/subscription", new[] { SV }),
        (HttpMethod.Post, $"hospitals/{G}/subscription", new[] { SM }),
        (HttpMethod.Put, $"hospitals/{G}/subscription/extend", new[] { SM }),
        (HttpMethod.Get, "subscriptions/history", new[] { SV, FV }),
        (HttpMethod.Get, "audits", new[] { AV }),
        (HttpMethod.Get, "audit-logs", new[] { AV }),
        (HttpMethod.Get, "settings", new[] { D }),
        (HttpMethod.Put, "settings", new[] { ST }),
        (HttpMethod.Post, "settings/logo", new[] { ST }),
    };

    private static readonly Dictionary<string, string[]> RolePermissions = new()
    {
        ["Platform Owner"] = new[] { D, HV, HM, HS, PV, PM, SV, SM, AV, FV, AM, ST },
        ["Super Admin"] = new[] { D, HV, HM, HS, PV, PM, SV, SM, AV, FV, ST },
        ["Subscription Manager"] = new[] { D, HV, HM, PV, PM, SV, SM, AV },
        ["Finance Viewer"] = new[] { D, HV, PV, SV, AV, FV },
        ["Read-Only Auditor"] = new[] { D, HV, PV, SV, AV },
    };

    private static string Json(IEnumerable<string> perms) => JsonSerializer.Serialize(perms);

    private async Task SqlAsync(string sql, params (string, object?)[] args)
    {
        await using var conn = new NpgsqlConnection(_env.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        foreach (var (k, v) in args) cmd.Parameters.AddWithValue(k, v ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync();
    }

    private async Task<string?> ScalarAsync(string sql, params (string, object?)[] args)
    {
        await using var conn = new NpgsqlConnection(_env.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        foreach (var (k, v) in args) cmd.Parameters.AddWithValue(k, v ?? DBNull.Value);
        return (await cmd.ExecuteScalarAsync())?.ToString();
    }

    private async Task<(Guid Id, ApiClient Client)> AdminAsync(string? role, string? permissionsJson, bool viaApi = true)
    {
        var name = "pa" + Guid.NewGuid().ToString("N")[..10];
        var (status, body) = await _env.SuperAdmin.SendAsync(HttpMethod.Post, "/api/v1/superadmin/administrators",
            new { username = name, fullName = name, email = name + "@example.test", phone = "9000000001", platformRole = "Read-Only Auditor", permissions = new[] { D } });
        Assert.True(status == HttpStatusCode.Created, $"setup: create admin returned {(int)status}: {body}");
        var id = JsonDocument.Parse(body).RootElement.GetProperty("id").GetGuid();
        await SqlAsync("UPDATE \"Users\" SET \"PlatformRole\"=@r, \"PlatformPermissionsJson\"=@p, \"MustChangePassword\"=false WHERE \"Id\"=@id",
            ("r", role), ("p", permissionsJson), ("id", id));
        return (id, await ClientAsync(id));
    }

    private async Task<ApiClient> ClientAsync(Guid id) =>
        _env.Client(_env.MintToken(id, await _env.SecurityStampOfAsync(id), null));

    private static string Url(string path) => "/api/v1/superadmin/" + path;

    private static async Task<HttpStatusCode> CallAsync(ApiClient c, (HttpMethod Method, string Path, string[] Any) e) =>
        (await c.SendAsync(e.Method, Url(e.Path))).Status;

    [Fact]
    public void Every_super_admin_action_declares_a_platform_permission()
    {
        var actions = typeof(SuperAdminController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any()).ToList();
        Assert.NotEmpty(actions);
        var missing = actions.Where(m => !m.GetCustomAttributes<RequirePlatformPermissionAttribute>().Any()).Select(m => m.Name).ToList();
        Assert.True(missing.Count == 0, "Super Admin actions without a platform permission: " + string.Join(", ", missing));
        Assert.Equal(actions.Count, Endpoints.Length);
    }

    [Fact]
    public void Platform_permission_attribute_rejects_unknown_codes()
    {
        Assert.Throws<ArgumentException>(() => new RequirePlatformPermissionAttribute("platform.nope"));
        Assert.Throws<ArgumentException>(() => new RequirePlatformPermissionAttribute());
    }

    [Fact]
    public async Task Role_by_endpoint_matrix_allows_exactly_the_granted_permissions()
    {
        var failures = new List<string>();
        foreach (var (role, perms) in RolePermissions)
        {
            var (_, client) = await AdminAsync(role, Json(perms));
            foreach (var e in Endpoints)
            {
                var status = await CallAsync(client, e);
                var allowed = e.Any.Any(perms.Contains);
                if (allowed && status is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)
                    failures.Add($"{role}: {e.Method} {e.Path} should be allowed but returned {(int)status}");
                if (!allowed && status != HttpStatusCode.Forbidden)
                    failures.Add($"{role}: {e.Method} {e.Path} should be 403 but returned {(int)status}");
            }
        }
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public async Task Platform_owner_bootstrap_account_keeps_full_access()
    {
        var stored = await ScalarAsync("SELECT \"PlatformPermissionsJson\" FROM \"Users\" WHERE \"Username\"='superadmin'");
        Assert.Equal(RolePermissions["Platform Owner"].OrderBy(x => x), PlatformPermissions.ParseStored(stored).OrderBy(x => x));
        Assert.Equal(RolePermissions["Platform Owner"].Length, JsonSerializer.Deserialize<List<string>>(stored!)!.Count);
        foreach (var e in Endpoints.Where(x => x.Method == HttpMethod.Get))
        {
            var status = await CallAsync(_env.SuperAdmin, e);
            Assert.True(status != HttpStatusCode.Forbidden && status != HttpStatusCode.Unauthorized, $"Owner {e.Path} returned {(int)status}");
        }
        foreach (var path in new[] { "dashboard-stats", "hospitals", "subscription-plans", "administrators", "platform-roles", "subscriptions/history", "audit-logs", "settings" })
            Assert.Equal(HttpStatusCode.OK, (await _env.SuperAdmin.GetAsync(Url(path))).Status);
    }

    [Fact]
    public async Task Unauthenticated_and_hospital_users_cannot_reach_super_admin_endpoints()
    {
        var anonymous = _env.Client();
        foreach (var e in Endpoints)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await CallAsync(anonymous, e));
            Assert.Equal(HttpStatusCode.Forbidden, await CallAsync(_env.A.Admin, e));
        }
    }

    [Fact]
    public async Task Hospital_authorization_is_unchanged()
    {
        Assert.Equal(HttpStatusCode.OK, (await _env.A.Admin.GetAsync("/api/v1/patients")).Status);
        Assert.Equal(HttpStatusCode.OK, (await _env.A.Admin.GetAsync($"/api/v1/patients/{_env.A.PatientId}")).Status);
        Assert.NotEqual(HttpStatusCode.OK, (await _env.A.Admin.GetAsync($"/api/v1/patients/{_env.B.PatientId}")).Status);
        Assert.NotEqual(HttpStatusCode.OK, (await _env.SuperAdmin.GetAsync("/api/v1/patients")).Status);
        var (_, full) = await AdminAsync("Platform Owner", Json(PlatformPermissions.All));
        Assert.NotEqual(HttpStatusCode.OK, (await full.GetAsync("/api/v1/patients")).Status);
    }

    [Fact]
    public async Task Owner_can_create_update_deactivate_and_reset_administrators()
    {
        var name = "own" + Guid.NewGuid().ToString("N")[..8];
        var (cs, cb) = await _env.SuperAdmin.SendAsync(HttpMethod.Post, Url("administrators"),
            new { username = name, fullName = name, email = name + "@example.test", platformRole = "Finance Viewer" });
        Assert.Equal(HttpStatusCode.Created, cs);
        var id = JsonDocument.Parse(cb).RootElement.GetProperty("id").GetGuid();
        Assert.Contains("platform.finance.view", cb);
        Assert.DoesNotContain("platform.admins.manage", cb);

        Assert.Equal(HttpStatusCode.OK, (await _env.SuperAdmin.SendAsync(HttpMethod.Put, Url($"administrators/{id}"),
            new { fullName = "Renamed", email = name + "@example.test", platformRole = "Super Admin", permissions = RolePermissions["Super Admin"] })).Status);
        Assert.Equal(HttpStatusCode.OK, (await _env.SuperAdmin.SendAsync(HttpMethod.Put, Url($"administrators/{id}/toggle-status"))).Status);
        Assert.Equal(HttpStatusCode.OK, (await _env.SuperAdmin.SendAsync(HttpMethod.Post, Url($"administrators/{id}/reset-credentials"))).Status);
    }

    [Fact]
    public async Task Role_and_permission_input_is_validated()
    {
        var name = "val" + Guid.NewGuid().ToString("N")[..8];
        object Req(string? role, string[]? perms) => new { username = name, fullName = name, email = name + "@example.test", platformRole = role, permissions = perms };
        Assert.Equal(HttpStatusCode.BadRequest, (await _env.SuperAdmin.SendAsync(HttpMethod.Post, Url("administrators"), Req("God Mode", null))).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await _env.SuperAdmin.SendAsync(HttpMethod.Post, Url("administrators"), Req("Super Admin", new[] { "platform.root" }))).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await _env.SuperAdmin.SendAsync(HttpMethod.Post, Url("administrators"), Req("Super Admin", new[] { "hospital.patients.view" }))).Status);
        Assert.Equal("0", await ScalarAsync("SELECT count(*) FROM \"Users\" WHERE \"Username\"=@u", ("u", name)));
    }

    [Fact]
    public async Task Admin_manager_without_owner_role_cannot_escalate_or_touch_owners()
    {
        var managerPerms = new[] { D, HV, PV, SV, AV, AM };
        var (managerId, manager) = await AdminAsync("Super Admin", Json(managerPerms));
        var (peerId, _) = await AdminAsync("Read-Only Auditor", Json(new[] { D }));
        var ownerId = Guid.Parse((await ScalarAsync("SELECT \"Id\" FROM \"Users\" WHERE \"Username\"='superadmin'"))!);

        var n1 = "esc" + Guid.NewGuid().ToString("N")[..8];
        var create = await manager.SendAsync(HttpMethod.Post, Url("administrators"),
            new { username = n1, fullName = n1, email = n1 + "@example.test", platformRole = "Super Admin", permissions = new[] { D, FV } });
        Assert.Equal(HttpStatusCode.Forbidden, create.Status);
        var n2 = "esc" + Guid.NewGuid().ToString("N")[..8];
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.SendAsync(HttpMethod.Post, Url("administrators"),
            new { username = n2, fullName = n2, email = n2 + "@example.test", platformRole = "Platform Owner", permissions = new[] { D } })).Status);
        Assert.Equal("0", await ScalarAsync("SELECT count(*) FROM \"Users\" WHERE \"Username\" IN (@a,@b)", ("a", n1), ("b", n2)));

        Assert.Equal(HttpStatusCode.Forbidden, (await manager.SendAsync(HttpMethod.Put, Url($"administrators/{peerId}"),
            new { email = "peer@example.test", platformRole = "Read-Only Auditor", permissions = new[] { D, FV } })).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.SendAsync(HttpMethod.Put, Url($"administrators/{peerId}"),
            new { email = "peer@example.test", platformRole = "Platform Owner", permissions = new[] { D } })).Status);

        Assert.Equal(HttpStatusCode.OK, (await manager.SendAsync(HttpMethod.Put, Url($"administrators/{peerId}"),
            new { fullName = "Peer", email = "peer@example.test", platformRole = "Read-Only Auditor", permissions = new[] { D, HV } })).Status);

        Assert.Equal(HttpStatusCode.Forbidden, (await manager.SendAsync(HttpMethod.Put, Url($"administrators/{ownerId}"),
            new { email = "superadmin@hospital.org", platformRole = "Super Admin", permissions = new[] { D } })).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.SendAsync(HttpMethod.Put, Url($"administrators/{ownerId}/toggle-status"))).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.SendAsync(HttpMethod.Post, Url($"administrators/{ownerId}/reset-credentials"))).Status);
        Assert.Equal("Platform Owner", await ScalarAsync("SELECT \"PlatformRole\" FROM \"Users\" WHERE \"Id\"=@i", ("i", ownerId)));
        Assert.Equal("True", await ScalarAsync("SELECT \"IsActive\" FROM \"Users\" WHERE \"Id\"=@i", ("i", ownerId)));

        var before = await ScalarAsync("SELECT \"PlatformPermissionsJson\" FROM \"Users\" WHERE \"Id\"=@i", ("i", managerId));
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.SendAsync(HttpMethod.Put, Url($"administrators/{managerId}"),
            new { email = "m@example.test", platformRole = "Super Admin", permissions = managerPerms.Append(FV) })).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.SendAsync(HttpMethod.Put, Url($"administrators/{managerId}"),
            new { email = "m@example.test", platformRole = "Platform Owner", permissions = managerPerms })).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.SendAsync(HttpMethod.Put, Url($"administrators/{managerId}"),
            new { email = "m@example.test", platformRole = "Super Admin", permissions = managerPerms.Where(p => p != AV) })).Status);
        Assert.Equal(before, await ScalarAsync("SELECT \"PlatformPermissionsJson\" FROM \"Users\" WHERE \"Id\"=@i", ("i", managerId)));
        Assert.Equal(HttpStatusCode.OK, (await manager.SendAsync(HttpMethod.Put, Url($"administrators/{managerId}"),
            new { fullName = "Manager Renamed", email = "m@example.test", platformRole = "Super Admin", permissions = managerPerms })).Status);
    }

    [Fact]
    public async Task Admin_manager_cannot_take_over_a_more_privileged_non_owner_administrator()
    {
        var (_, manager) = await AdminAsync("Super Admin", Json(new[] { D, HV, AM }));
        var (strongId, _) = await AdminAsync("Super Admin", Json(new[] { D, HV, FV, ST }));
        var hashBefore = await ScalarAsync("SELECT \"PasswordHash\" FROM \"Users\" WHERE \"Id\"=@i", ("i", strongId));
        var emailBefore = await ScalarAsync("SELECT \"Email\" FROM \"Users\" WHERE \"Id\"=@i", ("i", strongId));

        Assert.Equal(HttpStatusCode.Forbidden, (await manager.SendAsync(HttpMethod.Put, Url($"administrators/{strongId}"),
            new { email = "hijack@example.test", platformRole = "Super Admin", permissions = new[] { D, HV, FV, ST } })).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.SendAsync(HttpMethod.Post, Url($"administrators/{strongId}/reset-credentials"))).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.SendAsync(HttpMethod.Put, Url($"administrators/{strongId}/toggle-status"))).Status);
        Assert.Equal(hashBefore, await ScalarAsync("SELECT \"PasswordHash\" FROM \"Users\" WHERE \"Id\"=@i", ("i", strongId)));
        Assert.Equal(emailBefore, await ScalarAsync("SELECT \"Email\" FROM \"Users\" WHERE \"Id\"=@i", ("i", strongId)));
        Assert.Equal("True", await ScalarAsync("SELECT \"IsActive\" FROM \"Users\" WHERE \"Id\"=@i", ("i", strongId)));
    }

    [Fact]
    public async Task Administrators_without_admins_manage_get_403_on_every_administrator_endpoint()
    {
        foreach (var role in new[] { "Super Admin", "Subscription Manager", "Finance Viewer", "Read-Only Auditor" })
        {
            var (_, client) = await AdminAsync(role, Json(RolePermissions[role]));
            foreach (var e in Endpoints.Where(x => x.Path.StartsWith("administrators") || x.Path == "platform-roles"))
                Assert.Equal(HttpStatusCode.Forbidden, await CallAsync(client, e));
        }
    }

    [Fact]
    public async Task Owner_cannot_change_own_role_and_last_owner_is_protected()
    {
        var ownerId = Guid.Parse((await ScalarAsync("SELECT \"Id\" FROM \"Users\" WHERE \"Username\"='superadmin'"))!);
        Assert.Equal(HttpStatusCode.Forbidden, (await _env.SuperAdmin.SendAsync(HttpMethod.Put, Url($"administrators/{ownerId}"),
            new { email = "superadmin@hospital.org", platformRole = "Super Admin", permissions = RolePermissions["Super Admin"] })).Status);
        Assert.Equal(HttpStatusCode.OK, (await _env.SuperAdmin.GetAsync(Url("administrators"))).Status);
    }

    [Fact]
    public async Task Changing_an_administrators_grant_revokes_its_existing_session()
    {
        var (id, client) = await AdminAsync("Super Admin", Json(RolePermissions["Super Admin"]));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(Url("hospitals"))).Status);
        Assert.Equal(HttpStatusCode.OK, (await _env.SuperAdmin.SendAsync(HttpMethod.Put, Url($"administrators/{id}"),
            new { email = "x@example.test", platformRole = "Read-Only Auditor", permissions = RolePermissions["Read-Only Auditor"] })).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Url("hospitals"))).Status);
        var fresh = await ClientAsync(id);
        Assert.Equal(HttpStatusCode.OK, (await fresh.GetAsync(Url("hospitals"))).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await fresh.SendAsync(HttpMethod.Put, Url($"hospitals/{G}/toggle-status"))).Status);
    }

    [Theory]
    [InlineData("{not json")]
    [InlineData("[")]
    [InlineData("{\"a\":1}")]
    [InlineData("\"platform.dashboard.view\"")]
    [InlineData("null")]
    [InlineData("42")]
    [InlineData("[1,2,3]")]
    [InlineData("[\"platform.bogus\"]")]
    [InlineData("[\"PLATFORM.DASHBOARD.VIEW\"]")]
    [InlineData("[\"hospital.patients.view\"]")]
    [InlineData("[]")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Corrupt_empty_or_unknown_permission_data_grants_nothing(string? stored)
    {
        foreach (var role in new[] { "Platform Owner", "Super Admin" })
        {
            var (_, client) = await AdminAsync(role, stored);
            foreach (var e in Endpoints)
                Assert.Equal(HttpStatusCode.Forbidden, await CallAsync(client, e));
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("Root")]
    [InlineData("platform owner")]
    [InlineData("Platform Owner ")]
    [InlineData("Hospital Admin")]
    public async Task Null_or_unknown_platform_role_is_denied_even_with_full_permissions(string? role)
    {
        var (_, client) = await AdminAsync(role, Json(PlatformPermissions.All));
        foreach (var path in new[] { "dashboard-stats", "hospitals", "administrators", "settings" })
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Url(path))).Status);
    }

    [Fact]
    public async Task Minimum_permissions_open_only_what_is_listed()
    {
        var (_, client) = await AdminAsync("Super Admin", Json(new[] { D }));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(Url("dashboard-stats"))).Status);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(Url("settings"))).Status);
        foreach (var e in Endpoints.Where(x => !x.Any.Contains(D)))
            Assert.Equal(HttpStatusCode.Forbidden, await CallAsync(client, e));

        var (_, mixed) = await AdminAsync("Super Admin", Json(new[] { "platform.bogus", D }));
        Assert.Equal(HttpStatusCode.OK, (await mixed.GetAsync(Url("dashboard-stats"))).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await mixed.GetAsync(Url("hospitals"))).Status);
    }

    [Fact]
    public void Stored_permission_parsing_fails_closed()
    {
        Assert.Empty(PlatformPermissions.ParseStored(null));
        Assert.Empty(PlatformPermissions.ParseStored("{bad"));
        Assert.Empty(PlatformPermissions.ParseStored("[1]"));
        Assert.Empty(PlatformPermissions.ParseStored("[null,\"x\"]"));
        Assert.Equal(new[] { D }, PlatformPermissions.ParseStored("[null,\"platform.dashboard.view\",\"x\"]"));
    }

    [Fact]
    public void Role_defaults_match_the_documented_matrix_and_unknown_roles_get_nothing()
    {
        foreach (var (role, perms) in RolePermissions)
            Assert.Equal(perms.OrderBy(p => p), PlatformPermissions.DefaultsForRole(role).OrderBy(p => p));
        Assert.Empty(PlatformPermissions.DefaultsForRole(null));
        Assert.Empty(PlatformPermissions.DefaultsForRole("Root"));
        Assert.All(PlatformPermissions.All, p => Assert.False(PermissionCatalog.Contains(p)));
    }

    [Fact]
    public async Task Settings_write_and_logo_need_settings_manage_not_hospitals_manage()
    {
        var (_, subMgr) = await AdminAsync("Subscription Manager", Json(RolePermissions["Subscription Manager"]));
        Assert.Equal(HttpStatusCode.Forbidden, (await subMgr.SendAsync(HttpMethod.Put, Url("settings"))).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await subMgr.SendAsync(HttpMethod.Post, Url("settings/logo"))).Status);
        Assert.Equal(HttpStatusCode.OK, (await subMgr.GetAsync(Url("settings"))).Status);

        var (_, granted) = await AdminAsync("Subscription Manager", Json(RolePermissions["Subscription Manager"].Append(ST)));
        Assert.NotEqual(HttpStatusCode.Forbidden, (await granted.SendAsync(HttpMethod.Put, Url("settings"))).Status);
        Assert.NotEqual(HttpStatusCode.Forbidden, (await granted.SendAsync(HttpMethod.Post, Url("settings/logo"))).Status);

        var (_, customSa) = await AdminAsync("Super Admin", Json(RolePermissions["Super Admin"].Where(x => x != ST)));
        Assert.Equal(HttpStatusCode.Forbidden, (await customSa.SendAsync(HttpMethod.Put, Url("settings"))).Status);
        var (_, defaultSa) = await AdminAsync("Super Admin", Json(RolePermissions["Super Admin"]));
        Assert.NotEqual(HttpStatusCode.Forbidden, (await defaultSa.SendAsync(HttpMethod.Put, Url("settings"))).Status);
        Assert.NotEqual(HttpStatusCode.Forbidden, (await _env.SuperAdmin.SendAsync(HttpMethod.Post, Url("settings/logo"))).Status);
    }

    [Fact]
    public async Task Only_a_holder_can_grant_settings_manage()
    {
        var (_, customSa) = await AdminAsync("Super Admin", Json(new[] { D, AM }));
        var name = "stg" + Guid.NewGuid().ToString("N")[..8];
        Assert.Equal(HttpStatusCode.Forbidden, (await customSa.SendAsync(HttpMethod.Post, Url("administrators"),
            new { username = name, fullName = name, email = name + "@example.test", platformRole = "Super Admin", permissions = new[] { D, ST } })).Status);
    }
}
