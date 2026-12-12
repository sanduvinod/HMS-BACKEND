using System.Security.Cryptography;
using System.Text;
using HMS.Application.Common.Interfaces;
using HMS.Tests.Infrastructure;
using HMS.Application.Services;
using HMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace HMS.Tests;

public sealed class RestoreFingerprintTests
{
    private readonly Xunit.Abstractions.ITestOutputHelper _out;
    public RestoreFingerprintTests(Xunit.Abstractions.ITestOutputHelper output) => _out = output;

    private sealed class Caller(Guid id, Guid hospital, int index) : ICurrentUserService
    {
        public Guid? UserId => id; public string? Username => "fp"; public Guid? HospitalId => hospital; public bool IsPlatformAdmin => false;
        public bool Has(string p) => index <= 6 ? p == HMS.Application.Security.Permissions.NotificationsAll
            : index % 6 == 0 ? p == HMS.Application.Security.Permissions.PatientsRead
            : p is HMS.Application.Security.Permissions.PatientsRead or HMS.Application.Security.Permissions.AppointmentsRead;
        public string? IpAddress => null;
    }

    private static string Md5(string s) => Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(s))).ToLowerInvariant();

    [Fact]
    public async Task Print_application_fingerprint()
    {
        var cs = Environment.GetEnvironmentVariable("HMS_FP_DB"); var outPath = Environment.GetEnvironmentVariable("HMS_FP_OUT");
        if (string.IsNullOrEmpty(cs) || string.IsNullOrEmpty(outPath)) return;
        var users = new List<(Guid Id, Guid Hospital, int Index)>();
        await using (var c = new NpgsqlConnection(cs))
        {
            await c.OpenAsync();
            await using var cmd = new NpgsqlCommand(@"SELECT ""Id"", ""HospitalId"", split_part(""Username"", '-', 3)::int FROM ""Users"" WHERE ""Username"" LIKE 'load-%' ORDER BY ""Id""", c);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) users.Add((r.GetGuid(0), r.GetGuid(1), r.GetInt32(2)));
        }
        var lines = new List<string>();
        foreach (var (id, hospital, index) in users)
        {
            var caller = new Caller(id, hospital, index);
            await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(cs).Options, caller);
            var svc = new NotificationsService(db, caller);
            var count = await svc.UnreadCount();
            var all = await svc.List(false, null, 30); var unread = await svc.List(true, null, 30);
            lines.Add($"{id}\t{hospital}\t{count}\t{all.UnreadCount}\t{Md5(string.Join(",", all.Items.Select(i => $"{i.Id}:{(i.Read ? 'R' : 'U')}")))}\t{Md5(string.Join(",", unread.Items.Select(i => i.Id)))}");
        }
        File.WriteAllLines(outPath, lines);
    }

    [Fact]
    public async Task Open_transaction_across_mark_all_keeps_the_notification_unread()
    {
        var cs = Environment.GetEnvironmentVariable("HMS_FP_DB");
        if (string.IsNullOrEmpty(cs) || Environment.GetEnvironmentVariable("HMS_FP_GUARD") != "1") return;
        var sample = new (int Hospital, int Index)[] { (1, 1), (2, 2), (3, 7), (4, 12), (5, 13), (6, 30), (7, 36), (8, 59) };
        var wrong = 0;
        foreach (var (h, i) in sample)
        {
            Guid uid, hid; long xBefore = -1;
            await using (var c = new NpgsqlConnection(cs))
            {
                await c.OpenAsync();
                await using var q = new NpgsqlCommand($@"SELECT ""Id"", ""HospitalId"" FROM ""Users"" WHERE ""Username"" = 'load-{h}-{i}'", c);
                await using var r = await q.ExecuteReaderAsync(); await r.ReadAsync(); uid = r.GetGuid(0); hid = r.GetGuid(1);
            }
            async Task<object?> Scalar(string sql) { await using var c = new NpgsqlConnection(cs); await c.OpenAsync(); await using var cmd = new NpgsqlCommand(sql, c); return await cmd.ExecuteScalarAsync(); }
            xBefore = Convert.ToInt64(await Scalar($@"SELECT coalesce(max(""ReadUpToXid""), -1) FROM ""NotificationReadMarks"" WHERE ""UserId"" = '{uid}'"));
            var nid = Guid.NewGuid();
            await using var a = new NpgsqlConnection(cs); await a.OpenAsync(); await using var tx = await a.BeginTransactionAsync();
            await using (var ins = new NpgsqlCommand(@"INSERT INTO ""Notifications"" (""Id"",""HospitalId"",""MenuKey"",""Module"",""Title"",""Message"",""CreatedAtUtc"") VALUES (@id,@h,'directory','Module','guard','guard',@t) RETURNING ""CreatedXid""", a, tx))
            {
                ins.Parameters.AddWithValue("id", nid); ins.Parameters.AddWithValue("h", hid); ins.Parameters.AddWithValue("t", DateTime.UtcNow);
                var nx = (long)(await ins.ExecuteScalarAsync())!;
                await Task.Delay(300);
                var caller = new Caller(uid, hid, i); await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(cs).Options, caller);
                var svc = new NotificationsService(db, caller);
                await svc.MarkRead(new MarkNotificationsReadRequest { All = true });
                await tx.CommitAsync();
                var xAfter = Convert.ToInt64(await Scalar($@"SELECT coalesce(max(""ReadUpToXid""), -1) FROM ""NotificationReadMarks"" WHERE ""UserId"" = '{uid}'"));
                await using var db2 = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(cs).Options, caller);
                var unread = await new NotificationsService(db2, caller).List(true, null, 30);
                var stillUnread = unread.Items.Any(x => x.Id == nid);
                if (!stillUnread) wrong++;
                _out.WriteLine($"GUARD load-{h}-{i}: mark X before {xBefore} after {xAfter}; open-transaction notification xid {nx}; stays unread after commit: {stillUnread}");
            }
        }
        _out.WriteLine($"GUARD result: {wrong} of {sample.Length} notifications were wrongly treated as read");
    }

    [Fact]
    public async Task Migrate_scratch_database_to_target()
    {
        var cs = Environment.GetEnvironmentVariable("HMS_MIG_DB"); var target = Environment.GetEnvironmentVariable("HMS_MIG_TARGET");
        if (string.IsNullOrEmpty(cs) || string.IsNullOrEmpty(target)) return;
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(cs).Options, new NoUser());
        await Microsoft.EntityFrameworkCore.Infrastructure.AccessorExtensions.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>(db).MigrateAsync(target == "latest" ? null : target);
        _out.WriteLine($"MIGRATED to {target}");
    }

    [Fact]
    public async Task Workload_press_or_create()
    {
        var cs = Environment.GetEnvironmentVariable("HMS_FP_DB"); var mode = Environment.GetEnvironmentVariable("HMS_FP_WORK");
        if (string.IsNullOrEmpty(cs) || string.IsNullOrEmpty(mode)) return;
        var users = new List<(Guid Id, Guid Hospital, int Index)>();
        await using (var c = new NpgsqlConnection(cs))
        {
            await c.OpenAsync();
            await using var cmd = new NpgsqlCommand(@"SELECT ""Id"", ""HospitalId"", split_part(""Username"", '-', 3)::int FROM ""Users"" WHERE ""Username"" LIKE 'load-%' ORDER BY ""Id""", c);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) users.Add((r.GetGuid(0), r.GetGuid(1), r.GetInt32(2)));
        }
        if (mode == "press")
        {
            foreach (var (id, hospital, index) in users.Where(u => u.Index % 4 == 0))
            {
                var caller = new Caller(id, hospital, index);
                await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(cs).Options, caller);
                await new NotificationsService(db, caller).MarkRead(new MarkNotificationsReadRequest { All = true });
            }
            _out.WriteLine($"WORK pressed Mark all for {users.Count(u => u.Index % 4 == 0)} users");
        }
        else
        {
            await using var c = new NpgsqlConnection(cs); await c.OpenAsync();
            var n = 0;
            foreach (var h in users.Select(u => u.Hospital).Distinct())
                foreach (var key in new[] { "directory", "appointments" })
                    for (var k = 0; k < 2; k++)
                    {
                        await using var ins = new NpgsqlCommand(@"INSERT INTO ""Notifications"" (""Id"",""HospitalId"",""MenuKey"",""Module"",""Title"",""Message"",""CreatedAtUtc"") VALUES (@id,@h,@k,'Module','work','work',@t)", c);
                        ins.Parameters.AddWithValue("id", Guid.NewGuid()); ins.Parameters.AddWithValue("h", h); ins.Parameters.AddWithValue("k", key); ins.Parameters.AddWithValue("t", DateTime.UtcNow);
                        await ins.ExecuteNonQueryAsync(); n++;
                    }
            _out.WriteLine($"WORK created {n} notifications");
        }
    }

    [Fact]
    public async Task Compaction_sweep_reports_outcomes()
    {
        var cs = Environment.GetEnvironmentVariable("HMS_FP_DB");
        if (string.IsNullOrEmpty(cs) || Environment.GetEnvironmentVariable("HMS_FP_SWEEP") != "1") return;
        var ids = new List<Guid>();
        await using (var c = new NpgsqlConnection(cs))
        {
            await c.OpenAsync();
            await using var cmd = new NpgsqlCommand(@"SELECT ""Id"" FROM ""Users"" WHERE ""Username"" LIKE 'load-%' ORDER BY ""Id""", c);
            await using var r = await cmd.ExecuteReaderAsync(); while (await r.ReadAsync()) ids.Add(r.GetGuid(0));
        }
        var outcomes = new SortedDictionary<string, int>(); long added = 0, removed = 0;
        foreach (var id in ids)
        {
            await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(cs).Options, new NoUser());
            var res = await new NotificationCompactor(db).CompactUser(id, 5000);
            outcomes[res.Outcome] = outcomes.GetValueOrDefault(res.Outcome) + 1; added += res.ExceptionsAdded; removed += res.ExceptionsRemoved;
        }
        _out.WriteLine($"SWEEP outcomes: {string.Join(", ", outcomes.Select(k => $"{k.Key}={k.Value}"))}; exception rows added {added}, removed {removed}");
    }
}
