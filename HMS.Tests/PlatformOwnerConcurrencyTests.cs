using System.Diagnostics;
using System.Net;
using System.Text.Json;
using HMS.Application.Security;
using HMS.Tests.Infrastructure;
using Npgsql;
using Xunit;
using Xunit.Abstractions;

namespace HMS.Tests;

[Collection("api")]
public sealed class PlatformOwnerConcurrencyTests
{
    private readonly TestEnvironment _env;
    private readonly ITestOutputHelper _output;
    public PlatformOwnerConcurrencyTests(TestEnvironment env, ITestOutputHelper output) { _env = env; _output = output; }

    private static readonly string FullOwnerJson = JsonSerializer.Serialize(PlatformPermissions.DefaultsForRole("Platform Owner"));
    private static string Url(string path) => "/api/v1/superadmin/" + path;

    private async Task SqlAsync(string sql, params (string, object?)[] args)
    {
        await using var c = new NpgsqlConnection(_env.ConnectionString);
        await c.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, c);
        foreach (var (k, v) in args) cmd.Parameters.AddWithValue(k, v ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync();
    }

    private async Task<long> ActiveOwnersAsync()
    {
        await using var c = new NpgsqlConnection(_env.ConnectionString);
        await c.OpenAsync();
        await using var cmd = new NpgsqlCommand("SELECT count(*) FROM \"Users\" WHERE \"IsPlatformAdmin\" AND \"PlatformRole\"='Platform Owner' AND \"IsActive\" AND NOT \"IsDeleted\"", c);
        return (long)(await cmd.ExecuteScalarAsync())!;
    }

    private async Task<Guid> CreateOwnerAsync()
    {
        var n = "own" + Guid.NewGuid().ToString("N")[..10];
        var (s, b) = await _env.SuperAdmin.SendAsync(HttpMethod.Post, Url("administrators"),
            new { username = n, fullName = n, email = n + "@example.test", platformRole = "Platform Owner" });
        Assert.Equal(HttpStatusCode.Created, s);
        var id = JsonDocument.Parse(b).RootElement.GetProperty("id").GetGuid();
        await SqlAsync("UPDATE \"Users\" SET \"MustChangePassword\"=false WHERE \"Id\"=@i", ("i", id));
        return id;
    }

    private async Task<ApiClient> ClientAsync(Guid id) => _env.Client(_env.MintToken(id, await _env.SecurityStampOfAsync(id), null));

    private Task ResetOwnersAsync(params Guid[] ids) =>
        SqlAsync("UPDATE \"Users\" SET \"PlatformRole\"='Platform Owner', \"PlatformPermissionsJson\"=@j, \"IsActive\"=true, \"MustChangePassword\"=false WHERE \"Id\" = ANY(@ids)",
            ("j", FullOwnerJson), ("ids", ids));

    private static Task<(HttpStatusCode Status, string Body)> Demote(ApiClient actor, Guid target) =>
        actor.SendAsync(HttpMethod.Put, Url($"administrators/{target}"),
            new { email = "e@example.test", platformRole = "Super Admin", permissions = PlatformPermissions.DefaultsForRole("Super Admin") });

    private static Task<(HttpStatusCode Status, string Body)> Toggle(ApiClient actor, Guid target) =>
        actor.SendAsync(HttpMethod.Put, Url($"administrators/{target}/toggle-status"));

    private async Task WithOwnersAsync(int count, Func<Guid[], Task> body)
    {
        var ids = new List<Guid>();
        for (var i = 0; i < count; i++) ids.Add(await CreateOwnerAsync());
        await SqlAsync("UPDATE \"Users\" SET \"IsActive\"=false WHERE \"Username\"='superadmin'");
        try { await body(ids.ToArray()); }
        finally
        {
            await SqlAsync("UPDATE \"Users\" SET \"IsActive\"=true WHERE \"Username\"='superadmin'");
            await SqlAsync("UPDATE \"Users\" SET \"PlatformRole\"='Read-Only Auditor', \"PlatformPermissionsJson\"='[\"platform.dashboard.view\"]', \"IsActive\"=false WHERE \"Id\" = ANY(@ids)", ("ids", ids.ToArray()));
        }
    }

    public static IEnumerable<object[]> Modes() { yield return new object[] { "demote" }; yield return new object[] { "deactivate" }; }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task Two_owners_removing_each_other_at_once_never_leave_the_platform_without_an_owner(string mode)
    {
        await WithOwnersAsync(2, async owners =>
        {
            var (x, y) = (owners[0], owners[1]);
            const int repetitions = 30;
            var oneWins = 0;
            for (var i = 0; i < repetitions; i++)
            {
                await ResetOwnersAsync(x, y);
                var cx = await ClientAsync(x);
                var cy = await ClientAsync(y);
                Task<(HttpStatusCode Status, string Body)> Hit(ApiClient c, Guid target) => mode == "demote" ? Demote(c, target) : Toggle(c, target);
                var results = await Task.WhenAll(Hit(cx, y), Hit(cy, x));

                var ok = results.Count(r => r.Status == HttpStatusCode.OK);
                var left = await ActiveOwnersAsync();
                Assert.True(left >= 1, $"rep {i} ({mode}): {left} active Owners left; statuses {(int)results[0].Status}/{(int)results[1].Status}");
                Assert.True(ok <= 1, $"rep {i} ({mode}): both removals succeeded ({(int)results[0].Status}/{(int)results[1].Status})");
                Assert.All(results.Where(r => r.Status != HttpStatusCode.OK),
                    r => Assert.True(r.Status is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden, $"unexpected {(int)r.Status}: {r.Body}"));
                if (ok == 1) oneWins++;
            }
            _output.WriteLine($"{mode}: {repetitions} repetitions, exactly one removal won in {oneWins}, the other was refused/revoked; Owners never reached 0");
            Assert.Equal(repetitions, oneWins);
        });
    }

    [Fact]
    public async Task The_refused_request_reports_the_last_owner_guard_when_it_gets_that_far()
    {
        await WithOwnersAsync(2, async owners =>
        {
            var (x, y) = (owners[0], owners[1]);
            var cx = await ClientAsync(x);
            Assert.Equal(HttpStatusCode.OK, (await Toggle(cx, y)).Status);
            var (status, body) = await Toggle(cx, x);
            Assert.Equal(HttpStatusCode.BadRequest, status);
            Assert.Contains("last active Platform Owner", body);
            Assert.Equal(1, await ActiveOwnersAsync());
        });
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task Three_owners_non_conflicting_removals_both_succeed_concurrently(string mode)
    {
        await WithOwnersAsync(3, async owners =>
        {
            var (x, y, z) = (owners[0], owners[1], owners[2]);
            for (var i = 0; i < 10; i++)
            {
                await ResetOwnersAsync(x, y, z);
                var cx = await ClientAsync(x);
                Task<(HttpStatusCode Status, string Body)> Hit(Guid target) => mode == "demote" ? Demote(cx, target) : Toggle(cx, target);
                var results = await Task.WhenAll(Hit(y), Hit(z));
                Assert.All(results, r => Assert.True(r.Status == HttpStatusCode.OK, $"rep {i}: {(int)r.Status} {r.Body}"));
                Assert.Equal(1, await ActiveOwnersAsync());
            }
        });
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task Three_owners_removing_each_other_in_a_ring_always_keep_one(string mode)
    {
        await WithOwnersAsync(3, async owners =>
        {
            for (var i = 0; i < 10; i++)
            {
                await ResetOwnersAsync(owners);
                var clients = new[] { await ClientAsync(owners[0]), await ClientAsync(owners[1]), await ClientAsync(owners[2]) };
                var results = await Task.WhenAll(Enumerable.Range(0, 3).Select(k =>
                    mode == "demote" ? Demote(clients[k], owners[(k + 1) % 3]) : Toggle(clients[k], owners[(k + 1) % 3])));
                var left = await ActiveOwnersAsync();
                Assert.True(left >= 1, $"rep {i} ({mode}): {left} Owners left; {string.Join("/", results.Select(r => (int)r.Status))}");
            }
        });
    }

    [Fact]
    public async Task Unrelated_administrator_operations_are_not_blocked_while_owners_contend()
    {
        await WithOwnersAsync(3, async owners =>
        {
            var (x, y, z) = (owners[0], owners[1], owners[2]);
            await ResetOwnersAsync(x, y, z);
            var cx = await ClientAsync(x);
            var cy = await ClientAsync(y);
            var cz = await ClientAsync(z);

            var staff = new List<Guid>();
            for (var i = 0; i < 10; i++)
            {
                var n = "stf" + Guid.NewGuid().ToString("N")[..10];
                var (s, b) = await cz.SendAsync(HttpMethod.Post, Url("administrators"),
                    new { username = n, fullName = n, email = n + "@example.test", platformRole = "Read-Only Auditor" });
                Assert.Equal(HttpStatusCode.Created, s);
                staff.Add(JsonDocument.Parse(b).RootElement.GetProperty("id").GetGuid());
            }

            var sw = Stopwatch.StartNew();
            var tasks = new List<Task<(string Name, HttpStatusCode Status)>>();
            async Task<(string, HttpStatusCode)> Run(string name, Func<Task<(HttpStatusCode Status, string Body)>> call) => (name, (await call()).Status);

            tasks.Add(Run("contend-1", () => Demote(cx, y)));
            tasks.Add(Run("contend-2", () => Demote(cy, x)));
            foreach (var id in staff.Take(4))
                tasks.Add(Run("rename", () => cz.SendAsync(HttpMethod.Put, Url($"administrators/{id}"),
                    new { fullName = "Renamed", email = "r@example.test", platformRole = "Read-Only Auditor", permissions = new[] { "platform.dashboard.view" } })));
            foreach (var id in staff.Skip(4).Take(3))
                tasks.Add(Run("toggle", () => cz.SendAsync(HttpMethod.Put, Url($"administrators/{id}/toggle-status"))));
            foreach (var id in staff.Skip(7))
                tasks.Add(Run("reset", () => cz.SendAsync(HttpMethod.Post, Url($"administrators/{id}/reset-credentials"))));
            tasks.Add(Run("create", () => cz.SendAsync(HttpMethod.Post, Url("administrators"),
                new { username = "stf" + Guid.NewGuid().ToString("N")[..10], fullName = "New", email = "n" + Guid.NewGuid().ToString("N")[..6] + "@example.test", platformRole = "Finance Viewer" })));
            tasks.Add(Run("list", () => cz.GetAsync(Url("administrators"))));
            tasks.Add(Run("hospitals", () => cz.GetAsync(Url("hospitals"))));

            var finished = await Task.WhenAny(Task.WhenAll(tasks), Task.Delay(TimeSpan.FromSeconds(60)));
            Assert.True(finished == Task.WhenAll(tasks) || tasks.All(t => t.IsCompleted), "administrator operations did not finish: the Owner lock blocked them");
            var results = await Task.WhenAll(tasks);
            sw.Stop();
            _output.WriteLine($"{results.Length} concurrent operations finished in {sw.ElapsedMilliseconds} ms");

            foreach (var (name, status) in results.Where(r => !r.Name.StartsWith("contend")))
                Assert.True(status is HttpStatusCode.OK or HttpStatusCode.Created, $"{name} returned {(int)status}");
            Assert.True(await ActiveOwnersAsync() >= 1);
        });
    }

    private const string Am = "platform.admins.manage";
    private static readonly string NoAmOwnerJson = JsonSerializer.Serialize(PlatformPermissions.DefaultsForRole("Platform Owner").Where(p => p != Am));

    private Task SetOwnerAsync(Guid id, string json, bool active = true) =>
        SqlAsync("UPDATE \"Users\" SET \"PlatformRole\"='Platform Owner', \"PlatformPermissionsJson\"=@j, \"IsActive\"=@a, \"MustChangePassword\"=false WHERE \"Id\"=@i",
            ("j", json), ("a", active), ("i", id));

    private async Task<long> OwnerAdminManagersAsync()
    {
        await using var c = new NpgsqlConnection(_env.ConnectionString);
        await c.OpenAsync();
        await using var cmd = new NpgsqlCommand("SELECT count(*) FROM \"Users\" WHERE \"IsPlatformAdmin\" AND \"PlatformRole\"='Platform Owner' AND \"IsActive\" AND NOT \"IsDeleted\" AND \"PlatformPermissionsJson\" LIKE '%platform.admins.manage%'", c);
        return (long)(await cmd.ExecuteScalarAsync())!;
    }

    private async Task<string?> ScalarAsync(string sql, params (string, object?)[] args)
    {
        await using var c = new NpgsqlConnection(_env.ConnectionString);
        await c.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, c);
        foreach (var (k, v) in args) cmd.Parameters.AddWithValue(k, v ?? DBNull.Value);
        return (await cmd.ExecuteScalarAsync())?.ToString();
    }

    private static Task<(HttpStatusCode Status, string Body)> StripAm(ApiClient actor, Guid target) =>
        actor.SendAsync(HttpMethod.Put, Url($"administrators/{target}"),
            new { email = "e@example.test", platformRole = "Platform Owner", permissions = PlatformPermissions.DefaultsForRole("Platform Owner").Where(p => p != Am) });

    [Fact]
    public async Task Two_owners_stripping_admins_manage_from_each_other_at_once_keep_a_manager()
    {
        await WithOwnersAsync(2, async owners =>
        {
            var (x, y) = (owners[0], owners[1]);
            var oneWins = 0;
            for (var i = 0; i < 30; i++)
            {
                await ResetOwnersAsync(x, y);
                var cx = await ClientAsync(x);
                var cy = await ClientAsync(y);
                var results = await Task.WhenAll(StripAm(cx, y), StripAm(cy, x));
                var ok = results.Count(r => r.Status == HttpStatusCode.OK);
                var managers = await OwnerAdminManagersAsync();
                Assert.True(managers >= 1, $"rep {i}: no Owner holds admins.manage; {(int)results[0].Status}/{(int)results[1].Status}");
                Assert.True(ok <= 1, $"rep {i}: both strips succeeded");
                Assert.All(results.Where(r => r.Status != HttpStatusCode.OK),
                    r => Assert.True(r.Status is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden, $"unexpected {(int)r.Status}: {r.Body}"));
                if (ok == 1) oneWins++;
            }
            _output.WriteLine($"strip: 30 repetitions, one strip won in {oneWins}; an Owner always kept platform.admins.manage");
            Assert.Equal(30, oneWins);
        });
    }

    [Fact]
    public async Task Two_manager_owners_deactivating_themselves_at_once_leave_one_manager_even_with_other_owners()
    {
        await WithOwnersAsync(3, async owners =>
        {
            var (x, y, z) = (owners[0], owners[1], owners[2]);
            var guardRefusals = 0;
            for (var i = 0; i < 30; i++)
            {
                await SetOwnerAsync(x, FullOwnerJson); await SetOwnerAsync(y, FullOwnerJson); await SetOwnerAsync(z, NoAmOwnerJson);
                var cx = await ClientAsync(x);
                var cy = await ClientAsync(y);
                var results = await Task.WhenAll(Toggle(cx, x), Toggle(cy, y));
                Assert.True(await OwnerAdminManagersAsync() >= 1, $"rep {i}: no active Owner holds admins.manage; {(int)results[0].Status}/{(int)results[1].Status}");
                Assert.Equal(1, results.Count(r => r.Status == HttpStatusCode.OK));
                var refused = results.Single(r => r.Status != HttpStatusCode.OK);
                Assert.Equal(HttpStatusCode.BadRequest, refused.Status);
                Assert.Contains("LAST_PLATFORM_ADMIN_MANAGER", refused.Body);
                guardRefusals++;
            }
            _output.WriteLine($"self-deactivation: 30 repetitions, the manager guard refused the second request {guardRefusals} times; Owners with admins.manage never reached 0");
        });
    }

    [Fact]
    public async Task Self_removal_and_role_change_edge_cases()
    {
        await WithOwnersAsync(3, async owners =>
        {
            var (x, y, z) = (owners[0], owners[1], owners[2]);
            await SetOwnerAsync(x, FullOwnerJson); await SetOwnerAsync(y, FullOwnerJson); await SetOwnerAsync(z, NoAmOwnerJson);
            var cx = await ClientAsync(x);

            Assert.Equal(HttpStatusCode.Forbidden, (await StripAm(cx, x)).Status);
            Assert.Equal(HttpStatusCode.Forbidden, (await Demote(cx, x)).Status);

            var cz = await ClientAsync(z);
            Assert.Equal(HttpStatusCode.Forbidden, (await StripAm(cz, y)).Status);
            Assert.Equal(HttpStatusCode.Forbidden, (await Toggle(cz, y)).Status);

            var name = "mgr" + Guid.NewGuid().ToString("N")[..8];
            var (cs, cb) = await cx.SendAsync(HttpMethod.Post, Url("administrators"),
                new { username = name, fullName = name, email = name + "@example.test", platformRole = "Super Admin", permissions = new[] { "platform.dashboard.view", Am } });
            Assert.Equal(HttpStatusCode.Created, cs);
            var mgr = JsonDocument.Parse(cb).RootElement.GetProperty("id").GetGuid();
            await SqlAsync("UPDATE \"Users\" SET \"MustChangePassword\"=false WHERE \"Id\"=@i", ("i", mgr));
            var cm = await ClientAsync(mgr);
            Assert.Equal(HttpStatusCode.Forbidden, (await StripAm(cm, x)).Status);
            Assert.Equal(HttpStatusCode.Forbidden, (await Demote(cm, y)).Status);
            Assert.Equal(HttpStatusCode.Forbidden, (await Toggle(cm, x)).Status);

            Assert.Equal(HttpStatusCode.OK, (await Demote(cx, y)).Status);
            Assert.Equal(1, await OwnerAdminManagersAsync());
            cx = await ClientAsync(x);
            var (status, body) = await Toggle(cx, x);
            Assert.Equal(HttpStatusCode.BadRequest, status);
            Assert.Contains("LAST_PLATFORM_ADMIN_MANAGER", body);
            Assert.Equal("True", await ScalarAsync("SELECT \"IsActive\" FROM \"Users\" WHERE \"Id\"=@i", ("i", x)));
            await SetOwnerAsync(y, FullOwnerJson);
            cx = await ClientAsync(x);
            Assert.Equal(HttpStatusCode.OK, (await Toggle(cx, x)).Status);
            Assert.Equal(1, await OwnerAdminManagersAsync());
            await SqlAsync("UPDATE \"Users\" SET \"IsActive\"=false WHERE \"Id\"=@i", ("i", mgr));
        });
    }

    private async Task WithFaultAsync(string username, string errorCode, Func<Task> body)
    {
        await SqlAsync("DROP TRIGGER IF EXISTS zz_fault ON \"Users\"; DROP FUNCTION IF EXISTS zz_fault_fn(); DROP SEQUENCE IF EXISTS zz_fault_seq;");
        await SqlAsync("CREATE SEQUENCE zz_fault_seq");
        await SqlAsync($"CREATE FUNCTION zz_fault_fn() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF nextval('zz_fault_seq') = 1 THEN RAISE EXCEPTION 'injected fault' USING ERRCODE = '{errorCode}'; END IF; RETURN NEW; END $$");
        await SqlAsync("CREATE TRIGGER zz_fault BEFORE UPDATE ON \"Users\" FOR EACH ROW WHEN (OLD.\"Username\" = '" + username + "') EXECUTE FUNCTION zz_fault_fn()");
        try { await body(); }
        finally { await SqlAsync("DROP TRIGGER IF EXISTS zz_fault ON \"Users\"; DROP FUNCTION IF EXISTS zz_fault_fn(); DROP SEQUENCE IF EXISTS zz_fault_seq;"); }
    }

    private async Task<string> UsernameAsync(Guid id) => (await ScalarAsync("SELECT \"Username\" FROM \"Users\" WHERE \"Id\"=@i", ("i", id)))!;
    private Task<string?> AuditCountAsync(string action, Guid id) =>
        ScalarAsync("SELECT count(*) FROM \"AuditEvents\" WHERE \"Action\"=@a AND \"EntityId\"=@e", ("a", action), ("e", id.ToString()));

    [Fact]
    public async Task A_transient_failure_is_retried_and_the_change_applies_exactly_once()
    {
        await WithOwnersAsync(3, async owners =>
        {
            var (x, y, z) = (owners[0], owners[1], owners[2]);
            await SetOwnerAsync(x, FullOwnerJson); await SetOwnerAsync(y, FullOwnerJson); await SetOwnerAsync(z, NoAmOwnerJson);
            var cx = await ClientAsync(x);
            await WithFaultAsync(await UsernameAsync(y), "40001", async () =>
            {
                var (status, body) = await Toggle(cx, y);
                Assert.True(status == HttpStatusCode.OK, $"{(int)status} {body}");
            });
            Assert.Equal("False", await ScalarAsync("SELECT \"IsActive\" FROM \"Users\" WHERE \"Id\"=@i", ("i", y)));
            Assert.Equal("1", await AuditCountAsync("platform_admin.deactivated", y));
            Assert.True(await OwnerAdminManagersAsync() >= 1);
        });
    }

    [Fact]
    public async Task The_manager_invariant_is_still_enforced_when_the_request_is_retried()
    {
        await WithOwnersAsync(3, async owners =>
        {
            var (x, y, z) = (owners[0], owners[1], owners[2]);
            await SetOwnerAsync(x, FullOwnerJson); await SetOwnerAsync(y, NoAmOwnerJson); await SetOwnerAsync(z, NoAmOwnerJson);
            var cx = await ClientAsync(x);
            var stamp = await _env.SecurityStampOfAsync(x);
            await WithFaultAsync(await UsernameAsync(x), "40001", async () =>
            {
                var (status, body) = await Toggle(cx, x);
                Assert.Equal(HttpStatusCode.BadRequest, status);
                Assert.Contains("LAST_PLATFORM_ADMIN_MANAGER", body);
            });
            Assert.Equal("True", await ScalarAsync("SELECT \"IsActive\" FROM \"Users\" WHERE \"Id\"=@i", ("i", x)));
            Assert.Equal(stamp, await _env.SecurityStampOfAsync(x));
            Assert.Equal("0", await AuditCountAsync("platform_admin.deactivated", x));
            Assert.Equal(1, await OwnerAdminManagersAsync());
        });
    }

    [Fact]
    public async Task A_hard_failure_rolls_back_releases_the_lock_and_leaves_the_invariant_intact()
    {
        await WithOwnersAsync(3, async owners =>
        {
            var (x, y, z) = (owners[0], owners[1], owners[2]);
            await SetOwnerAsync(x, FullOwnerJson); await SetOwnerAsync(y, FullOwnerJson); await SetOwnerAsync(z, NoAmOwnerJson);
            var cx = await ClientAsync(x);
            await WithFaultAsync(await UsernameAsync(y), "XX000", async () =>
            {
                var (status, _) = await Toggle(cx, y);
                Assert.True((int)status >= 500, $"expected a server error, got {(int)status}");
            });
            Assert.Equal("True", await ScalarAsync("SELECT \"IsActive\" FROM \"Users\" WHERE \"Id\"=@i", ("i", y)));
            Assert.Equal("0", await AuditCountAsync("platform_admin.deactivated", y));

            var sw = Stopwatch.StartNew();
            Assert.Equal(HttpStatusCode.OK, (await Toggle(cx, y)).Status);
            Assert.True(sw.ElapsedMilliseconds < 10_000, "lock was not released after the failed request");
            await SetOwnerAsync(y, FullOwnerJson);
            cx = await ClientAsync(x); var cy = await ClientAsync(y);
            var results = await Task.WhenAll(Toggle(cx, x), Toggle(cy, y));
            Assert.Equal(1, results.Count(r => r.Status == HttpStatusCode.OK));
            Assert.True(await OwnerAdminManagersAsync() >= 1);
        });
    }
}
