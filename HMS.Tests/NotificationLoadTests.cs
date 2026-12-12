using System.Collections.Concurrent;
using System.Diagnostics;
using HMS.Application.Common.Interfaces;
using HMS.Application.Security;
using HMS.Application.Services;
using HMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using HMS.Tests.Infrastructure;
using Npgsql;
using Xunit;
using Xunit.Abstractions;

namespace HMS.Tests;

public sealed class NotificationLoadTests
{
    private readonly ITestOutputHelper _out;
    public NotificationLoadTests(ITestOutputHelper output) => _out = output;

    private sealed record LoadUser(Guid Id, Guid Hospital, int Index, bool Admin, bool Presser)
    {
        public bool Single => !Admin && Index % 6 == 0;
        public string Scope => Admin ? "all-modules" : Single ? "1-module" : "2-modules";
        public int Class => Index % 5;
    }

    private sealed class Caller(LoadUser u) : ICurrentUserService
    {
        public Guid? UserId => u.Id; public string? Username => "load"; public Guid? HospitalId => u.Hospital; public bool IsPlatformAdmin => false;
        public bool Has(string p) => u.Admin ? p == HMS.Application.Security.Permissions.NotificationsAll : u.Single ? p == HMS.Application.Security.Permissions.PatientsRead : p is HMS.Application.Security.Permissions.PatientsRead or HMS.Application.Security.Permissions.AppointmentsRead;
        public string? IpAddress => null;
    }

    [Fact]
    public async Task Measure_production_like_load()
    {
        var cs = Environment.GetEnvironmentVariable("HMS_LOAD_DB");
        if (string.IsNullOrEmpty(cs) || Environment.GetEnvironmentVariable("HMS_LOAD_NOTIF") != "1") return;
        var phaseSeconds = int.Parse(Environment.GetEnvironmentVariable("HMS_LOAD_SECONDS") ?? "45");
        AppDbContext NewDb(ICurrentUserService u) => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(cs).Options, u);
        async Task<List<object[]>> Rows(string sql)
        {
            await using var c = new NpgsqlConnection(cs); await c.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, c); await using var r = await cmd.ExecuteReaderAsync();
            var list = new List<object[]>(); while (await r.ReadAsync()) { var a = new object[r.FieldCount]; r.GetValues(a); list.Add(a); }
            return list;
        }
        async Task Exec(string sql) { await using var c = new NpgsqlConnection(cs); await c.OpenAsync(); await using var cmd = new NpgsqlCommand(sql, c); cmd.CommandTimeout = 300; await cmd.ExecuteNonQueryAsync(); }

        var users = (await Rows(@"SELECT ""Id"", ""HospitalId"", split_part(""Username"", '-', 3)::int FROM ""Users"" WHERE ""Username"" LIKE 'load-%'"))
            .Select(r => new LoadUser((Guid)r[0], (Guid)r[1], (int)r[2], (int)r[2] <= 6, (int)r[2] % 20 == 7)).ToList();
        Assert.Equal(480, users.Count);
        var oracleUsers = users.Where(u => !u.Presser).ToList();
        await Exec(@"DELETE FROM ""NotificationReadMarks""; DELETE FROM ""NotificationUnreadExceptions""; DELETE FROM ""NotificationCompactionStates""");

        long Wal() => (long)(decimal)Rows("SELECT pg_wal_lsn_diff(pg_current_wal_lsn(), '0/0')::numeric").Result[0][0];
        string Size(string t) => (string)Rows($"SELECT pg_size_pretty(pg_total_relation_size('\"{t}\"'))").Result[0][0];

        var latencies = new ConcurrentDictionary<string, ConcurrentBag<double>>();
        var errors = new ConcurrentBag<string>();
        async Task Timed(string op, Func<Task> run)
        {
            var sw = Stopwatch.StartNew();
            try { await run(); latencies.GetOrAdd(op, _ => new()).Add(sw.Elapsed.TotalMilliseconds); }
            catch (Exception ex) { errors.Add(op + ": " + ex.GetType().Name + " " + ex.Message.Split('\n')[0]); }
        }
        async Task Traffic(string phase, TimeSpan duration, Task? until = null)
        {
            var stop = new CancellationTokenSource(duration);
            if (until != null) _ = until.ContinueWith(_ => stop.Cancel());
            var ct = stop.Token; var rnd = new Random(phase.GetHashCode());
            Task Loop(int perSecond, Func<Random, Task> body, int seed) => Task.Run(async () =>
            {
                var r = new Random(seed); var delay = TimeSpan.FromSeconds(1.0 / perSecond);
                while (!ct.IsCancellationRequested) { var t0 = Stopwatch.StartNew(); try { await body(r); } catch (Exception ex) when (ex is not OperationCanceledException) { errors.Add(ex.GetType().Name + " " + ex.Message.Split('\n')[0]); } var left = delay - t0.Elapsed; if (left > TimeSpan.Zero) try { await Task.Delay(left, ct); } catch (OperationCanceledException) { } }
            });
            var tasks = new List<Task>();
            for (var k = 0; k < 4; k++)
                tasks.Add(Loop(4, async r =>
                {
                    var u = users[r.Next(users.Count)]; var caller = new Caller(u);
                    var bell = r.NextDouble() < 0.2;
                    await using var db = NewDb(caller);
                    await Timed($"{(bell ? "bell" : "poll")} {u.Scope} class{u.Class}", async () =>
                    { if (bell) await new NotificationsService(db, caller).List(false, null, 30); else await new NotificationsService(db, caller).UnreadCount(); });
                }, 100 + k));
            tasks.Add(Loop(5, async r =>
            {
                var h = users[r.Next(users.Count)].Hospital; var key = new[] { "directory", "appointments", "billing", "pharmacy", "lab", "nursing", "admissions", "reports" }[r.Next(8)];
                await Timed("create notification", () => Exec($"INSERT INTO \"Notifications\" (\"Id\",\"HospitalId\",\"MenuKey\",\"Module\",\"Title\",\"Message\",\"CreatedAtUtc\") VALUES (gen_random_uuid(),'{h}','{key}','M','live','m',now())"));
            }, 200));
            tasks.Add(Loop(2, async r =>
            {
                var u = oracleUsers[r.Next(oracleUsers.Count)]; var caller = new Caller(u);
                await using var db = NewDb(caller);
                var svc = new NotificationsService(db, caller);
                var unread = await svc.List(true, null, 5);
                await Timed("read 3 single", async () => { await using var db2 = NewDb(caller); await new NotificationsService(db2, caller).MarkRead(new MarkNotificationsReadRequest { Ids = unread.Items.Take(3).Select(i => i.Id).ToList() }); });
            }, 300));
            tasks.Add(Loop(1, async r =>
            {
                var u = users.Where(x => x.Presser).ElementAt(r.Next(24)); var caller = new Caller(u);
                await using var db = NewDb(caller);
                await Timed("Mark all", async () => await new NotificationsService(db, caller).MarkRead(new MarkNotificationsReadRequest { All = true }));
            }, 400));
            await Task.WhenAll(tasks);
        }
        async Task<double[]> Stats()
        {
            await Task.Delay(1500);
            var r = (await Rows("SELECT blks_hit, blks_read, tup_returned, tup_fetched, xact_commit FROM pg_stat_database WHERE datname = current_database()"))[0];
            return r.Select(Convert.ToDouble).ToArray();
        }
        var lastStats = await Stats(); var lastClock = Stopwatch.StartNew();
        void Report(string phase)
        {
            var now = Stats().Result; var secs = lastClock.Elapsed.TotalSeconds;
            _out.WriteLine($"LOAD {phase,-12} database: {(now[0] - lastStats[0]) / secs:F0} buffer hits/s, {(now[1] - lastStats[1]) / secs:F0} disk reads/s, {(now[2] - lastStats[2]) / secs:F0} rows returned/s, {(now[3] - lastStats[3]) / secs:F0} rows fetched/s, {(now[4] - lastStats[4]) / secs:F0} commits/s over {secs:F0} s");
            lastStats = now; lastClock.Restart();
            foreach (var (op, bag) in latencies.OrderBy(k => k.Key))
            {
                var v = bag.OrderBy(x => x).ToArray(); if (v.Length == 0) continue;
                _out.WriteLine($"LOAD {phase,-12} {op,-26} n={v.Length,5} p50 {v[v.Length / 2],8:F1} p95 {v[(int)(v.Length * 0.95)],8:F1} p99 {v[Math.Min(v.Length - 1, (int)(v.Length * 0.99))],8:F1} max {v[^1],8:F1} ms");
            }
            _out.WriteLine($"LOAD {phase,-12} errors: {errors.Count} {string.Join(" | ", errors.Take(3))}");
            latencies.Clear(); errors.Clear();
        }

        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["Notifications:Compaction:Enabled"] = "true", ["Notifications:Compaction:MaxUsersPerRun"] = Environment.GetEnvironmentVariable("HMS_LOAD_BATCH") ?? "50", ["Notifications:Compaction:MaxExceptionsPerUser"] = "5000" }).Build();
        var options = NotificationCompactionOptions.From(config);
        var services = new ServiceCollection();
        services.AddSingleton<ICurrentUserService, NoUser>();
        services.AddScoped(sp => NewDb(sp.GetRequiredService<ICurrentUserService>()));
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<NotificationCompactor>();
        var provider = services.BuildServiceProvider();
        NotificationCompactionWorker NewWorker() => new(provider.GetRequiredService<IServiceScopeFactory>(), config, NullLogger<NotificationCompactionWorker>.Instance);

        _out.WriteLine($"LOAD setup: users {users.Count}, notifications {(await Rows("SELECT count(*) FROM \"Notifications\""))[0][0]}, reads {(await Rows("SELECT count(*) FROM \"NotificationReads\""))[0][0]}, MaxUsersPerRun {options.MaxUsersPerRun}, limit {options.MaxExceptionsPerUser}");
        await Traffic("A-baseline", TimeSpan.FromSeconds(phaseSeconds)); Report("A-baseline");

        var wal0 = Wal(); var sw = Stopwatch.StartNew(); var cycles = new ConcurrentBag<(int Instance, double Ms, int Done)>();
        async Task Instance(int id)
        {
            var worker = NewWorker();
            while (sw.Elapsed < TimeSpan.FromMinutes(8))
            {
                var t = Stopwatch.StartNew(); var done = (await worker.RunOnce(options, CancellationToken.None)).Examined; cycles.Add((id, t.Elapsed.TotalMilliseconds, done));
                var covered = (long)(await Rows(@"SELECT count(*) FROM ""NotificationCompactionStates"""))[0][0];
                if (covered >= users.Count) break;
                await Task.Delay(1000);
            }
        }
        var workers = Task.WhenAll(Instance(1), Instance(2));
        await Traffic("B-compacting", TimeSpan.FromMinutes(8), workers); await workers; Report("B-compacting");
        _out.WriteLine($"LOAD worker: both instances finished one full rotation of {users.Count} users in {sw.Elapsed.TotalSeconds:F0} s; cycles {cycles.Count} (instance 1: {cycles.Count(c => c.Instance == 1)}, instance 2: {cycles.Count(c => c.Instance == 2)}), longest cycle {cycles.Max(c => c.Ms):F0} ms, median {cycles.OrderBy(c => c.Ms).ElementAt(cycles.Count / 2).Ms:F0} ms, WAL {(Wal() - wal0) / 1048576} MB");
        foreach (var r in await Rows(@"SELECT ""LastOutcome"", count(*), coalesce(sum(""ExceptionCount""),0) FROM ""NotificationCompactionStates"" GROUP BY 1 ORDER BY 1"))
            _out.WriteLine($"LOAD outcome {r[0],-12} users {r[1],4}  exceptions {r[2]}");
        _out.WriteLine($"LOAD storage: exceptions {Size("NotificationUnreadExceptions")}, marks {Size("NotificationReadMarks")}, states {Size("NotificationCompactionStates")}, reads {Size("NotificationReads")}, notifications {Size("Notifications")}");

        await Traffic("C-steady", TimeSpan.FromSeconds(phaseSeconds)); Report("C-steady");

        var bad = new List<string>(); var checkedUsers = 0; var perCategory = new SortedDictionary<string, int>();
        foreach (var u in oracleUsers.Where((_, i) => i % 2 == 0))
        {
            var scopeSql = u.Admin ? "" : u.Single ? "AND n.\"MenuKey\" = 'directory'" : "AND n.\"MenuKey\" IN ('directory','appointments')";
            var notRead = $@"NOT EXISTS (SELECT 1 FROM ""NotificationReads"" r WHERE r.""NotificationId"" = n.""Id"" AND r.""UserId"" = '{u.Id}')";
            var expected = (long)(await Rows($@"SELECT count(*) FROM ""Notifications"" n WHERE n.""HospitalId"" = '{u.Hospital}' {scopeSql} AND {notRead}"))[0][0];
            var expectedAll = (await Rows($@"SELECT n.""Id"", {notRead} FROM ""Notifications"" n WHERE n.""HospitalId"" = '{u.Hospital}' {scopeSql} ORDER BY n.""CreatedAtUtc"" DESC LIMIT 30")).Select(r => $"{r[0]}:{((bool)r[1] ? 'U' : 'R')}").ToList();
            var expectedUnread = (await Rows($@"SELECT n.""Id"" FROM ""Notifications"" n WHERE n.""HospitalId"" = '{u.Hospital}' {scopeSql} AND {notRead} ORDER BY n.""CreatedAtUtc"" DESC LIMIT 30")).Select(r => $"{r[0]}:U").ToList();
            var caller = new Caller(u); await using var db = NewDb(caller);
            var svc = new NotificationsService(db, caller);
            var actual = await svc.UnreadCount();
            var listAll = await svc.List(false, null, 30); var listUnread = await svc.List(true, null, 30);
            checkedUsers++; perCategory[$"{u.Scope} class{u.Class}"] = perCategory.GetValueOrDefault($"{u.Scope} class{u.Class}") + 1;
            if (expected != actual) bad.Add($"{u.Hospital}/{u.Index} ({u.Scope}): count expected {expected} got {actual}");
            if (listAll.UnreadCount != actual) bad.Add($"{u.Hospital}/{u.Index}: list count {listAll.UnreadCount} != poll {actual}");
            if (!expectedAll.SequenceEqual(listAll.Items.Select(i => $"{i.Id}:{(i.Read ? 'R' : 'U')}"))) bad.Add($"{u.Hospital}/{u.Index} ({u.Scope}): full list differs");
            if (!expectedUnread.SequenceEqual(listUnread.Items.Select(i => $"{i.Id}:U"))) bad.Add($"{u.Hospital}/{u.Index} ({u.Scope}): unread-only list differs");
        }
        _out.WriteLine($"LOAD exactness: {checkedUsers} users (count, full bell list and unread-only list each) against the SQL oracle, mismatches {bad.Count} {string.Join("; ", bad.Take(5))}");
        _out.WriteLine("LOAD exactness categories: " + string.Join(", ", perCategory.Select(k => $"{k.Key}={k.Value}")));
        Assert.Empty(bad);
    }
}
