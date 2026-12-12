using System.Net;
using System.Text.Json;
using HMS.Application.Security;
using HMS.Infrastructure.Persistence;
using HMS.Tests.Infrastructure;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace HMS.Tests;

[Collection("api")]
public sealed class AccessSnapshotTests
{
    private const string Probe = "/api/v1/patients?page=1&pageSize=1";
    private readonly TestEnvironment _env;
    public AccessSnapshotTests(TestEnvironment env) => _env = env;

    private sealed record Staff(Guid UserId, Guid EmployeeId, Guid RoleId, string Username, ApiClient Client);

    private static async Task<JsonElement> Ok(ApiClient c, HttpMethod m, string path, object? body = null)
    {
        var (status, text) = await c.SendAsync(m, path, body);
        Assert.True((int)status is >= 200 and < 300, $"{m} {path} -> {(int)status} {text}");
        return string.IsNullOrWhiteSpace(text) ? default : JsonDocument.Parse(text).RootElement.Clone();
    }

    private async Task<Staff> NewStaffAsync(SeededHospital h, params string[] permissions)
    {
        var tag = Guid.NewGuid().ToString("N")[..8];
        var role = await Ok(h.Admin, HttpMethod.Post, "/api/v1/access/roles", new { name = "Role " + tag, permissions });
        var roleId = role.GetProperty("id").GetGuid();
        var employee = await Ok(h.Admin, HttpMethod.Post, "/api/v1/employees", new
        {
            firstName = "Staff", lastName = tag, gender = "Female", department = "OPD", designation = "Nurse",
            phone = "9" + Random.Shared.NextInt64(100000000, 999999999), salary = 1000, email = $"staff.{tag}@hospital.test", nationalId = Aadhaar(), panNumber = "ABCDE1234F", bankName = "Test Bank", bankAccountNumber = "123456789012", bankIfsc = "TEST0123456", licenceFileKeys = new[] { $"h_{h.HospitalId}/test.pdf" },
        });
        var employeeId = employee.GetProperty("id").GetGuid();
        var issued = await Ok(h.Admin, HttpMethod.Post, $"/api/v1/access/users/from-employee/{employeeId}", new { roleIds = new[] { roleId } });
        var username = issued.GetProperty("username").GetString()!;
        var temporary = issued.GetProperty("temporaryPassword").GetString()!;

        var first = _env.Client(await _env.LoginAsync(username, temporary));
        var changed = await Ok(first, HttpMethod.Post, "/api/v1/auth/change-password", new { currentPassword = temporary, newPassword = TestEnvironment.NewPassword });
        return new Staff(issued.GetProperty("userId").GetGuid(), employeeId, roleId, username, _env.Client(changed.GetProperty("token").GetString()));
    }

    private static string Aadhaar() => "2" + Random.Shared.NextInt64(10000000000, 99999999999);

    private static async Task<HttpStatusCode> Status(ApiClient c) => (await c.GetAsync(Probe)).Status;

    [Fact]
    public async Task A_new_login_must_change_the_temporary_password_before_anything_else()
    {
        var h = await _env.CreateHospitalAsync("Gate");
        var tag = Guid.NewGuid().ToString("N")[..8];
        var role = await Ok(h.Admin, HttpMethod.Post, "/api/v1/access/roles", new { name = "Role " + tag, permissions = new[] { "patients.read" } });
        var employee = await Ok(h.Admin, HttpMethod.Post, "/api/v1/employees", new
        {
            firstName = "Gate", lastName = tag, gender = "Male", department = "OPD", designation = "Clerk",
            phone = "9" + Random.Shared.NextInt64(100000000, 999999999), salary = 1000, email = $"gate.{tag}@hospital.test", nationalId = Aadhaar(), panNumber = "ABCDE1234F", bankName = "Test Bank", bankAccountNumber = "123456789012", bankIfsc = "TEST0123456", licenceFileKeys = new[] { $"h_{h.HospitalId}/test.pdf" },
        });
        var issued = await Ok(h.Admin, HttpMethod.Post, $"/api/v1/access/users/from-employee/{employee.GetProperty("id").GetGuid()}",
            new { roleIds = new[] { role.GetProperty("id").GetGuid() } });
        var client = _env.Client(await _env.LoginAsync(issued.GetProperty("username").GetString()!, issued.GetProperty("temporaryPassword").GetString()!));

        var (status, body) = await client.GetAsync(Probe);
        Assert.Equal(HttpStatusCode.Forbidden, status);
        Assert.Contains("PASSWORD_CHANGE_REQUIRED", body);
    }

    [Fact]
    public async Task Removing_a_permission_from_a_role_takes_effect_on_the_next_request_even_after_it_was_used()
    {
        var h = await _env.CreateHospitalAsync("Revoke");
        var staff = await NewStaffAsync(h, "patients.read");
        Assert.Equal(HttpStatusCode.OK, await Status(staff.Client));
        Assert.Equal(HttpStatusCode.OK, await Status(staff.Client));

        await Ok(h.Admin, HttpMethod.Put, $"/api/v1/access/roles/{staff.RoleId}", new { name = "Role changed", permissions = new[] { "appointments.read" } });
        Assert.Equal(HttpStatusCode.Forbidden, await Status(staff.Client));

        await Ok(h.Admin, HttpMethod.Put, $"/api/v1/access/roles/{staff.RoleId}", new { name = "Role changed", permissions = new[] { "patients.read" } });
        Assert.Equal(HttpStatusCode.OK, await Status(staff.Client));
    }

    [Fact]
    public async Task Taking_the_role_away_from_a_user_takes_effect_on_the_next_request()
    {
        var h = await _env.CreateHospitalAsync("Unassign");
        var staff = await NewStaffAsync(h, "patients.read");
        Assert.Equal(HttpStatusCode.OK, await Status(staff.Client));
        Assert.Equal(HttpStatusCode.OK, await Status(staff.Client));

        await Ok(h.Admin, HttpMethod.Put, $"/api/v1/access/users/{staff.UserId}/roles", new { roleIds = Array.Empty<Guid>() });
        Assert.Equal(HttpStatusCode.Forbidden, await Status(staff.Client));
    }

    [Fact]
    public async Task Deleting_a_role_takes_effect_on_the_next_request()
    {
        var h = await _env.CreateHospitalAsync("DelRole");
        var staff = await NewStaffAsync(h, "patients.read");
        Assert.Equal(HttpStatusCode.OK, await Status(staff.Client));
        Assert.Equal(HttpStatusCode.OK, await Status(staff.Client));

        await Ok(h.Admin, HttpMethod.Put, $"/api/v1/access/users/{staff.UserId}/roles", new { roleIds = Array.Empty<Guid>() });
        var (status, _) = await h.Admin.SendAsync(HttpMethod.Delete, $"/api/v1/access/roles/{staff.RoleId}");
        Assert.True((int)status is >= 200 and < 300);
        Assert.Equal(HttpStatusCode.Forbidden, await Status(staff.Client));
    }

    [Fact]
    public async Task Deactivating_a_staff_member_ends_their_session_on_the_next_request()
    {
        var h = await _env.CreateHospitalAsync("Deact");
        var staff = await NewStaffAsync(h, "patients.read");
        Assert.Equal(HttpStatusCode.OK, await Status(staff.Client));
        Assert.Equal(HttpStatusCode.OK, await Status(staff.Client));

        await Ok(h.Admin, HttpMethod.Put, $"/api/v1/employees/{staff.EmployeeId}/toggle-status");
        Assert.Equal(HttpStatusCode.Unauthorized, await Status(staff.Client));
    }

    [Fact]
    public async Task Resetting_a_staff_password_ends_their_session_on_the_next_request()
    {
        var h = await _env.CreateHospitalAsync("Reset");
        var staff = await NewStaffAsync(h, "patients.read");
        Assert.Equal(HttpStatusCode.OK, await Status(staff.Client));
        Assert.Equal(HttpStatusCode.OK, await Status(staff.Client));

        await Ok(h.Admin, HttpMethod.Post, $"/api/v1/access/users/{staff.UserId}/reset-password");
        Assert.Equal(HttpStatusCode.Unauthorized, await Status(staff.Client));
    }

    private sealed class FakeTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static AccessSnapshotCache CacheWith(int seconds) =>
        new(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Access:SnapshotCacheSeconds"] = seconds.ToString() }).Build());

    private AppDbContext NewContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_env.ConnectionString).Options, new NoUser());

    private async Task<(string? Stamp, string? Hospital)> TokenFactsAsync(Guid userId)
    {
        await using var db = NewContext();
        var u = await db.Users.IgnoreQueryFilters().AsNoTracking().Where(x => x.Id == userId).Select(x => new { x.SecurityStamp, x.HospitalId }).SingleAsync();
        return (u.SecurityStamp, u.HospitalId?.ToString());
    }

    private async Task<AccessLoadResult> LoadAsync(AccessSnapshotCache cache, TimeProvider clock, Guid userId)
    {
        var (stamp, hospital) = await TokenFactsAsync(userId);
        await using var db = NewContext();
        return await new AccessSnapshotLoader(db, clock, cache).LoadAsync(userId, stamp, hospital);
    }

    private static string Describe(AccessSnapshot s) => JsonSerializer.Serialize(new
    {
        s.UserId, s.Username, s.IsPlatformAdmin, s.MustChangePassword, s.HospitalId, s.HospitalName, s.Department,
        s.Subscription, Permissions = s.Permissions.OrderBy(p => p).ToArray(), s.RoleNames,
        Menu = s.NavigationMenu.Select(m => m.Key).ToArray(),
    });

    [Fact]
    public async Task Cached_and_uncached_loading_give_the_same_snapshot_for_hospital_staff_hospital_admin_and_platform_admin()
    {
        var h = await _env.CreateHospitalAsync("Diff");
        var staff = await NewStaffAsync(h, "patients.read", "appointments.read");
        var platformId = (await TokenFactsAsync(await PlatformAdminIdAsync())).Stamp is not null ? await PlatformAdminIdAsync() : Guid.Empty;
        var cached = CacheWith(60);
        var off = CacheWith(0);
        Assert.True(cached.Enabled);
        Assert.False(off.Enabled);

        foreach (var userId in new[] { staff.UserId, h.AdminUserId, platformId })
        {
            var expected = await LoadAsync(off, TimeProvider.System, userId);
            Assert.True(expected.Succeeded, expected.FailureReason);
            for (var i = 0; i < 3; i++)
            {
                var actual = await LoadAsync(cached, TimeProvider.System, userId);
                Assert.True(actual.Succeeded, actual.FailureReason);
                Assert.Equal(Describe(expected.Snapshot!), Describe(actual.Snapshot!));
            }
        }

        var platform = (await LoadAsync(cached, TimeProvider.System, platformId)).Snapshot!;
        Assert.True(platform.IsPlatformAdmin);
        Assert.Null(platform.HospitalId);
        Assert.False(platform.Has("patients.read"));
        var staffSnapshot = (await LoadAsync(cached, TimeProvider.System, staff.UserId)).Snapshot!;
        Assert.True(staffSnapshot.Has("patients.read"));
        Assert.False(staffSnapshot.Has("roles.manage"));
        Assert.Equal(h.HospitalId, staffSnapshot.HospitalId);
    }

    private async Task<Guid> PlatformAdminIdAsync()
    {
        await using var db = NewContext();
        return await db.Users.IgnoreQueryFilters().AsNoTracking().Where(u => u.IsPlatformAdmin && !u.IsDeleted).Select(u => u.Id).FirstAsync();
    }

    [Fact]
    public async Task Subscription_expiry_is_judged_by_the_clock_on_every_load_even_when_roles_come_from_the_cache()
    {
        var h = await _env.CreateHospitalAsync("Expiry");
        var cache = CacheWith(60);
        var clock = new FakeTime(DateTimeOffset.UtcNow);

        var live = (await LoadAsync(cache, clock, h.AdminUserId)).Snapshot!;
        Assert.False(live.SubscriptionExpired);
        var end = live.Subscription!.GracePeriodEndUtc ?? live.Subscription.EndDateUtc!.Value;

        clock.Now = new DateTimeOffset(DateTime.SpecifyKind(end, DateTimeKind.Utc)).AddSeconds(-1);
        Assert.False((await LoadAsync(cache, clock, h.AdminUserId)).Snapshot!.SubscriptionExpired);
        clock.Now = clock.Now.AddSeconds(2);
        var after = (await LoadAsync(cache, clock, h.AdminUserId)).Snapshot!;
        Assert.True(after.SubscriptionExpired);
        Assert.True(after.Permissions.Count > 0);
    }

    [Fact]
    public async Task Invalidation_makes_the_next_load_read_the_database_and_other_hospitals_keep_their_entries()
    {
        var h = await _env.CreateHospitalAsync("Inval");
        var staff = await NewStaffAsync(h, "patients.read");
        var other = await _env.CreateHospitalAsync("InvalOther");
        var cache = CacheWith(60);

        var before = (await LoadAsync(cache, TimeProvider.System, staff.UserId)).Snapshot!;
        await LoadAsync(cache, TimeProvider.System, other.AdminUserId);
        var keyOther = cache.KeyFor(other.AdminUserId, other.HospitalId);
        var keyThis = cache.KeyFor(staff.UserId, h.HospitalId);
        Assert.True(cache.TryGet(keyThis, out _));

        await using (var db = NewContext())
            await db.Database.ExecuteSqlRawAsync("UPDATE \"Employees\" SET \"Department\" = 'Changed' WHERE \"UserId\" = {0}", staff.UserId);
        Assert.Equal(before.Department, (await LoadAsync(cache, TimeProvider.System, staff.UserId)).Snapshot!.Department);

        cache.Invalidate(h.HospitalId);
        Assert.False(cache.TryGet(cache.KeyFor(staff.UserId, h.HospitalId), out _));
        Assert.True(cache.TryGet(keyOther, out _));
        Assert.Equal("Changed", (await LoadAsync(cache, TimeProvider.System, staff.UserId)).Snapshot!.Department);

        cache.Invalidate(null);
        Assert.False(cache.TryGet(cache.KeyFor(other.AdminUserId, other.HospitalId), out _));
    }

    [Fact]
    public async Task Revocation_checks_are_never_served_from_the_cache()
    {
        var h = await _env.CreateHospitalAsync("Never");
        var cache = CacheWith(60);
        var (stamp, hospital) = await TokenFactsAsync(h.AdminUserId);
        Assert.True((await LoadAsync(cache, TimeProvider.System, h.AdminUserId)).Succeeded);

        async Task<AccessLoadResult> With(string? s, string? hid)
        {
            await using var db = NewContext();
            return await new AccessSnapshotLoader(db, TimeProvider.System, cache).LoadAsync(h.AdminUserId, s, hid);
        }
        Assert.Equal("Session has been revoked.", (await With("old-stamp", hospital)).FailureReason);
        Assert.Equal("Session has been revoked.", (await With(null, hospital)).FailureReason);
        Assert.Equal("Session hospital no longer matches the account.", (await With(stamp, Guid.NewGuid().ToString())).FailureReason);
        Assert.Equal("Session hospital no longer matches the account.", (await With(stamp, null)).FailureReason);

        await using (var db = NewContext())
            await db.Database.ExecuteSqlRawAsync("UPDATE \"Users\" SET \"IsActive\" = false WHERE \"Id\" = {0}", h.AdminUserId);
        Assert.Equal("Account is not active.", (await With(stamp, hospital)).FailureReason);
        await using (var db = NewContext())
            await db.Database.ExecuteSqlRawAsync("UPDATE \"Users\" SET \"IsActive\" = true WHERE \"Id\" = {0}", h.AdminUserId);

        await using (var db = NewContext())
            await db.Database.ExecuteSqlRawAsync("UPDATE \"Hospitals\" SET \"IsActive\" = false WHERE \"Id\" = {0}", h.HospitalId);
        Assert.Equal("Hospital account is suspended.", (await With(stamp, hospital)).FailureReason);
    }

    [Fact]
    public async Task Many_simultaneous_first_requests_all_succeed()
    {
        var h = await _env.CreateHospitalAsync("Stampede");
        var staff = await NewStaffAsync(h, "patients.read");
        var cache = CacheWith(60);
        var results = await Task.WhenAll(Enumerable.Range(0, 24).Select(_ => LoadAsync(cache, TimeProvider.System, staff.UserId)));
        Assert.All(results, r => Assert.True(r.Succeeded));
        Assert.Single(results.Select(r => Describe(r.Snapshot!)).Distinct());
    }

    private sealed class CommandCounter : DbCommandInterceptor
    {
        public int Count;
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Count);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    private async Task<int> CountQueriesAsync(AccessSnapshotCache cache, Guid userId)
    {
        var (stamp, hospital) = await TokenFactsAsync(userId);
        var counter = new CommandCounter();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_env.ConnectionString).AddInterceptors(counter).Options, new NoUser());
        Assert.True((await new AccessSnapshotLoader(db, TimeProvider.System, cache).LoadAsync(userId, stamp, hospital)).Succeeded);
        return counter.Count;
    }

    [Fact]
    public async Task A_warm_cache_cuts_the_database_queries_of_one_access_check()
    {
        var h = await _env.CreateHospitalAsync("Count");
        var uncached = await CountQueriesAsync(CacheWith(0), h.AdminUserId);
        var cache = CacheWith(60);
        var cold = await CountQueriesAsync(cache, h.AdminUserId);
        var warm = await CountQueriesAsync(cache, h.AdminUserId);
        Console.WriteLine($"access check queries: cache off={uncached}, cold={cold}, warm={warm}");
        Assert.Equal(uncached, cold);
        Assert.True(warm < uncached, $"warm={warm}, uncached={uncached}");
        Assert.Equal(2, warm);
    }
}
