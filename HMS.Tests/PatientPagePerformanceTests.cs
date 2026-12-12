using System.Diagnostics;
using HMS.Application.DTOs;
using HMS.Application.Services;
using HMS.Infrastructure.Persistence;
using HMS.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;
using Xunit.Abstractions;

namespace HMS.Tests;

public sealed class PatientPagePerformanceTests
{
    private readonly ITestOutputHelper _out;
    public PatientPagePerformanceTests(ITestOutputHelper output) => _out = output;

    private sealed class HospitalUser(Guid hospitalId) : HMS.Application.Common.Interfaces.ICurrentUserService
    {
        public Guid? UserId => Guid.NewGuid();
        public string? Username => "perf";
        public Guid? HospitalId => hospitalId;
        public bool IsPlatformAdmin => false;
        public bool Has(string permission) => true;
        public string? IpAddress => null;
    }

    [Fact]
    public async Task Measure_patient_list()
    {
        var connection = Environment.GetEnvironmentVariable("HMS_PERF_DB");
        if (string.IsNullOrEmpty(connection)) return;

        Guid big;
        await using (var probe = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options, new NoUser()))
            big = await probe.Patients.IgnoreQueryFilters().GroupBy(p => p.HospitalId).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstAsync();

        async Task<(double Ms, string Fingerprint)> Once(PatientListQuery q)
        {
            var user = new HospitalUser(big);
            await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options, user);
            var sw = Stopwatch.StartNew();
            var page = await new PatientsService(db, user, null!).GetPatientPage(q);
            sw.Stop();
            return (sw.Elapsed.TotalMilliseconds, $"total={page.TotalCount} all={page.TotalAll} period={page.PeriodCount} items={string.Join(",", page.Items.Take(3).Select(i => i.Uhid))} g={string.Join(",", page.GenderCounts.OrderBy(k => k.Key).Select(k => k.Key + k.Value))}");
        }

        foreach (var (label, q) in new (string, PatientListQuery)[]
        {
            ("no search", new() { PageSize = 25 }),
            ("search 'sharma'", new() { Search = "sharma", PageSize = 25 }),
            ("search '98765' (rare)", new() { Search = "98765", PageSize = 25 }),
            ("search 'sh' (2 chars)", new() { Search = "sh", PageSize = 25 }),
            ("search 'zzqq' (no match)", new() { Search = "zzqq", PageSize = 25 }),
            ("gender Female + search 'patel'", new() { Search = "patel", Gender = "Female", PageSize = 25 }),
        })
        {
            await Once(q);
            var times = new List<double>(); var print = "";
            for (var i = 0; i < 7; i++) { var r = await Once(q); times.Add(r.Ms); print = r.Fingerprint; }
            times.Sort();
            _out.WriteLine($"PERF {label,-32} median {times[3],7:F1} ms  min {times[0],7:F1}  | {print}");
        }
    }

    [Fact]
    public async Task Measure_whole_patient_list()
    {
        var connection = Environment.GetEnvironmentVariable("HMS_PERF_DB");
        if (string.IsNullOrEmpty(connection)) return;
        Guid big;
        await using (var probe = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options, new NoUser()))
            big = await probe.Patients.IgnoreQueryFilters().GroupBy(p => p.HospitalId).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstAsync();
        var json = new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web);
        foreach (var search in new string?[] { null, "sharma" })
        {
            var times = new List<double>(); var size = 0L; var count = 0; long memory = 0;
            for (var i = 0; i < 4; i++)
            {
                var user = new HospitalUser(big);
                await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options, user);
                var before = GC.GetTotalAllocatedBytes(true);
                var sw = Stopwatch.StartNew();
                var list = await new PatientsService(db, user, null!).GetPatients(search);
                var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(list, json);
                sw.Stop();
                if (i > 0) times.Add(sw.Elapsed.TotalMilliseconds);
                size = bytes.Length; count = list.Count; memory = GC.GetTotalAllocatedBytes(true) - before;
            }
            times.Sort();
            _out.WriteLine($"PERF whole patient list search={(search ?? "(none)"),-8} rows={count,7} json={size / 1048576.0,6:F1} MB allocated={memory / 1048576.0,7:F0} MB median {times[1],8:F0} ms (query + map + serialize)");
        }
    }

    [Fact]
    public async Task Measure_nursing_lists()
    {
        var connection = Environment.GetEnvironmentVariable("HMS_PERF_NURSING_DB");
        if (string.IsNullOrEmpty(connection)) return;
        Guid big;
        await using (var probe = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options, new NoUser()))
            big = await probe.NursingEntries.IgnoreQueryFilters().Select(e => e.HospitalId).FirstAsync();

        async Task<double> Time(Func<NursingService, Task> run)
        {
            var user = new HospitalUser(big);
            await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options, user);
            var sw = Stopwatch.StartNew();
            await run(new NursingService(db, user, null!));
            return sw.Elapsed.TotalMilliseconds;
        }
        async Task Report(string label, Func<NursingService, Task> run)
        {
            await Time(run);
            var t = new List<double>();
            for (var i = 0; i < 5; i++) t.Add(await Time(run));
            t.Sort();
            _out.WriteLine($"PERF {label,-44} median {t[2],8:F1} ms  min {t[0],8:F1}");
        }
        await Report("entries: whole list (today)", s => s.GetEntries(null));
        await Report("entries: page 1 of 25", s => s.GetEntryPage(new NursingEntryQuery { PageSize = 25 }));
        await Report("entries: page 400 of 25", s => s.GetEntryPage(new NursingEntryQuery { Page = 400, PageSize = 25 }));
        await Report("tasks: whole list (today)", s => s.GetTasks(null));
        await Report("tasks: page 1 of 25", s => s.GetTaskPage(new CareTaskQuery { PageSize = 25 }));
    }

    [Fact]
    public async Task Measure_prescription_lists()
    {
        var connection = Environment.GetEnvironmentVariable("HMS_PERF_RX_DB");
        if (string.IsNullOrEmpty(connection)) return;
        Guid big;
        await using (var probe = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options, new NoUser()))
            big = await probe.Prescriptions.IgnoreQueryFilters().Select(e => e.HospitalId).FirstAsync();

        async Task<double> Time(Func<PrescriptionsService, Task> run)
        {
            var user = new HospitalUser(big);
            await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options, user);
            var sw = Stopwatch.StartNew();
            await run(new PrescriptionsService(db, user, null!));
            return sw.Elapsed.TotalMilliseconds;
        }
        async Task Report(string label, Func<PrescriptionsService, Task> run)
        {
            await Time(run);
            var t = new List<double>();
            for (var i = 0; i < 5; i++) t.Add(await Time(run));
            t.Sort();
            _out.WriteLine($"PERF {label,-44} median {t[2],8:F1} ms  min {t[0],8:F1}");
        }
        await Report("whole list (today)", s => s.GetPrescriptions());
        await Report("page 1 of 25", s => s.GetPrescriptionPage(null, null, 1, 25));
        await Report("page 400 of 25", s => s.GetPrescriptionPage(null, null, 400, 25));
        await Report("status Prescribed, page 1 of 25", s => s.GetPrescriptionPage("Prescribed", null, 1, 25));
    }

    [Fact]
    public async Task Measure_management_lists()
    {
        var connection = Environment.GetEnvironmentVariable("HMS_PERF_OPS_DB");
        if (string.IsNullOrEmpty(connection)) return;
        Guid big;
        await using (var probe = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options, new NoUser()))
            big = await probe.WorkTasks.IgnoreQueryFilters().Select(e => e.HospitalId).FirstAsync();

        async Task<double> Time(Func<AppDbContext, HospitalUser, Task> run)
        {
            var user = new HospitalUser(big);
            await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options, user);
            var sw = Stopwatch.StartNew();
            await run(db, user);
            return sw.Elapsed.TotalMilliseconds;
        }
        async Task Report(string label, int runs, Func<AppDbContext, HospitalUser, Task> run)
        {
            await Time(run);
            var t = new List<double>();
            for (var i = 0; i < runs; i++) t.Add(await Time(run));
            t.Sort();
            _out.WriteLine($"PERF {label,-44} median {t[runs / 2],8:F1} ms  min {t[0],8:F1}");
        }
        await Report("earnings: whole list (today)", 3, (db, u) => new FinanceService(db, u, null!).GetEarnings());
        await Report("earnings: page 1 of 25", 5, (db, u) => new FinanceService(db, u, null!).GetEarningPage(1, 25));
        await Report("earnings: page 400 of 25", 5, (db, u) => new FinanceService(db, u, null!).GetEarningPage(400, 25));
        await Report("work tasks: whole list (today)", 3, (db, u) => new WorkTasksService(db, u, null!).GetTasks());
        await Report("work tasks: page 1 of 25", 5, (db, u) => new WorkTasksService(db, u, null!).GetTaskPage(1, 25));
        await Report("work tasks: page 400 of 25", 5, (db, u) => new WorkTasksService(db, u, null!).GetTaskPage(400, 25));
    }

    private sealed class NotifUser(Guid hospitalId, Guid userId, bool all) : HMS.Application.Common.Interfaces.ICurrentUserService
    {
        public Guid? UserId => userId;
        public string? Username => "perf";
        public Guid? HospitalId => hospitalId;
        public bool IsPlatformAdmin => false;
        public bool Has(string permission) => all || permission is "directory.read" or "appointments.read";
        public string? IpAddress => null;
    }

    [Fact]
    public async Task Measure_notifications()
    {
        var connection = Environment.GetEnvironmentVariable("HMS_PERF_NOTIF_DB");
        if (string.IsNullOrEmpty(connection)) return;
        static Guid H(char c) => Guid.Parse($"00000000-0000-0000-0000-00000000000{c}");
        static Guid U(int n) => Guid.Parse($"00000000-0000-0000-0000-00000000000{n}");
        var sqlSeen = new HashSet<string>();
        async Task<double> Time(Guid hospital, Guid user, bool all, Func<NotificationsService, Task> run, bool log = false)
        {
            var u = new NotifUser(hospital, user, all);
            var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection);
            if (log) options.LogTo(m => { if (sqlSeen.Add(m)) _out.WriteLine("SQL " + m); }, new[] { Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.CommandExecuted }, Microsoft.Extensions.Logging.LogLevel.Information).EnableSensitiveDataLogging();
            await using var db = new AppDbContext(options.Options, u);
            var sw = Stopwatch.StartNew();
            await run(new NotificationsService(db, u));
            return sw.Elapsed.TotalMilliseconds;
        }
        async Task Report(string label, Guid hospital, Guid user, bool all, Func<NotificationsService, Task> run)
        {
            await Time(hospital, user, all, run, log: true);
            var t = new List<double>();
            for (var i = 0; i < 7; i++) t.Add(await Time(hospital, user, all, run));
            t.Sort();
            _out.WriteLine($"PERF {label,-52} median {t[3],8:F1} ms  min {t[0],8:F1}");
        }
        foreach (var (code, size) in new[] { ('a', "S 5k"), ('b', "M 100k"), ('c', "L 1M"), ('d', "B 1k") })
            foreach (var (user, name) in new[] { (1, "heavy reader"), (2, "typical reader"), (3, "never read") })
            {
                await Report($"{size,-7} {name,-15} unread-count (all modules)", H(code), U(user), true, s => s.UnreadCount());
                if (code is 'c' or 'b') await Report($"{size,-7} {name,-15} unread-count (2 modules)", H(code), U(user), false, s => s.UnreadCount());
                if (code is 'c') await Report($"{size,-7} {name,-15} bell list (take 30)", H(code), U(user), true, s => s.List(false, null, 30));
            }
        var count = 0;
        await Time(H('d'), U(3), true, async s => count = await s.UnreadCount());
        _out.WriteLine($"ISOLATION hospital B never-read unread-count = {count} (expected 1000)");
    }

    [Fact]
    public async Task Measure_notification_mark_all()
    {
        var connection = Environment.GetEnvironmentVariable("HMS_PERF_NOTIF_DB");
        var which = Environment.GetEnvironmentVariable("HMS_PERF_NOTIF_MARKALL");
        if (string.IsNullOrEmpty(connection) || string.IsNullOrEmpty(which)) return;
        var hospital = Guid.Parse($"00000000-0000-0000-0000-00000000000{which}");
        var user = Guid.Parse("00000000-0000-0000-0000-000000000003");
        var u = new NotifUser(hospital, user, true);
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options, u);
        var before = GC.GetTotalAllocatedBytes(true);
        var sw = Stopwatch.StartNew();
        var marked = await new NotificationsService(db, u).MarkRead(new MarkNotificationsReadRequest { All = true });
        _out.WriteLine($"PERF mark all read, hospital {which}: {marked} rows written in {sw.Elapsed.TotalMilliseconds:F0} ms, {(GC.GetTotalAllocatedBytes(true) - before) / 1048576} MB allocated");
    }

    [Fact]
    public async Task Measure_notification_watermark()
    {
        var connection = Environment.GetEnvironmentVariable("HMS_PERF_NOTIF_DB");
        if (string.IsNullOrEmpty(connection) || Environment.GetEnvironmentVariable("HMS_PERF_NOTIF_WATERMARK") != "1") return;
        static Guid H(char c) => Guid.Parse($"00000000-0000-0000-0000-00000000000{c}");
        static Guid U(int n) => Guid.Parse($"00000000-0000-0000-0000-00000000000{n}");
        async Task<double> Time(Guid hospital, Guid user, bool all, Func<AppDbContext, NotifUser, Task> run)
        {
            var u = new NotifUser(hospital, user, all);
            await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options, u);
            var sw = Stopwatch.StartNew();
            await run(db, u);
            return sw.Elapsed.TotalMilliseconds;
        }
        async Task<double> Median(string label, Guid hospital, Guid user, bool all, Func<AppDbContext, NotifUser, Task> run, int runs = 7)
        {
            await Time(hospital, user, all, run);
            var t = new List<double>();
            for (var i = 0; i < runs; i++) t.Add(await Time(hospital, user, all, run));
            t.Sort();
            _out.WriteLine($"PERF {label,-62} median {t[runs / 2],8:F1} ms  min {t[0],8:F1}");
            return t[runs / 2];
        }
        Task Legacy(AppDbContext db, NotifUser u) =>
            db.Notifications.AsNoTracking().Where(n => n.HospitalId == u.HospitalId).CountAsync(n => !db.NotificationReads.Any(r => r.NotificationId == n.Id && r.UserId == u.UserId));
        async Task Insert(Guid hospital, int count)
        {
            if (count == 0) return;
            await using var c = new Npgsql.NpgsqlConnection(connection);
            await c.OpenAsync();
            await using var cmd = new Npgsql.NpgsqlCommand(@"INSERT INTO ""Notifications"" (""Id"",""HospitalId"",""MenuKey"",""Module"",""Title"",""Message"",""CreatedAtUtc"")
                SELECT gen_random_uuid(), @h, 'directory', 'Module', 'new ' || g, 'msg', now() - make_interval(secs => g % 3000) FROM generate_series(1, @n) g", c);
            cmd.Parameters.AddWithValue("h", hospital); cmd.Parameters.AddWithValue("n", count);
            await cmd.ExecuteNonQueryAsync();
        }

        var big = H('c'); var heavy = U(1);
        await Median("L 1M heavy reader: previous implementation, unread count", big, heavy, true, Legacy);
        await Median("L 1M heavy reader: new code BEFORE any Mark all, unread count", big, heavy, true, (db, u) => new NotificationsService(db, u).UnreadCount());
        var first = await Time(big, heavy, true, (db, u) => new NotificationsService(db, u).MarkRead(new MarkNotificationsReadRequest { All = true }));
        _out.WriteLine($"PERF L 1M heavy reader: FIRST Mark all (no earlier mark, scans history)    {first,8:F1} ms");
        foreach (var tail in new[] { 0, 50, 1000, 10000, 100000 })
        {
            await Insert(big, tail);
            await Median($"L 1M heavy reader: new code, tail of {tail,6} notifications, unread count", big, heavy, true, (db, u) => new NotificationsService(db, u).UnreadCount());
            await Median($"L 1M heavy reader: new code, tail of {tail,6}, bell list take 30", big, heavy, true, (db, u) => new NotificationsService(db, u).List(false, null, 30), 5);
            await Median($"L 1M heavy reader: new code, tail of {tail,6}, role with 2 modules", big, heavy, false, (db, u) => new NotificationsService(db, u).UnreadCount(), 5);
            var markAll = await Time(big, heavy, true, (db, u) => new NotificationsService(db, u).MarkRead(new MarkNotificationsReadRequest { All = true }));
            _out.WriteLine($"PERF L 1M heavy reader: Mark all with a tail of {tail,6}                          {markAll,8:F1} ms");
        }
        foreach (var (user, name) in new[] { (2, "typical reader (10% unread scattered, never pressed Mark all)"), (3, "never-read user (1M unread)") })
        {
            await Median($"L 1M {name}: previous implementation", big, U(user), true, Legacy, 5);
            await Median($"L 1M {name}: new code (no mark)", big, U(user), true, (db, u) => new NotificationsService(db, u).UnreadCount(), 5);
        }
        var before = GC.GetTotalAllocatedBytes(true);
        var t100k = await Time(H('b'), U(3), true, (db, u) => new NotificationsService(db, u).MarkRead(new MarkNotificationsReadRequest { All = true }));
        _out.WriteLine($"PERF M 100k never-read user: Mark all of 100,000 unread, new code               {t100k,8:F1} ms, {(GC.GetTotalAllocatedBytes(true) - before) / 1048576} MB allocated");
    }

    [Fact]
    public async Task Measure_notification_compaction()
    {
        var connection = Environment.GetEnvironmentVariable("HMS_PERF_NOTIF_DB");
        if (string.IsNullOrEmpty(connection) || Environment.GetEnvironmentVariable("HMS_PERF_NOTIF_COMPACTION") != "1") return;
        var plans = Environment.GetEnvironmentVariable("HMS_PERF_NOTIF_PLANS") == "1";
        static Guid H(char c) => Guid.Parse($"00000000-0000-0000-0000-00000000000{c}");
        static Guid U(int n) => Guid.Parse($"00000000-0000-0000-0000-00000000000{n}");
        AppDbContext NewDb(NotifUser u) => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options, u);
        async Task<object?> Sql(string sql, params (string, object)[] args)
        {
            await using var c = new Npgsql.NpgsqlConnection(connection); await c.OpenAsync();
            await using var cmd = new Npgsql.NpgsqlCommand(sql, c);
            foreach (var (n, v) in args) cmd.Parameters.AddWithValue(n, v);
            return await cmd.ExecuteScalarAsync();
        }
        async Task Mark(string label) { if (plans) await Sql($"SELECT 'MARK {label}'"); }
        async Task<double> Time(Guid hospital, Guid user, Func<AppDbContext, NotifUser, Task> run)
        {
            var u = new NotifUser(hospital, user, true); await using var db = NewDb(u);
            var sw = Stopwatch.StartNew(); await run(db, u); return sw.Elapsed.TotalMilliseconds;
        }
        async Task<double> Median(string label, Guid hospital, Guid user, Func<AppDbContext, NotifUser, Task> run, int runs = 7)
        {
            await Time(hospital, user, run);
            if (plans) { await Mark(label); await Time(hospital, user, run); await Mark("end"); }
            var t = new List<double>();
            for (var k = 0; k < runs; k++) t.Add(await Time(hospital, user, run));
            t.Sort();
            _out.WriteLine($"PERF {label,-78} median {t[runs / 2],9:F1} ms  min {t[0],9:F1}");
            return t[runs / 2];
        }
        async Task Reset(Guid user) => await Sql(@"DELETE FROM ""NotificationReadMarks"" WHERE ""UserId"" = @u; DELETE FROM ""NotificationUnreadExceptions"" WHERE ""UserId"" = @u; DELETE FROM ""NotificationCompactionStates"" WHERE ""UserId"" = @u", ("u", user));
        async Task<long> Wal() { var lsn = (string)(await Sql("SELECT pg_current_wal_lsn()::text"))!; return (long)Math.Round((decimal)(await Sql("SELECT pg_wal_lsn_diff(pg_current_wal_lsn(), '0/0')::numeric"))!); }
        async Task<(NotificationCompactionResult R, double Ms, long WalBytes)> Compact(Guid hospital, Guid user, int limit)
        {
            var u = new NotifUser(hospital, user, true); await using var db = NewDb(u);
            var w0 = await Wal(); var sw = Stopwatch.StartNew();
            var r = await new NotificationCompactor(db).CompactInScope(NotificationScope.For(db.Notifications.AsNoTracking(), false, hospital, u.Has), user, limit);
            var ms = sw.Elapsed.TotalMilliseconds; return (r, ms, await Wal() - w0);
        }
        async Task Insert(Guid hospital, int count)
        {
            if (count == 0) return;
            await Sql(@"INSERT INTO ""Notifications"" (""Id"",""HospitalId"",""MenuKey"",""Module"",""Title"",""Message"",""CreatedAtUtc"")
                SELECT gen_random_uuid(), @h, 'directory', 'Module', 'new ' || g, 'msg', now() - make_interval(secs => g % 3000) FROM generate_series(1, @n) g", ("h", hospital), ("n", count));
        }
        Task Poll(AppDbContext db, NotifUser u) => new NotificationsService(db, u).UnreadCount();
        Task Bell(AppDbContext db, NotifUser u) => new NotificationsService(db, u).List(false, null, 30);

        var users = new[] { (1, "heavy (all read but newest 50)"), (2, "typical (90% read, scattered)"), (3, "never-read (everything unread)"), (4, "scattered (50 random unread)") };
        foreach (var (hospital, hname) in new[] { ('b', "M 100k"), ('c', "L 1M") })
        {
            foreach (var (uid, uname) in users)
            {
                var h = H(hospital); var user = U(uid); var tag = $"{hname} {uname}";
                await Reset(user);
                await Median($"{tag}: poll, no compaction (Stage 1 code, no mark)", h, user, Poll, 5);
                foreach (var limit in new[] { 100, 5000 })
                {
                    await Reset(user);
                    await Mark($"{tag} compaction limit {limit}");
                    var (r, ms, wal) = await Compact(h, user, limit);
                    await Mark("end");
                    var (r2, ms2, wal2) = await Compact(h, user, limit);
                    _out.WriteLine($"PERF {tag}: limit {limit,5} first run {ms,9:F1} ms, WAL {wal / 1024,7} kB, outcome {r.Outcome}, exceptions {r.ExceptionsTotal,6} | repeat {ms2,8:F1} ms, WAL {wal2 / 1024} kB, {r2.Outcome}");
                    await Median($"{tag}: limit {limit,5} poll after compaction", h, user, Poll, 7);
                    await Median($"{tag}: limit {limit,5} bell list take 30 after compaction", h, user, Bell, 5);
                }
            }
        }
        _out.WriteLine("PERF exceptions rows " + await Sql(@"SELECT count(*) FROM ""NotificationUnreadExceptions"""));
        _out.WriteLine("PERF exceptions table+pk+idx " + await Sql(@"SELECT pg_size_pretty(pg_total_relation_size('""NotificationUnreadExceptions""')) || ' / table ' || pg_size_pretty(pg_relation_size('""NotificationUnreadExceptions""')) || ' / indexes ' || pg_size_pretty(pg_indexes_size('""NotificationUnreadExceptions""'))"));
        _out.WriteLine("PERF bytes per exception row (table+indexes) " + await Sql(@"SELECT round(pg_total_relation_size('""NotificationUnreadExceptions""')::numeric / greatest(count(*),1)) FROM ""NotificationUnreadExceptions"""));
        _out.WriteLine("PERF marks table " + await Sql(@"SELECT pg_size_pretty(pg_total_relation_size('""NotificationReadMarks""'))"));

        foreach (var (hospital, hname) in new[] { ('c', "L 1M") })
            foreach (var tail in new[] { 1000, 10000 })
            {
                await Insert(H(hospital), tail);
                foreach (var (uid, uname) in users)
                    await Median($"{hname} {uname}: limit 5000 compacted, then +{tail} new, poll", H(hospital), U(uid), Poll, 5);
            }

        foreach (var (uid, uname) in users)
        {
            var h = H('c'); var user = U(uid);
            await Reset(user); await Compact(h, user, 5000);
            var w0 = await Wal(); var ms = await Time(h, user, (db, u) => new NotificationsService(db, u).MarkRead(new MarkNotificationsReadRequest { All = true }));
            _out.WriteLine($"PERF L 1M {uname}: Mark all after limit-5000 compaction {ms,9:F1} ms, WAL {(await Wal() - w0) / 1024} kB");
        }
    }

    [Fact]
    public async Task Measure_overlimit_ab()
    {
        var connection = Environment.GetEnvironmentVariable("HMS_PERF_NOTIF_DB");
        if (string.IsNullOrEmpty(connection) || Environment.GetEnvironmentVariable("HMS_PERF_NOTIF_COMPACTION") != "1") return;
        static Guid H(char c) => Guid.Parse($"00000000-0000-0000-0000-00000000000{c}");
        static Guid U(int n) => Guid.Parse($"00000000-0000-0000-0000-00000000000{n}");
        async Task Sql(string sql, Guid user) { await using var c = new Npgsql.NpgsqlConnection(connection); await c.OpenAsync(); await using var cmd = new Npgsql.NpgsqlCommand(sql, c); cmd.Parameters.AddWithValue("u", user); await cmd.ExecuteNonQueryAsync(); }
        async Task<double> Poll(Guid h, Guid user, bool list)
        {
            var u = new NotifUser(h, user, true);
            await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options, u);
            var sw = Stopwatch.StartNew();
            if (list) await new NotificationsService(db, u).List(false, null, 30); else await new NotificationsService(db, u).UnreadCount();
            return sw.Elapsed.TotalMilliseconds;
        }
        foreach (var (uid, name) in new[] { (2, "L 1M typical (100k unread)"), (3, "L 1M never-read (1M unread)") })
            foreach (var list in new[] { false, true })
            {
                var h = H('c'); var user = U(uid); var a = new List<double>(); var b = new List<double>();
                for (var round = 0; round < 6; round++)
                {
                    await Sql(@"DELETE FROM ""NotificationReadMarks"" WHERE ""UserId"" = @u; DELETE FROM ""NotificationUnreadExceptions"" WHERE ""UserId"" = @u; DELETE FROM ""NotificationCompactionStates"" WHERE ""UserId"" = @u", user);
                    await Poll(h, user, list); for (var k = 0; k < 5; k++) a.Add(await Poll(h, user, list));
                    var uu = new NotifUser(h, user, true);
                    await using (var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options, uu))
                    {
                        var r = await new NotificationCompactor(db).CompactInScope(NotificationScope.For(db.Notifications.AsNoTracking(), false, h, uu.Has), user, 5000);
                        Assert.Equal("OverLimit", r.Outcome);
                    }
                    await Poll(h, user, list); for (var k = 0; k < 5; k++) b.Add(await Poll(h, user, list));
                }
                a.Sort(); b.Sort();
                _out.WriteLine($"PERF AB {name} {(list ? "bell list" : "poll")}: before median {a[a.Count / 2]:F1} ms (p10 {a[a.Count / 10]:F1}), after OverLimit run median {b[b.Count / 2]:F1} ms (p10 {b[b.Count / 10]:F1}), n={a.Count}");
            }
    }

    [Fact]
    public async Task Measure_exception_lookup_cost()
    {
        var connection = Environment.GetEnvironmentVariable("HMS_PERF_NOTIF_DB");
        if (string.IsNullOrEmpty(connection) || Environment.GetEnvironmentVariable("HMS_PERF_NOTIF_SKIPRULE") != "1") return;
        var plans = Environment.GetEnvironmentVariable("HMS_PERF_NOTIF_PLANS") == "1";
        async Task Sql(string sql, params (string, object)[] a) { await using var c = new Npgsql.NpgsqlConnection(connection); await c.OpenAsync(); await using var cmd = new Npgsql.NpgsqlCommand(sql, c); foreach (var (n, v) in a) cmd.Parameters.AddWithValue(n, v); await cmd.ExecuteNonQueryAsync(); }
        async Task<double> Poll(Guid h, Guid user)
        {
            var u = new NotifUser(h, user, true); await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options, u);
            var sw = Stopwatch.StartNew(); await new NotificationsService(db, u).UnreadCount(); return sw.Elapsed.TotalMilliseconds;
        }
        async Task<double> Median(Guid h, Guid user, string label)
        {
            await Poll(h, user); if (plans) { await Sql($"SELECT 'MARK {label}'"); await Poll(h, user); await Sql("SELECT 'MARK end'"); }
            var t = new List<double>(); for (var k = 0; k < 7; k++) t.Add(await Poll(h, user)); t.Sort(); return t[3];
        }
        foreach (var (code, idx, history) in new[] { ('d', 4, 1000), ('a', 1, 5000), ('b', 2, 100000), ('c', 3, 1000000) })
            foreach (var unread in new[] { 50, 500, 1000, 2500, 5000 })
            {
                if (unread >= history / 2) continue;
                var h = Guid.Parse($"00000000-0000-0000-0000-00000000000{code}"); var user = Guid.Parse($"50000000-0000-0000-000{idx}-{unread:D12}");
                await Sql(@"DELETE FROM ""NotificationReadMarks"" WHERE ""UserId"" = @u; DELETE FROM ""NotificationUnreadExceptions"" WHERE ""UserId"" = @u; DELETE FROM ""NotificationCompactionStates"" WHERE ""UserId"" = @u", ("u", user));
                var before = await Median(h, user, $"history {history} unread {unread} before");
                var u2 = new NotifUser(h, user, true); await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options, u2);
                var sw = Stopwatch.StartNew();
                var r = await new NotificationCompactor(db).CompactInScope(NotificationScope.For(db.Notifications.AsNoTracking(), false, h, u2.Has), user, 5000);
                var ms = sw.Elapsed.TotalMilliseconds;
                var after = await Median(h, user, $"history {history} unread {unread} after");
                _out.WriteLine($"SKIP history {history,8} unread {unread,5}: poll before {before,7:F1} ms, after {after,7:F1} ms (ratio {after / before:F2}), compaction {ms,7:F0} ms {r.Outcome} exceptions {r.ExceptionsTotal}");
            }
    }
}
