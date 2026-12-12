using HMS.Application.Common.Interfaces;
using HMS.Application.Security;
using HMS.Application.Services;
using HMS.Domain.Entities;
using HMS.Infrastructure.Persistence;
using HMS.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Xunit;

namespace HMS.Tests;

[Collection("api")]
public sealed class NotificationCompactionTests
{
    private readonly TestEnvironment _env;
    public NotificationCompactionTests(TestEnvironment env) => _env = env;

    private sealed class FakeUser(Guid? hospitalId, Guid userId) : ICurrentUserService
    {
        public HashSet<string> Permissions { get; set; } = new() { HMS.Application.Security.Permissions.NotificationsAll };
        public Guid? UserId => userId; public string? Username => "compaction-test"; public Guid? HospitalId => hospitalId; public bool IsPlatformAdmin => false;
        public bool Has(string permission) => Permissions.Contains(permission); public string? IpAddress => null;
    }

    private AppDbContext Db(ICurrentUserService user) => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_env.ConnectionString).Options, user);

    private async Task<NpgsqlConnection> OpenAsync()
    {
        var conn = new NpgsqlConnection(_env.ConnectionString);
        await conn.OpenAsync();
        await using var replica = new NpgsqlCommand("SET session_replication_role = replica", conn);
        await replica.ExecuteNonQueryAsync();
        return conn;
    }

    private static async Task<Guid> InsertAsync(NpgsqlConnection conn, Guid hospital, string key, string title, DateTime created)
    {
        var id = Guid.NewGuid();
        await using var cmd = new NpgsqlCommand(@"INSERT INTO ""Notifications"" (""Id"",""HospitalId"",""MenuKey"",""Module"",""Title"",""Message"",""CreatedAtUtc"") VALUES (@id,@h,@k,@m,@t,'msg',@c)", conn);
        cmd.Parameters.AddWithValue("id", id); cmd.Parameters.AddWithValue("h", hospital); cmd.Parameters.AddWithValue("k", key);
        cmd.Parameters.AddWithValue("m", "Mod-" + key); cmd.Parameters.AddWithValue("t", title); cmd.Parameters.AddWithValue("c", created);
        await cmd.ExecuteNonQueryAsync();
        return id;
    }

    private async Task<long> CountAsync(string sql, params (string, object)[] args)
    {
        await using var conn = new NpgsqlConnection(_env.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        foreach (var (n, v) in args) cmd.Parameters.AddWithValue(n, v);
        return Convert.ToInt64(await cmd.ExecuteScalarAsync());
    }

    private async Task<NotificationCompactionResult> Compact(FakeUser u, int limit)
    {
        await using var db = Db(u);
        return await new NotificationCompactor(db).CompactInScope(NotificationScope.For(db.Notifications.AsNoTracking(), false, u.HospitalId, u.Has), u.UserId!.Value, limit);
    }

    private async Task<(int Unread, string Shape)> State(FakeUser u)
    {
        await using var db = Db(u);
        var list = await new NotificationsService(db, u).List(false, null, 200);
        return (list.UnreadCount, string.Join("|", list.Items.OrderBy(i => i.Title).Select(i => $"{i.Title}:{(i.Read ? 'R' : 'U')}")));
    }

    private async Task MarkRead(FakeUser u, IEnumerable<Guid> ids)
    {
        await using var db = Db(u);
        await new NotificationsService(db, u).MarkRead(new MarkNotificationsReadRequest { Ids = ids.ToList() });
    }

    private async Task<int> Press(FakeUser u)
    {
        await using var db = Db(u);
        return await new NotificationsService(db, u).MarkRead(new MarkNotificationsReadRequest { All = true });
    }

    [Theory]
    [InlineData(1)] [InlineData(5)] [InlineData(29)] [InlineData(30)] [InlineData(31)] [InlineData(5000)]
    public async Task A_user_with_more_unread_than_the_limit_keeps_every_unread_notification_unread(int limit)
    {
        var h = Guid.NewGuid(); var u = new FakeUser(h, Guid.NewGuid());
        await using var conn = await OpenAsync();
        var ids = new List<Guid>();
        for (var i = 0; i < 60; i++) ids.Add(await InsertAsync(conn, h, "directory", $"n{i:D2}", DateTime.UtcNow.AddHours(-3).AddSeconds(i)));
        await MarkRead(u, ids.Where((_, i) => i % 2 == 1));
        var before = await State(u);
        Assert.Equal(30, before.Unread);
        var reads = await CountAsync(@"SELECT count(*) FROM ""NotificationReads"" WHERE ""UserId"" = @u", ("u", u.UserId!.Value));

        var r = await Compact(u, limit);
        Assert.Equal(limit >= 30 ? "Advanced" : "OverLimit", r.Outcome);
        Assert.Equal(limit >= 30 ? 30 : 0, r.ExceptionsTotal);
        Assert.Equal(r.ExceptionsTotal, await CountAsync(@"SELECT count(*) FROM ""NotificationUnreadExceptions"" WHERE ""UserId"" = @u", ("u", u.UserId!.Value)));
        var after = await State(u);
        Assert.Equal(before, after);
        Assert.Equal(reads, await CountAsync(@"SELECT count(*) FROM ""NotificationReads"" WHERE ""UserId"" = @u", ("u", u.UserId!.Value)));

        await MarkRead(u, new[] { ids[0], ids[58] });
        Assert.Equal(28, (await State(u)).Unread);
        Assert.Equal(28, await Press(u));
        Assert.Equal(0, (await State(u)).Unread);
        Assert.Equal(0, await CountAsync(@"SELECT count(*) FROM ""NotificationUnreadExceptions"" WHERE ""UserId"" = @u", ("u", u.UserId!.Value)));
    }

    [Fact]
    public async Task Limit_zero_does_nothing_and_a_full_user_only_advances_over_what_they_have_read()
    {
        var h = Guid.NewGuid(); var u = new FakeUser(h, Guid.NewGuid());
        await using var conn = await OpenAsync();
        var ids = new List<Guid>();
        for (var i = 0; i < 20; i++) ids.Add(await InsertAsync(conn, h, "directory", $"z{i:D2}", DateTime.UtcNow.AddHours(-3).AddSeconds(i)));
        await MarkRead(u, ids.Take(8));
        Assert.Equal("Disabled", (await Compact(u, 0)).Outcome);
        Assert.Equal(0, await CountAsync(@"SELECT count(*) FROM ""NotificationReadMarks"" WHERE ""UserId"" = @u", ("u", u.UserId!.Value)));
        var before = await State(u);
        var r = await Compact(u, 5);
        Assert.Equal("OverLimit", r.Outcome);
        Assert.Equal(0, await CountAsync(@"SELECT count(*) FROM ""NotificationReadMarks"" WHERE ""UserId"" = @u", ("u", u.UserId!.Value)));
        Assert.Equal(0, await CountAsync(@"SELECT count(*) FROM ""NotificationUnreadExceptions"" WHERE ""UserId"" = @u", ("u", u.UserId!.Value)));
        Assert.Equal(before, await State(u));
        r = await Compact(u, 12);
        Assert.Equal(12, r.ExceptionsTotal);
        Assert.Equal(before, await State(u));
        await MarkRead(u, ids.Skip(8).Take(4));
        await InsertAsync(conn, h, "directory", "extra", DateTime.UtcNow.AddSeconds(-1));
        Assert.Equal(9, (await State(u)).Unread);
        r = await Compact(u, 9);
        Assert.Equal(9, r.ExceptionsTotal);
        Assert.Equal(9, (await State(u)).Unread);
    }

    [Fact]
    public async Task Compaction_is_idempotent_deletes_nothing_and_writes_nothing_the_second_time()
    {
        var h = Guid.NewGuid(); var u = new FakeUser(h, Guid.NewGuid());
        await using var conn = await OpenAsync();
        for (var i = 0; i < 40; i++) await InsertAsync(conn, h, "directory", $"i{i:D2}", DateTime.UtcNow.AddHours(-3).AddSeconds(i));
        var notifications = await CountAsync(@"SELECT count(*) FROM ""Notifications"" WHERE ""HospitalId"" = @h", ("h", h));
        Assert.Equal("Advanced", (await Compact(u, 100)).Outcome);
        var state = await CountAsync(@"SELECT xmin::text::bigint FROM ""NotificationReadMarks"" WHERE ""UserId"" = @u AND ""MenuKey"" = '*'", ("u", u.UserId!.Value));
        for (var i = 0; i < 3; i++)
        {
            var again = await Compact(u, 100);
            Assert.Equal("NothingToDo", again.Outcome);
            Assert.Equal(0, again.ExceptionsAdded);
            Assert.Equal(40, again.ExceptionsTotal);
        }
        Assert.Equal(state, await CountAsync(@"SELECT xmin::text::bigint FROM ""NotificationReadMarks"" WHERE ""UserId"" = @u AND ""MenuKey"" = '*'", ("u", u.UserId!.Value)));
        Assert.Equal(notifications, await CountAsync(@"SELECT count(*) FROM ""Notifications"" WHERE ""HospitalId"" = @h", ("h", h)));
        Assert.Equal(40, (await State(u)).Unread);
    }

    [Fact]
    public async Task Notifications_created_after_compaction_are_unread_and_a_later_compaction_adds_them_as_exceptions_without_changing_the_count()
    {
        var h = Guid.NewGuid(); var u = new FakeUser(h, Guid.NewGuid());
        await using var conn = await OpenAsync();
        for (var i = 0; i < 10; i++) await InsertAsync(conn, h, "directory", $"a{i}", DateTime.UtcNow.AddHours(-3).AddSeconds(i));
        await Compact(u, 100);
        for (var i = 0; i < 5; i++) await InsertAsync(conn, h, "directory", $"b{i}", DateTime.UtcNow.AddSeconds(-5 + i));
        Assert.Equal(15, (await State(u)).Unread);
        var r = await Compact(u, 100);
        Assert.Equal(15, r.ExceptionsTotal);
        Assert.Equal(15, (await State(u)).Unread);
    }

    [Fact]
    public async Task Mark_all_with_exceptions_reports_the_same_number_the_row_per_notification_code_would_and_clears_them()
    {
        var h = Guid.NewGuid(); var u = new FakeUser(h, Guid.NewGuid());
        await using var conn = await OpenAsync();
        var ids = new List<Guid>();
        for (var i = 0; i < 25; i++) ids.Add(await InsertAsync(conn, h, "directory", $"m{i:D2}", DateTime.UtcNow.AddHours(-2).AddSeconds(i)));
        await MarkRead(u, ids.Take(5));
        await Compact(u, 100);
        await InsertAsync(conn, h, "directory", "fresh", DateTime.UtcNow.AddSeconds(-1));
        Assert.Equal(21, await Press(u));
        Assert.Equal(0, (await State(u)).Unread);
        Assert.Equal(0, await CountAsync(@"SELECT count(*) FROM ""NotificationUnreadExceptions"" WHERE ""UserId"" = @u", ("u", u.UserId!.Value)));
        Assert.Equal(0, await Press(u));
    }

    [Fact]
    public async Task A_role_that_gains_a_screen_after_compaction_sees_that_screens_old_notifications_as_unread()
    {
        var h = Guid.NewGuid(); var u = new FakeUser(h, Guid.NewGuid()) { Permissions = new HashSet<string> { HMS.Application.Security.Permissions.PatientsRead } };
        await using var conn = await OpenAsync();
        for (var i = 0; i < 6; i++) await InsertAsync(conn, h, "directory", $"d{i}", DateTime.UtcNow.AddHours(-2).AddSeconds(i));
        for (var i = 0; i < 4; i++) await InsertAsync(conn, h, "appointments", $"p{i}", DateTime.UtcNow.AddHours(-2).AddSeconds(10 + i));
        await Compact(u, 100);
        Assert.Equal(6, (await State(u)).Unread);
        u.Permissions.Add(HMS.Application.Security.Permissions.AppointmentsRead);
        Assert.Equal(10, (await State(u)).Unread);
        u.Permissions.Remove(HMS.Application.Security.Permissions.PatientsRead);
        Assert.Equal(4, (await State(u)).Unread);
        u.Permissions.Add(HMS.Application.Security.Permissions.PatientsRead);
        Assert.Equal(10, (await State(u)).Unread);
    }

    [Fact]
    public async Task Compaction_for_one_hospital_never_touches_another_hospital_or_another_user()
    {
        Guid hA = Guid.NewGuid(), hB = Guid.NewGuid();
        var a = new FakeUser(hA, Guid.NewGuid()); var a2 = new FakeUser(hA, Guid.NewGuid()); var b = new FakeUser(hB, Guid.NewGuid());
        await using var conn = await OpenAsync();
        for (var i = 0; i < 12; i++) { await InsertAsync(conn, hA, "directory", $"A{i}", DateTime.UtcNow.AddHours(-2).AddSeconds(i)); await InsertAsync(conn, hB, "directory", $"B{i}", DateTime.UtcNow.AddHours(-2).AddSeconds(i)); }
        Assert.Equal("Advanced", (await Compact(a, 100)).Outcome);
        Assert.Equal(12, (await State(a)).Unread);
        Assert.Equal(12, (await State(a2)).Unread);
        Assert.Equal(12, (await State(b)).Unread);
        Assert.Equal(0, await CountAsync(@"SELECT count(*) FROM ""NotificationReadMarks"" WHERE ""UserId"" = ANY(@u)", ("u", new[] { b.UserId!.Value, a2.UserId!.Value })));
        Assert.Equal(0, await CountAsync(@"SELECT count(*) FROM ""NotificationUnreadExceptions"" e JOIN ""Notifications"" n ON n.""Id"" = e.""NotificationId"" WHERE e.""UserId"" = @u AND n.""HospitalId"" <> @h", ("u", a.UserId!.Value), ("h", hA)));
        Assert.Equal(0, await CountAsync(@"SELECT count(*) FROM ""NotificationUnreadExceptions"" WHERE ""UserId"" = @u AND ""HospitalId"" <> @h", ("u", a.UserId!.Value), ("h", hA)));
        Assert.Equal(12, await CountAsync(@"SELECT count(*) FROM ""NotificationUnreadExceptions"" WHERE ""UserId"" = @u AND ""HospitalId"" = @h", ("u", a.UserId!.Value), ("h", hA)));
        await Press(a);
        Assert.Equal(12, (await State(b)).Unread);
    }

    [Fact]
    public async Task Compaction_running_with_creation_reading_and_other_compactions_at_once_never_changes_what_is_unread()
    {
        var h = Guid.NewGuid(); var u = new FakeUser(h, Guid.NewGuid());
        var created = new System.Collections.Concurrent.ConcurrentDictionary<string, Guid>();
        var picked = new System.Collections.Concurrent.ConcurrentBag<string>();
        await using (var seed = await OpenAsync())
            for (var i = 0; i < 30; i++) created["s" + i] = await InsertAsync(seed, h, "directory", "s" + i, DateTime.UtcNow.AddHours(-2).AddSeconds(i));
        var stop = false;
        var producer = Task.Run(async () =>
        {
            await using var c = await OpenAsync();
            for (var i = 0; i < 120 && !Volatile.Read(ref stop); i++) { created["p" + i] = await InsertAsync(c, h, "directory", "p" + i, DateTime.UtcNow.AddSeconds(-1)); await Task.Delay(2); }
        });
        var compactors = Enumerable.Range(0, 3).Select(k => Task.Run(async () =>
        {
            for (var i = 0; i < 25; i++) { await Compact(u, new[] { 3, 10, 5000 }[(i + k) % 3]); await Task.Delay(3); }
        })).ToArray();
        var reader = Task.Run(async () =>
        {
            var rnd = new Random(7);
            for (var i = 0; i < 25; i++)
            {
                var choose = created.ToArray().OrderBy(_ => rnd.Next()).Take(3).ToList();
                await MarkRead(u, choose.Select(c => c.Value));
                foreach (var c in choose) picked.Add(c.Key);
                await Task.Delay(3);
            }
        });
        await Task.WhenAll(compactors.Append(reader));
        Volatile.Write(ref stop, true); await producer;
        await Compact(u, 5000);
        var expected = created.Keys.Except(picked).OrderBy(x => x).ToList();
        await using var db = Db(u);
        var list = await new NotificationsService(db, u).List(true, null, 200);
        Assert.Equal(expected.Count, list.UnreadCount);
        Assert.Equal(expected, list.Items.Select(i => i.Title).OrderBy(x => x).ToList());
        await Compact(u, 1);
        Assert.Equal(expected.Count, (await State(u)).Unread);
    }

    [Fact]
    public async Task Compaction_racing_with_Mark_all_never_marks_a_notification_read_that_arrived_after_the_press_and_never_leaves_one_unread_that_was_there()
    {
        var h = Guid.NewGuid(); var u = new FakeUser(h, Guid.NewGuid());
        await using var conn = await OpenAsync();
        for (var round = 0; round < 8; round++)
        {
            for (var i = 0; i < 20; i++) await InsertAsync(conn, h, "directory", $"r{round}-{i}", DateTime.UtcNow.AddMinutes(-30).AddSeconds(i));
            var gate = new TaskCompletionSource();
            var press = Task.Run(async () => { await gate.Task; await Press(u); });
            var c1 = Task.Run(async () => { await gate.Task; await Compact(u, 7); });
            var c2 = Task.Run(async () => { await gate.Task; await Compact(u, 5000); });
            gate.SetResult();
            await Task.WhenAll(press, c1, c2);
            Assert.Equal(0, (await State(u)).Unread);
            await InsertAsync(conn, h, "directory", $"after{round}", DateTime.UtcNow.AddSeconds(-1));
            Assert.Equal(1, (await State(u)).Unread);
            await Compact(u, 5000);
            Assert.Equal(1, (await State(u)).Unread);
            await Press(u);
        }
    }

    [Fact]
    public async Task The_worker_reaches_every_user_over_successive_runs_oldest_first_and_unusable_users_do_not_block_it()
    {
        var h = Guid.NewGuid(); var h2 = Guid.NewGuid();
        var ids = Enumerable.Range(0, 130).Select(_ => Guid.NewGuid()).ToList();
        var inactiveHospitalUsers = Enumerable.Range(0, 60).Select(_ => Guid.NewGuid()).ToList();
        await using (var conn = await OpenAsync())
        {
            foreach (var (hid, active) in new[] { (h, true), (h2, false) })
            {
                await using var hc = new NpgsqlCommand(@"INSERT INTO ""Hospitals"" (""Id"",""Code"",""Name"",""ContactEmail"",""ContactPhone"",""AddressLine1"",""City"",""State"",""PostalCode"",""IsActive"",""CreatedAtUtc"",""UpdatedAtUtc"",""IsDeleted"") VALUES (@i,@c,'n','e@x.test','0','a','c','s','0',@a,now(),now(),false)", conn);
                hc.Parameters.AddWithValue("i", hid); hc.Parameters.AddWithValue("c", "W" + hid.ToString("N")[..10]); hc.Parameters.AddWithValue("a", active); await hc.ExecuteNonQueryAsync();
            }
            foreach (var (uid, hid) in ids.Select(x => (x, h)).Concat(inactiveHospitalUsers.Select(x => (x, h2))))
            {
                await using var uc = new NpgsqlCommand(@"INSERT INTO ""Users"" (""Id"",""HospitalId"",""Username"",""Email"",""PasswordHash"",""SecurityStamp"",""MustChangePassword"",""IsActive"",""CreatedAtUtc"",""UpdatedAtUtc"",""IsDeleted"",""IsPlatformAdmin"") VALUES (@i,@h,@n,@n,'x','x',false,true,now(),now(),false,false)", conn);
                uc.Parameters.AddWithValue("i", uid); uc.Parameters.AddWithValue("h", hid); uc.Parameters.AddWithValue("n", "w-" + uid.ToString("N")); await uc.ExecuteNonQueryAsync();
            }
        }
        var config = new Microsoft.Extensions.Configuration.ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Notifications:Compaction:MaxUsersPerRun"] = "50" }).Build();
        var options = NotificationCompactionOptions.From(config);
        Assert.False(options.Enabled);
        Assert.Equal(5000, NotificationCompactionOptions.From(new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build()).MaxExceptionsPerUser);
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        services.AddSingleton<ICurrentUserService, NoUser>();
        services.AddScoped(sp => new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_env.ConnectionString).Options, sp.GetRequiredService<ICurrentUserService>()));
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<NotificationCompactor>();
        var provider = services.BuildServiceProvider();
        var worker = new NotificationCompactionWorker(provider.GetRequiredService<Microsoft.Extensions.DependencyInjection.IServiceScopeFactory>(), config, Microsoft.Extensions.Logging.Abstractions.NullLogger<NotificationCompactionWorker>.Instance);
        async Task<HashSet<Guid>> Visited() => (await CountIds(ids)).ToHashSet();
        var seen = new List<int>();
        for (var run = 0; run < 3; run++) { await worker.RunOnce(options, CancellationToken.None); seen.Add((await Visited()).Count); }
        for (var run = 0; run < 40 && (await Visited()).Count < ids.Count; run++) await worker.RunOnce(options, CancellationToken.None);
        Assert.Equal(ids.Count, (await Visited()).Count);
        Assert.Empty(await CountIds(inactiveHospitalUsers));
        var before = await LastRuns(ids);
        for (var run = 0; run < 40; run++) await worker.RunOnce(options, CancellationToken.None);
        var after = await LastRuns(ids);
        Assert.All(ids, id => Assert.True(after[id] > before[id], "every user was visited again"));
    }

    private async Task<List<Guid>> CountIds(List<Guid> ids)
    {
        await using var conn = new NpgsqlConnection(_env.ConnectionString); await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(@"SELECT ""UserId"" FROM ""NotificationCompactionStates"" WHERE ""UserId"" = ANY(@ids)", conn);
        cmd.Parameters.AddWithValue("ids", ids.ToArray());
        var list = new List<Guid>(); await using var r = await cmd.ExecuteReaderAsync(); while (await r.ReadAsync()) list.Add(r.GetGuid(0)); return list;
    }

    private async Task<Dictionary<Guid, DateTime>> LastRuns(List<Guid> ids)
    {
        await using var conn = new NpgsqlConnection(_env.ConnectionString); await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(@"SELECT ""UserId"", ""LastRunUtc"" FROM ""NotificationCompactionStates"" WHERE ""UserId"" = ANY(@ids)", conn);
        cmd.Parameters.AddWithValue("ids", ids.ToArray());
        var d = new Dictionary<Guid, DateTime>(); await using var r = await cmd.ExecuteReaderAsync(); while (await r.ReadAsync()) d[r.GetGuid(0)] = r.GetDateTime(1); return d;
    }

    private sealed class CapturingLogger<T> : Microsoft.Extensions.Logging.ILogger<T>
    {
        public System.Collections.Concurrent.ConcurrentQueue<(Microsoft.Extensions.Logging.LogLevel Level, Dictionary<string, object?> Fields, string Message, Exception? Ex)> Entries { get; } = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel level) => true;
        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel level, Microsoft.Extensions.Logging.EventId id, TState state, Exception? ex, Func<TState, Exception?, string> formatter)
        {
            var fields = new Dictionary<string, object?>();
            if (state is IEnumerable<KeyValuePair<string, object?>> kv) foreach (var p in kv) fields[p.Key] = p.Value;
            Entries.Enqueue((level, fields, formatter(state, ex), ex));
        }
    }

    private sealed class FailingCompactor(IAppDbContext db, HashSet<Guid> failing) : NotificationCompactor(db)
    {
        public override Task<NotificationCompactionResult> CompactUser(Guid userId, int maxExceptions, CancellationToken ct = default) =>
            failing.Contains(userId) ? throw new InvalidOperationException("simulated failure") : base.CompactUser(userId, maxExceptions, ct);
    }

    private async Task<Guid> SeedHospitalUser(NpgsqlConnection conn, Guid hospital, bool admin, int unread, Guid? userId = null)
    {
        var uid = userId ?? Guid.NewGuid();
        await using (var uc = new NpgsqlCommand(@"INSERT INTO ""Users"" (""Id"",""HospitalId"",""Username"",""Email"",""PasswordHash"",""SecurityStamp"",""MustChangePassword"",""IsActive"",""CreatedAtUtc"",""UpdatedAtUtc"",""IsDeleted"",""IsPlatformAdmin"") VALUES (@i,@h,@n,@n,'x','x',false,true,now(),now(),false,false)", conn))
        { uc.Parameters.AddWithValue("i", uid); uc.Parameters.AddWithValue("h", hospital); uc.Parameters.AddWithValue("n", "s-" + uid.ToString("N")); await uc.ExecuteNonQueryAsync(); }
        if (admin)
        {
            var role = Guid.NewGuid();
            await using var rc = new NpgsqlCommand(@"
                INSERT INTO ""Permissions"" (""Id"",""Code"",""Module"",""Name"",""IsActive"") SELECT gen_random_uuid(),'notifications.all','Notifications','x',true WHERE NOT EXISTS (SELECT 1 FROM ""Permissions"" WHERE ""Code"" = 'notifications.all');
                INSERT INTO ""Roles"" (""Id"",""HospitalId"",""Name"",""NormalizedName"",""IsActive"",""IsSystem"",""CreatedAtUtc"",""UpdatedAtUtc"",""IsDeleted"") VALUES (@r,@h,@rn,@rn,true,false,now(),now(),false);
                INSERT INTO ""RolePermissions"" (""RoleId"",""PermissionId"",""HospitalId"",""GrantedAtUtc"") SELECT @r, ""Id"", @h, now() FROM ""Permissions"" WHERE ""Code"" = 'notifications.all';
                INSERT INTO ""UserRoles"" (""UserId"",""RoleId"",""HospitalId"",""AssignedAtUtc"") VALUES (@u,@r,@h,now());", conn);
            rc.Parameters.AddWithValue("r", role); rc.Parameters.AddWithValue("h", hospital); rc.Parameters.AddWithValue("rn", "r-" + role.ToString("N")); rc.Parameters.AddWithValue("u", uid);
            await rc.ExecuteNonQueryAsync();
        }
        return uid;
    }

    private (NotificationCompactionWorker Worker, CapturingLogger<NotificationCompactionWorker> Log, NotificationCompactionOptions Options) NewWorker(Guid hospital, int limit, HashSet<Guid>? failing = null)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["Notifications:Compaction:HospitalIds:0"] = hospital.ToString(), ["Notifications:Compaction:MaxExceptionsPerUser"] = limit.ToString(), ["Notifications:Compaction:MaxUsersPerRun"] = "100" }).Build();
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        services.AddSingleton<ICurrentUserService, NoUser>();
        services.AddScoped(sp => new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_env.ConnectionString).Options, sp.GetRequiredService<ICurrentUserService>()));
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<NotificationCompactor>(sp => new FailingCompactor(sp.GetRequiredService<IAppDbContext>(), failing ?? new HashSet<Guid>()));
        var log = new CapturingLogger<NotificationCompactionWorker>();
        return (new NotificationCompactionWorker(services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(), config, log), log, NotificationCompactionOptions.From(config));
    }

    private async Task<Guid> HospitalRow(NpgsqlConnection conn)
    {
        var h = Guid.NewGuid();
        await using var hc = new NpgsqlCommand(@"INSERT INTO ""Hospitals"" (""Id"",""Code"",""Name"",""ContactEmail"",""ContactPhone"",""AddressLine1"",""City"",""State"",""PostalCode"",""IsActive"",""CreatedAtUtc"",""UpdatedAtUtc"",""IsDeleted"") VALUES (@i,@c,'n','e@x.test','0','a','c','s','0',true,now(),now(),false)", conn);
        hc.Parameters.AddWithValue("i", h); hc.Parameters.AddWithValue("c", "L" + h.ToString("N")[..10]); await hc.ExecuteNonQueryAsync();
        return h;
    }

    [Fact]
    public async Task Each_run_writes_one_structured_summary_with_the_right_counters_and_only_for_the_configured_hospital()
    {
        await using var conn = await OpenAsync();
        var h = await HospitalRow(conn); var other = await HospitalRow(conn);
        var fits = await SeedHospitalUser(conn, h, true, 0);
        var over = await SeedHospitalUser(conn, h, true, 0);
        var failing = await SeedHospitalUser(conn, h, true, 0);
        var noRole = await SeedHospitalUser(conn, h, false, 0);
        var elsewhere = await SeedHospitalUser(conn, other, true, 0);
        for (var i = 0; i < 30; i++) await InsertAsync(conn, h, "directory", $"x{i}", DateTime.UtcNow.AddHours(-3).AddSeconds(i));
        await using (var rc = new NpgsqlCommand(@"INSERT INTO ""NotificationReads"" (""NotificationId"",""UserId"",""ReadAtUtc"") SELECT ""Id"", @u, now() FROM ""Notifications"" WHERE ""HospitalId"" = @h ORDER BY ""CreatedAtUtc"" LIMIT 22", conn))
        { rc.Parameters.AddWithValue("u", fits); rc.Parameters.AddWithValue("h", h); await rc.ExecuteNonQueryAsync(); }

        var (worker, log, options) = NewWorker(h, 15, new HashSet<Guid> { failing });
        var run1 = await worker.RunOnce(options, CancellationToken.None);
        Assert.Equal(4, run1.Examined);
        Assert.Equal(1, run1.Compacted);
        Assert.Equal(1, run1.OverLimit);
        Assert.Equal(1, run1.Skipped);
        Assert.Equal(1, run1.Failed);
        Assert.Equal(8, run1.ExceptionsInserted);
        Assert.Equal(0, run1.ExceptionsRemoved);
        Assert.Equal(new Dictionary<string, int> { ["InvalidOperationException"] = 1 }, run1.FailureTypes.ToDictionary(k => k.Key, k => k.Value));
        Assert.True(run1.CompletedUtc >= run1.StartedUtc && run1.DurationMs >= 0);
        Assert.Empty(await CountIds(new List<Guid> { elsewhere }));

        var summary = Assert.Single(log.Entries, e => e.Message.StartsWith("Notification compaction run completed"));
        Assert.Equal(Microsoft.Extensions.Logging.LogLevel.Warning, summary.Level);
        Assert.Equal(4, summary.Fields["Examined"]); Assert.Equal(1, summary.Fields["Compacted"]); Assert.Equal(1, summary.Fields["OverLimit"]);
        Assert.Equal(1, summary.Fields["Skipped"]); Assert.Equal(1, summary.Fields["Failed"]); Assert.Equal(8L, summary.Fields["ExceptionRowsInserted"]);
        Assert.Equal(15, summary.Fields["ExceptionLimit"]); Assert.Equal("InvalidOperationException:1", summary.Fields["FailureTypes"]);
        Assert.Single(log.Entries, e => e.Ex != null);

        var run2 = await worker.RunOnce(options, CancellationToken.None);
        Assert.Equal((4, 0, 1, 1, 1, 1, 0L), (run2.Examined, run2.Compacted, run2.AlreadyCompacted, run2.OverLimit, run2.Skipped, run2.Failed, run2.ExceptionsInserted));

        var anyException = (Guid)(await new NpgsqlCommand($@"SELECT ""NotificationId"" FROM ""NotificationUnreadExceptions"" WHERE ""UserId"" = '{fits}' LIMIT 1", conn).ExecuteScalarAsync())!;
        await using (var rc = new NpgsqlCommand(@"INSERT INTO ""NotificationReads"" (""NotificationId"",""UserId"",""ReadAtUtc"") VALUES (@n,@u,now())", conn))
        { rc.Parameters.AddWithValue("n", anyException); rc.Parameters.AddWithValue("u", fits); await rc.ExecuteNonQueryAsync(); }
        var run3 = await worker.RunOnce(options, CancellationToken.None);
        Assert.Equal(1, run3.ExceptionsRemoved);
        Assert.Equal(7L, await CountAsync(@"SELECT count(*) FROM ""NotificationUnreadExceptions"" WHERE ""UserId"" = @u", ("u", fits)));
    }

    [Fact]
    public async Task Many_failing_users_are_counted_in_the_summary_but_only_a_few_are_logged_individually_and_the_run_still_finishes()
    {
        await using var conn = await OpenAsync();
        var h = await HospitalRow(conn);
        var failing = new HashSet<Guid>();
        for (var i = 0; i < 8; i++) failing.Add(await SeedHospitalUser(conn, h, true, 0));
        var good = await SeedHospitalUser(conn, h, true, 0);
        await InsertAsync(conn, h, "directory", "g", DateTime.UtcNow.AddHours(-1));
        var (worker, log, options) = NewWorker(h, 100, failing);
        var run = await worker.RunOnce(options, CancellationToken.None);
        Assert.Equal((9, 1, 8), (run.Examined, run.Compacted, run.Failed));
        Assert.Equal(NotificationCompactionWorker.MaxDetailedFailuresPerRun, log.Entries.Count(e => e.Ex != null));
        Assert.Single(log.Entries, e => e.Message.StartsWith("Notification compaction run completed"));
        Assert.Equal(1, (await State(new FakeUser(h, good))).Unread);
    }

    [Fact]
    public async Task A_run_with_nothing_to_examine_still_logs_a_summary_and_an_empty_hospital_list_means_everyone()
    {
        await using var conn = await OpenAsync();
        var h = await HospitalRow(conn);
        var (worker, log, options) = NewWorker(h, 100);
        var run = await worker.RunOnce(options, CancellationToken.None);
        Assert.Equal((0, 0, 0), (run.Examined, run.Compacted, run.Failed));
        var entry = Assert.Single(log.Entries); Assert.Equal(Microsoft.Extensions.Logging.LogLevel.Information, entry.Level); Assert.Equal(0, entry.Fields["Examined"]);
        Assert.Empty(NotificationCompactionOptions.From(new ConfigurationBuilder().Build()).HospitalIds);
    }
}
