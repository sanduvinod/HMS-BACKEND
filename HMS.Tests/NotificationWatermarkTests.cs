using System.Data;
using System.Diagnostics;
using System.Net;
using System.Text.Json;
using HMS.Application.Common.Interfaces;
using HMS.Application.Security;
using HMS.Application.Services;
using HMS.Domain.Entities;
using HMS.Infrastructure.Persistence;
using HMS.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;

namespace HMS.Tests;

[Collection("api")]
public sealed class NotificationWatermarkTests
{
    private readonly TestEnvironment _env;
    public NotificationWatermarkTests(TestEnvironment env) => _env = env;

    private sealed class FakeUser(Guid? hospitalId, Guid userId, bool platform = false) : ICurrentUserService
    {
        public HashSet<string> Permissions { get; set; } = new();
        public Guid? UserId => userId;
        public string? Username => "notif-test";
        public Guid? HospitalId => hospitalId;
        public bool IsPlatformAdmin => platform;
        public bool Has(string permission) => Permissions.Contains(permission);
        public string? IpAddress => null;
    }

    private sealed class LegacyNotifications(AppDbContext db, ICurrentUserService user)
    {
        private (IQueryable<Notification> Query, List<string> Modules) Visible()
        {
            var q = db.Notifications.AsNoTracking();
            if (user.IsPlatformAdmin) return (q.Where(n => n.HospitalId == null), new List<string> { "Hospitals", "Subscriptions" });
            var hospitalId = user.HospitalId ?? Guid.Empty;
            q = q.Where(n => n.HospitalId == hospitalId);
            var allowed = NavigationCatalog.All.Where(m => !m.IsPlatformAdmin && (m.RequiredPermissions.Length == 0 || m.RequiredPermissions.Any(user.Has))).ToList();
            if (user.Has(HMS.Application.Security.Permissions.NotificationsAll))
                return (q, NavigationCatalog.All.Where(m => !m.IsPlatformAdmin && m.ShowInSidebar).Select(m => m.Label).Distinct().ToList());
            var keys = allowed.Select(m => m.Key).ToList();
            return (q.Where(n => keys.Contains(n.MenuKey)), allowed.Where(m => m.ShowInSidebar).Select(m => m.Label).Distinct().ToList());
        }

        public async Task<NotificationListDto> List(bool unreadOnly, string? module, int take)
        {
            var userId = user.UserId ?? Guid.Empty;
            var (q, modules) = Visible();
            var unreadCount = await q.CountAsync(n => !db.NotificationReads.Any(r => r.NotificationId == n.Id && r.UserId == userId));
            if (!string.IsNullOrWhiteSpace(module)) q = q.Where(n => n.Module == module);
            if (unreadOnly) q = q.Where(n => !db.NotificationReads.Any(r => r.NotificationId == n.Id && r.UserId == userId));
            var items = await q.OrderByDescending(n => n.CreatedAtUtc).Take(Math.Clamp(take, 1, 200))
                .Select(n => new NotificationItemDto
                {
                    Id = n.Id, Module = n.Module, MenuKey = n.MenuKey, Title = n.Title, Message = n.Message, Link = n.Link,
                    ActorName = n.ActorName, CreatedAtUtc = n.CreatedAtUtc,
                    Read = db.NotificationReads.Any(r => r.NotificationId == n.Id && r.UserId == userId),
                }).ToListAsync();
            return new NotificationListDto { Items = items, UnreadCount = unreadCount, Modules = modules };
        }

        public async Task<int> UnreadCount()
        {
            var userId = user.UserId ?? Guid.Empty;
            var (q, _) = Visible();
            return await q.CountAsync(n => !db.NotificationReads.Any(r => r.NotificationId == n.Id && r.UserId == userId));
        }

        public async Task<int> MarkRead(MarkNotificationsReadRequest request)
        {
            var userId = user.UserId ?? throw new InvalidOperationException("Not signed in.");
            var (q, _) = Visible();
            q = q.Where(n => !db.NotificationReads.Any(r => r.NotificationId == n.Id && r.UserId == userId));
            if (!request.All)
            {
                var ids = (request.Ids ?? new List<Guid>()).Distinct().ToList();
                if (ids.Count == 0) return 0;
                q = q.Where(n => ids.Contains(n.Id));
            }
            var toMark = await q.Select(n => n.Id).ToListAsync();
            var now = DateTime.UtcNow;
            db.NotificationReads.AddRange(toMark.Select(id => new NotificationRead { NotificationId = id, UserId = userId, ReadAtUtc = now }));
            await db.SaveChangesAsync();
            return toMark.Count;
        }
    }

    private AppDbContext Db(ICurrentUserService user) => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_env.ConnectionString).Options, user);

    private static readonly string[] Keys = NavigationCatalog.All.Where(m => !m.IsPlatformAdmin).Select(m => m.Key).Distinct().ToArray();
    private static readonly string[] AllPermissions = NavigationCatalog.All.Where(m => !m.IsPlatformAdmin).SelectMany(m => m.RequiredPermissions).Distinct().ToArray();

    private async Task<NpgsqlConnection> OpenAsync()
    {
        var conn = new NpgsqlConnection(_env.ConnectionString);
        await conn.OpenAsync();
        await using var replica = new NpgsqlCommand("SET session_replication_role = replica", conn);
        await replica.ExecuteNonQueryAsync();
        return conn;
    }

    private static async Task<Guid> InsertAsync(NpgsqlConnection conn, Guid? hospital, string key, string title, DateTime created, long? xid = null, NpgsqlTransaction? tx = null)
    {
        var id = Guid.NewGuid();
        var sql = xid.HasValue
            ? @"INSERT INTO ""Notifications"" (""Id"",""HospitalId"",""MenuKey"",""Module"",""Title"",""Message"",""CreatedAtUtc"",""CreatedXid"") VALUES (@id,@h,@k,@m,@t,'msg',@c,@x)"
            : @"INSERT INTO ""Notifications"" (""Id"",""HospitalId"",""MenuKey"",""Module"",""Title"",""Message"",""CreatedAtUtc"") VALUES (@id,@h,@k,@m,@t,'msg',@c)";
        await using var cmd = new NpgsqlCommand(sql, conn, tx);
        cmd.Parameters.AddWithValue("id", id);
        cmd.Parameters.Add(new NpgsqlParameter("h", NpgsqlTypes.NpgsqlDbType.Uuid) { Value = (object?)hospital ?? DBNull.Value });
        cmd.Parameters.AddWithValue("k", key); cmd.Parameters.AddWithValue("m", "Mod-" + key); cmd.Parameters.AddWithValue("t", title);
        cmd.Parameters.AddWithValue("c", created);
        if (xid.HasValue) cmd.Parameters.AddWithValue("x", xid.Value);
        await cmd.ExecuteNonQueryAsync();
        return id;
    }

    private async Task<object?> ScalarAsync(string sql, params (string, object)[] args)
    {
        await using var conn = new NpgsqlConnection(_env.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        foreach (var (n, v) in args) cmd.Parameters.AddWithValue(n, v);
        return await cmd.ExecuteScalarAsync();
    }

    private async Task<Guid> IdOfAsync(Guid hospital, string title) => (Guid)(await ScalarAsync(@"SELECT ""Id"" FROM ""Notifications"" WHERE ""HospitalId"" = @h AND ""Title"" = @t", ("h", hospital), ("t", title)))!;

    private static string Shape(NotificationListDto d) =>
        string.Join("|", d.Items.Select(i => $"{i.Title}:{i.Module}:{i.MenuKey}:{(i.Read ? 'R' : 'U')}")) + $"#{d.UnreadCount}#{string.Join(",", d.Modules)}";

    [Fact]
    public Task New_implementation_matches_the_previous_one_over_random_notifications_reads_roles_and_open_transactions() => RunEquivalence(1, 30, pressesAll: true);

    [Fact]
    public Task Compaction_never_changes_what_is_unread_for_a_user_who_never_presses_mark_all() => RunEquivalence(1000, 40, pressesAll: false);

    private async Task RunEquivalence(int firstSeed, int scenarios, bool pressesAll)
    {
        const int steps = 32;
        var checks = 0; var advanced = 0; var overLimit = 0; var exceptionsSeen = 0;
        for (var seed = firstSeed; seed < firstSeed + scenarios; seed++)
        {
            var rnd = new Random(seed);
            Guid hn = Guid.NewGuid(), hl = Guid.NewGuid(), user = Guid.NewGuid();
            var uN = new FakeUser(hn, user); var uL = new FakeUser(hl, user);
            void NewRole()
            {
                var p = AllPermissions.Where(_ => rnd.NextDouble() < 0.3).ToHashSet();
                if (rnd.NextDouble() < 0.2) p.Add(HMS.Application.Security.Permissions.NotificationsAll);
                uN.Permissions = p; uL.Permissions = new HashSet<string>(p);
            }
            NewRole();
            await using var conn = await OpenAsync();
            var held = new List<NpgsqlConnection>();
            var heldTx = new List<NpgsqlTransaction>();
            var titles = new List<string>(); var seq = 0;
            var baseTime = DateTime.UtcNow.AddHours(-2);

            async Task Create(bool inOpenTransaction)
            {
                var key = Keys[rnd.Next(Keys.Length)];
                var title = "n" + (++seq);
                var created = baseTime.AddSeconds(seq).AddTicks(seq) + (rnd.NextDouble() < 0.15 ? TimeSpan.FromHours(3) : TimeSpan.Zero);
                titles.Add(title);
                if (!inOpenTransaction)
                {
                    await InsertAsync(conn, hn, key, title, created); await InsertAsync(conn, hl, key, title, created);
                    return;
                }
                var c = await OpenAsync(); var tx = await c.BeginTransactionAsync();
                await InsertAsync(c, hn, key, title, created, tx: tx); await InsertAsync(c, hl, key, title, created, tx: tx);
                held.Add(c); heldTx.Add(tx);
            }

            async Task Compare(string what)
            {
                await using var dn = Db(uN); await using var dl = Db(uL);
                var n = new NotificationsService(dn, uN); var l = new LegacyNotifications(dl, uL);
                Assert.Equal(await l.UnreadCount(), await n.UnreadCount());
                var module = "Mod-" + Keys[rnd.Next(Keys.Length)];
                foreach (var (unreadOnly, mod) in new (bool, string?)[] { (false, null), (true, null), (false, module), (true, module) })
                    Assert.Equal(Shape(await l.List(unreadOnly, mod, 200)), Shape(await n.List(unreadOnly, mod, 200)));
                checks++;
                _ = what;
            }

            for (var step = 0; step < steps; step++)
            {
                var op = rnd.Next(100);
                string label;
                if (op < 30) { for (var i = rnd.Next(1, 5); i > 0; i--) await Create(false); label = "create"; }
                else if (op < 40) { await Create(true); label = "create in an open transaction"; }
                else if (op < 50 && held.Count > 0)
                {
                    var i = rnd.Next(held.Count); await heldTx[i].CommitAsync(); await held[i].DisposeAsync(); held.RemoveAt(i); heldTx.RemoveAt(i); label = "commit open transaction";
                }
                else if (op < 65 && titles.Count > 0)
                {
                    var pick = titles.OrderBy(_ => rnd.Next()).Take(rnd.Next(1, 4)).ToList();
                    var idsN = new List<Guid>(); var idsL = new List<Guid>();
                    foreach (var t in pick)
                    {
                        if (await ScalarAsync(@"SELECT 1 FROM ""Notifications"" WHERE ""HospitalId"" = @h AND ""Title"" = @t", ("h", hn), ("t", t)) == null) continue;
                        idsN.Add(await IdOfAsync(hn, t)); idsL.Add(await IdOfAsync(hl, t));
                    }
                    await using var dn = Db(uN); await using var dl = Db(uL);
                    Assert.Equal(await new LegacyNotifications(dl, uL).MarkRead(new MarkNotificationsReadRequest { Ids = idsL }),
                                 await new NotificationsService(dn, uN).MarkRead(new MarkNotificationsReadRequest { Ids = idsN }));
                    label = "mark some";
                }
                else if (op < 78 && pressesAll)
                {
                    await using var dn = Db(uN); await using var dl = Db(uL);
                    Assert.Equal(await new LegacyNotifications(dl, uL).MarkRead(new MarkNotificationsReadRequest { All = true }),
                                 await new NotificationsService(dn, uN).MarkRead(new MarkNotificationsReadRequest { All = true }));
                    label = "mark all";
                }
                else if (op < 90)
                {
                    var limit = new[] { 0, 1, 2, 5, 1000 }[rnd.Next(5)];
                    await using var dn = Db(uN);
                    var r = await new NotificationCompactor(dn).CompactInScope(NotificationScope.For(dn.Notifications.AsNoTracking(), false, hn, uN.Has), user, limit);
                    if (r.Outcome == "Advanced") advanced++;
                    if (r.Outcome == "OverLimit") overLimit++;
                    exceptionsSeen = Math.Max(exceptionsSeen, r.ExceptionsTotal);
                    label = $"compaction limit {limit}";
                    if (rnd.NextDouble() < 0.4) { await using var dn2 = Db(uN); await new NotificationCompactor(dn2).CompactInScope(NotificationScope.For(dn2.Notifications.AsNoTracking(), false, hn, uN.Has), user, limit); label += " twice"; }
                }
                else if (op < 96) { NewRole(); label = "role change"; }
                else label = "idle";
                await Compare($"seed {seed} step {step}: {label}");
            }
            for (var i = 0; i < held.Count; i++) { await heldTx[i].CommitAsync(); await held[i].DisposeAsync(); }
            await Compare($"seed {seed} final");
        }
        Assert.True(checks >= scenarios * steps);
        Assert.True(advanced > 0 && overLimit > 0 && exceptionsSeen > 0, $"advanced={advanced} overLimit={overLimit} maxExceptions={exceptionsSeen}");
    }

    [Fact]
    public async Task Mark_all_by_a_role_does_not_cover_screens_it_gains_later_and_keeps_screens_it_loses_read()
    {
        var h = Guid.NewGuid(); var user = Guid.NewGuid();
        var u = new FakeUser(h, user) { Permissions = new HashSet<string> { HMS.Application.Security.Permissions.PatientsRead } };
        await using var conn = await OpenAsync();
        var past = DateTime.UtcNow.AddHours(-1);
        await InsertAsync(conn, h, "directory", "dir-old", past);
        await InsertAsync(conn, h, "appointments", "appt-old", past.AddSeconds(1));
        await using (var db = Db(u)) Assert.Equal(1, await new NotificationsService(db, u).MarkRead(new MarkNotificationsReadRequest { All = true }));
        await using (var db = Db(u)) Assert.Equal(0, await new NotificationsService(db, u).UnreadCount());

        u.Permissions.Add(HMS.Application.Security.Permissions.AppointmentsRead);
        await using (var db = Db(u)) Assert.Equal(1, await new NotificationsService(db, u).UnreadCount());

        u.Permissions.Remove(HMS.Application.Security.Permissions.PatientsRead);
        await InsertAsync(conn, h, "directory", "dir-new", DateTime.UtcNow.AddSeconds(-1));
        await using (var db = Db(u)) Assert.Equal(1, await new NotificationsService(db, u).UnreadCount());
        u.Permissions.Add(HMS.Application.Security.Permissions.PatientsRead);
        await using (var db = Db(u))
        {
            var list = await new NotificationsService(db, u).List(false, null, 50);
            Assert.Equal(new[] { "dir-new:U", "appt-old:U", "dir-old:R" }.OrderBy(x => x), list.Items.Select(i => $"{i.Title}:{(i.Read ? 'R' : 'U')}").OrderBy(x => x));
        }

        u.Permissions.Add(HMS.Application.Security.Permissions.NotificationsAll);
        await using (var db = Db(u)) Assert.Equal(2, await new NotificationsService(db, u).MarkRead(new MarkNotificationsReadRequest { All = true }));
        await using (var db = Db(u)) Assert.Equal(0, await new NotificationsService(db, u).UnreadCount());
    }

    [Fact]
    public async Task A_notification_whose_transaction_is_still_open_when_Mark_all_runs_stays_unread_even_with_an_old_timestamp()
    {
        var h = Guid.NewGuid(); var user = Guid.NewGuid();
        var u = new FakeUser(h, user) { Permissions = new HashSet<string> { HMS.Application.Security.Permissions.NotificationsAll } };
        await using var conn = await OpenAsync();
        await InsertAsync(conn, h, "directory", "before", DateTime.UtcNow.AddHours(-3));
        await using var other = await OpenAsync();
        await using var tx = await other.BeginTransactionAsync();
        await InsertAsync(other, h, "directory", "held-open", DateTime.UtcNow.AddHours(-2), tx: tx);
        await using (var db = Db(u)) Assert.Equal(1, await new NotificationsService(db, u).MarkRead(new MarkNotificationsReadRequest { All = true }));
        await tx.CommitAsync();
        await using (var db = Db(u))
        {
            var list = await new NotificationsService(db, u).List(false, null, 50);
            Assert.Equal(1, list.UnreadCount);
            Assert.Equal(new[] { "before:R", "held-open:U" }, list.Items.Select(i => $"{i.Title}:{(i.Read ? 'R' : 'U')}").OrderBy(x => x));
        }
        await using (var db = Db(u)) Assert.Equal(1, await new NotificationsService(db, u).MarkRead(new MarkNotificationsReadRequest { All = true }));
        await using (var db = Db(u)) Assert.Equal(0, await new NotificationsService(db, u).UnreadCount());
    }

    [Fact]
    public async Task Mark_all_while_notifications_are_being_created_reads_exactly_what_was_committed_before_it_started()
    {
        var h = Guid.NewGuid(); var user = Guid.NewGuid();
        var u = new FakeUser(h, user) { Permissions = new HashSet<string> { HMS.Application.Security.Permissions.NotificationsAll } };
        var clock = Stopwatch.StartNew();
        var acks = new System.Collections.Concurrent.ConcurrentDictionary<string, long>();
        var stop = false;
        var producer = Task.Run(async () =>
        {
            await using var c = await OpenAsync();
            for (var i = 0; !Volatile.Read(ref stop); i++)
            {
                var title = "p" + i;
                await InsertAsync(c, h, Keys[i % Keys.Length], title, DateTime.UtcNow.AddMinutes(-(i % 7)), tx: null);
                acks[title] = clock.ElapsedMilliseconds;
                if (i % 5 == 0) await Task.Delay(1);
            }
        });
        await Task.Delay(100);
        for (var round = 0; round < 12; round++)
        {
            var t0 = clock.ElapsedMilliseconds;
            await using (var db = Db(u)) await new NotificationsService(db, u).MarkRead(new MarkNotificationsReadRequest { All = true });
            var committedBefore = acks.Where(k => k.Value < t0).Select(k => k.Key).ToHashSet();
            await using var db2 = Db(u);
            var unread = (await new NotificationsService(db2, u).List(true, null, 200)).Items.Select(i => i.Title).ToHashSet();
            Assert.Empty(committedBefore.Intersect(unread));
        }
        Volatile.Write(ref stop, true); await producer;
        await using (var db = Db(u)) await new NotificationsService(db, u).MarkRead(new MarkNotificationsReadRequest { All = true });
        await using (var db = Db(u)) Assert.Equal(0, await new NotificationsService(db, u).UnreadCount());
    }

    [Fact]
    public async Task Notifications_committed_after_the_Mark_all_snapshot_stay_unread()
    {
        var h = Guid.NewGuid(); var user = Guid.NewGuid();
        var u = new FakeUser(h, user) { Permissions = new HashSet<string> { HMS.Application.Security.Permissions.NotificationsAll } };
        await using var conn = await OpenAsync();
        await InsertAsync(conn, h, "directory", "a", DateTime.UtcNow.AddHours(-1));
        await using (var db = Db(u)) await new NotificationsService(db, u).MarkRead(new MarkNotificationsReadRequest { All = true });
        await InsertAsync(conn, h, "directory", "old-clock", DateTime.UtcNow.AddHours(-5));
        await InsertAsync(conn, h, "directory", "low-xid", DateTime.UtcNow.AddSeconds(5), xid: 1);
        await InsertAsync(conn, h, "directory", "zero-xid", DateTime.UtcNow.AddSeconds(5), xid: 0);
        await InsertAsync(conn, h, "directory", "high-xid-old-clock", DateTime.UtcNow.AddHours(-9), xid: long.MaxValue - 1);
        await using var dbx = Db(u);
        var list = await new NotificationsService(dbx, u).List(false, null, 50);
        Assert.Equal(new[] { "a:R", "high-xid-old-clock:U", "low-xid:U", "old-clock:U", "zero-xid:U" }.OrderBy(x => x), list.Items.Select(i => $"{i.Title}:{(i.Read ? 'R' : 'U')}").OrderBy(x => x));
    }

    [Fact]
    public async Task Concurrent_Mark_all_presses_by_one_user_all_succeed_and_the_marks_only_move_forward()
    {
        var h = Guid.NewGuid(); var user = Guid.NewGuid();
        var u = new FakeUser(h, user) { Permissions = new HashSet<string> { HMS.Application.Security.Permissions.NotificationsAll } };
        await using var conn = await OpenAsync();
        for (var i = 0; i < 300; i++) await InsertAsync(conn, h, Keys[i % Keys.Length], "c" + i, DateTime.UtcNow.AddMinutes(-i));
        var stop = false;
        var producer = Task.Run(async () =>
        {
            await using var c = await OpenAsync();
            for (var i = 0; !Volatile.Read(ref stop); i++) { await InsertAsync(c, h, "directory", "live" + i, DateTime.UtcNow.AddMinutes(-1)); await Task.Delay(1); }
        });
        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Task.Run(async () =>
        {
            var seen = new List<(long Xid, DateTime Utc)>();
            for (var k = 0; k < 6; k++)
            {
                await using var db = Db(u);
                await new NotificationsService(db, u).MarkRead(new MarkNotificationsReadRequest { All = true });
                await using var db2 = Db(u);
                var m = await db2.NotificationReadMarks.AsNoTracking().SingleAsync(x => x.UserId == user && x.MenuKey == "*");
                seen.Add((m.ReadUpToXid, m.ReadUpToUtc));
            }
            return seen;
        })));
        Volatile.Write(ref stop, true); await producer;
        Assert.All(results, seen => Assert.True(seen.Zip(seen.Skip(1), (a, b) => b.Xid >= a.Xid && b.Utc >= a.Utc).All(ok => ok), "marks never move backwards"));
        Assert.Equal(1L, await ScalarAsync(@"SELECT count(*) FROM ""NotificationReadMarks"" WHERE ""UserId"" = @u", ("u", user)));
        await using (var db = Db(u)) await new NotificationsService(db, u).MarkRead(new MarkNotificationsReadRequest { All = true });
        await using (var db = Db(u)) Assert.Equal(0, await new NotificationsService(db, u).UnreadCount());
    }

    [Fact]
    public async Task Mark_all_in_one_hospital_never_changes_what_another_hospital_sees()
    {
        var hA = Guid.NewGuid(); var hB = Guid.NewGuid(); var platformUser = Guid.NewGuid();
        var a = new FakeUser(hA, Guid.NewGuid()) { Permissions = new HashSet<string> { HMS.Application.Security.Permissions.NotificationsAll } };
        var b = new FakeUser(hB, Guid.NewGuid()) { Permissions = new HashSet<string> { HMS.Application.Security.Permissions.NotificationsAll } };
        var p = new FakeUser(null, platformUser, platform: true);
        await using var conn = await OpenAsync();
        for (var i = 0; i < 20; i++) { await InsertAsync(conn, hA, "directory", "A" + i, DateTime.UtcNow.AddMinutes(-i)); await InsertAsync(conn, hB, "directory", "B" + i, DateTime.UtcNow.AddMinutes(-i)); }
        for (var i = 0; i < 5; i++) await InsertAsync(conn, null, "hospitals", "P" + i, DateTime.UtcNow.AddMinutes(-i));
        await using (var db = Db(a)) Assert.Equal(20, await new NotificationsService(db, a).MarkRead(new MarkNotificationsReadRequest { All = true }));
        await using (var db = Db(b)) Assert.Equal(20, await new NotificationsService(db, b).UnreadCount());
        int platformUnread;
        await using (var db = Db(p)) platformUnread = await new NotificationsService(db, p).UnreadCount();
        Assert.True(platformUnread >= 5);
        await using (var db = Db(p)) Assert.Equal(platformUnread, await new NotificationsService(db, p).MarkRead(new MarkNotificationsReadRequest { All = true }));
        await using (var db = Db(p)) Assert.Equal(0, await new NotificationsService(db, p).UnreadCount());
        await using (var db = Db(b)) Assert.Equal(20, await new NotificationsService(db, b).UnreadCount());
        await using (var db = Db(a)) Assert.Equal(0, await new NotificationsService(db, a).UnreadCount());
        Assert.Equal(1L, await ScalarAsync(@"SELECT count(*) FROM ""NotificationReadMarks"" WHERE ""UserId"" = @u AND ""HospitalId"" IS NULL", ("u", platformUser)));
        await using (var db = Db(a)) Assert.Equal(0, await db.NotificationReads.CountAsync(r => r.UserId == b.UserId));

        var shared = Guid.NewGuid();
        var sA = new FakeUser(hA, shared) { Permissions = a.Permissions }; var sB = new FakeUser(hB, shared) { Permissions = a.Permissions };
        await InsertAsync(conn, hA, "directory", "A-new", DateTime.UtcNow);
        await using (var db = Db(sB)) await new NotificationsService(db, sB).MarkRead(new MarkNotificationsReadRequest { All = true });
        await using (var db = Db(sA)) Assert.Equal(21, await new NotificationsService(db, sA).UnreadCount());
    }

    [Fact]
    public async Task Http_contract_is_unchanged_and_one_hospitals_Mark_all_does_not_touch_the_other()
    {
        var (sa, ba) = await _env.A.Admin.GetAsync("/api/v1/notifications?take=5");
        Assert.Equal(HttpStatusCode.OK, sa);
        var root = JsonDocument.Parse(ba).RootElement;
        Assert.Equal(new[] { "items", "modules", "unreadCount" }, root.EnumerateObject().Select(p => p.Name).OrderBy(x => x));
        var (sb0, bb0) = await _env.B.Admin.GetAsync("/api/v1/notifications/unread-count");
        var beforeB = JsonDocument.Parse(bb0).RootElement.GetProperty("count").GetInt32();
        var (sPost, bPost) = await _env.A.Admin.SendAsync(HttpMethod.Post, "/api/v1/notifications/read", new { all = true });
        Assert.Equal(HttpStatusCode.OK, sPost);
        var post = JsonDocument.Parse(bPost).RootElement;
        Assert.Equal(new[] { "marked", "unread" }, post.EnumerateObject().Select(p => p.Name).OrderBy(x => x));
        Assert.Equal(0, post.GetProperty("unread").GetInt32());
        var (_, bb1) = await _env.B.Admin.GetAsync("/api/v1/notifications/unread-count");
        Assert.Equal(beforeB, JsonDocument.Parse(bb1).RootElement.GetProperty("count").GetInt32());
        Assert.Equal(HttpStatusCode.OK, sb0);
        var (sInd, bInd) = await _env.A.Admin.SendAsync(HttpMethod.Post, "/api/v1/notifications/read", new { ids = new[] { Guid.NewGuid() } });
        Assert.Equal(HttpStatusCode.OK, sInd);
        Assert.Equal(0, JsonDocument.Parse(bInd).RootElement.GetProperty("marked").GetInt32());
    }
}
