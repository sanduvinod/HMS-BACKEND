using System.Net;
using System.Text.Json;
using HMS.Application.Common.Interfaces;
using HMS.Application.Services;
using HMS.Infrastructure.Persistence;
using HMS.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace HMS.Tests;

[Collection("api")]
public sealed class ManagementListPagingTests
{
    private readonly TestEnvironment _env;
    public ManagementListPagingTests(TestEnvironment env) => _env = env;

    private sealed class FakeUser(Guid hospitalId, Guid userId) : ICurrentUserService
    {
        public Guid? UserId => userId;
        public string? Username => "own";
        public Guid? HospitalId => hospitalId;
        public bool IsPlatformAdmin => false;
        public bool Has(string permission) => false;
        public string? IpAddress => null;
    }

    private static async Task InsertAsync(NpgsqlConnection conn, string table, Dictionary<string, object> values)
    {
        var columns = new List<(string Name, string Type)>();
        await using (var cmd = new NpgsqlCommand("SELECT column_name, data_type FROM information_schema.columns WHERE table_name = @t AND is_nullable = 'NO' AND column_default IS NULL", conn))
        {
            cmd.Parameters.AddWithValue("t", table);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) columns.Add((r.GetString(0), r.GetString(1)));
        }
        foreach (var k in values.Keys) if (!columns.Any(c => c.Name == k)) columns.Add((k, ""));
        string Value((string Name, string Type) c) => values.ContainsKey(c.Name) ? "@" + c.Name : c.Type switch
        {
            "uuid" => "gen_random_uuid()", "boolean" => "false", "integer" or "bigint" or "smallint" or "numeric" => "0",
            "date" => "current_date", "jsonb" or "json" => "'{}'", var t when t.StartsWith("timestamp") => "now()", _ => "'x'",
        };
        var sql = $"INSERT INTO \"{table}\" ({string.Join(", ", columns.Select(c => $"\"{c.Name}\""))}) VALUES ({string.Join(", ", columns.Select(Value))})";
        await using var insert = new NpgsqlCommand(sql, conn);
        foreach (var (k, v) in values) insert.Parameters.AddWithValue(k, v);
        await insert.ExecuteNonQueryAsync();
    }

    private async Task<NpgsqlConnection> OpenAsync()
    {
        var conn = new NpgsqlConnection(_env.ConnectionString);
        await conn.OpenAsync();
        await using var replica = new NpgsqlCommand("SET session_replication_role = replica", conn);
        await replica.ExecuteNonQueryAsync();
        return conn;
    }

    private static JsonElement Parse(string body) => JsonDocument.Parse(body).RootElement.Clone();

    private static async Task<List<JsonElement>> AllPages(ApiClient c, string path, int pageSize)
    {
        var items = new List<JsonElement>(); var page = 1; int total;
        do
        {
            var (status, body) = await c.GetAsync($"{path}?paged=true&page={page}&pageSize={pageSize}");
            Assert.Equal(HttpStatusCode.OK, status);
            var root = Parse(body);
            total = root.GetProperty("totalCount").GetInt32();
            var got = root.GetProperty("items").EnumerateArray().ToList();
            Assert.True(got.Count <= pageSize);
            items.AddRange(got);
            page++;
            Assert.True(page < 50);
            if (got.Count == 0) break;
        } while (items.Count < total);
        return items;
    }

    private async Task CheckAsync(string path, ApiClient mine, ApiClient other, int expectedMine, int expectedOther, HashSet<Guid> idsMine, HashSet<Guid> idsOther, bool hasPayments)
    {
        var (status, body) = await mine.GetAsync($"{path}?page=1&pageSize=5");
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(JsonValueKind.Array, Parse(body).ValueKind);
        var whole = Parse(body).EnumerateArray().ToDictionary(e => e.GetProperty("id").GetGuid());
        Assert.Equal(expectedMine, whole.Count);

        foreach (var size in new[] { 7, 25, 100 })
        {
            var paged = await AllPages(mine, path, size);
            var ids = paged.Select(e => e.GetProperty("id").GetGuid()).ToList();
            Assert.Equal(expectedMine, ids.Count);
            Assert.Equal(ids.Count, ids.Distinct().Count());
            Assert.True(idsMine.SetEquals(ids));
            Assert.Empty(ids.Intersect(idsOther));
            var times = paged.Select(e => whole[e.GetProperty("id").GetGuid()]).Select(e => e.GetRawText()).ToList();
            foreach (var row in paged) Assert.Equal(whole[row.GetProperty("id").GetGuid()].GetRawText(), row.GetRawText());
            if (hasPayments) Assert.Contains(paged, e => e.GetProperty("payments").GetArrayLength() > 0);
        }
        var (_, capped) = await mine.GetAsync($"{path}?paged=true&pageSize=1000");
        Assert.Equal(100, Parse(capped).GetProperty("pageSize").GetInt32());
        var (_, beyond) = await mine.GetAsync($"{path}?paged=true&page=99&pageSize=25");
        Assert.Equal(0, Parse(beyond).GetProperty("items").GetArrayLength());
        Assert.Equal(expectedMine, Parse(beyond).GetProperty("totalCount").GetInt32());

        var theirs = await AllPages(other, path, 50);
        Assert.Equal(expectedOther, theirs.Count);
        Assert.True(idsOther.SetEquals(theirs.Select(e => e.GetProperty("id").GetGuid())));
    }

    [Fact]
    public async Task Doctor_earnings_pages_are_complete_ordered_and_stay_inside_the_hospital()
    {
        var a = await _env.CreateHospitalAsync("EarnA"); var b = await _env.CreateHospitalAsync("EarnB");
        var idsA = new HashSet<Guid>(); var idsB = new HashSet<Guid>();
        await using var conn = await OpenAsync();
        var baseTime = DateTime.UtcNow.AddDays(-5);
        async Task Seed(Guid hospital, int n, HashSet<Guid> into)
        {
            for (var i = 0; i < n; i++)
            {
                var id = Guid.NewGuid(); into.Add(id);
                await InsertAsync(conn, "DoctorEarnings", new()
                {
                    ["Id"] = id, ["HospitalId"] = hospital, ["EarningNumber"] = "DOC-" + i, ["SourceNumber"] = "BILL-" + i + hospital.ToString("N")[..3], ["Total"] = 100m,
                    ["CreatedAtUtc"] = baseTime.AddMinutes(i / 3), ["IsDeleted"] = false,
                });
                if (i % 2 == 0)
                    await InsertAsync(conn, "OperationsPayments", new() { ["Id"] = Guid.NewGuid(), ["HospitalId"] = hospital, ["DoctorEarningId"] = id, ["Amount"] = 10m, ["IsDeleted"] = false });
            }
        }
        await Seed(a.HospitalId, 55, idsA); await Seed(b.HospitalId, 8, idsB);
        await CheckAsync("/api/v1/doctor-payments", a.Admin, b.Admin, 55, 8, idsA, idsB, true);
    }

    [Fact]
    public async Task Work_task_pages_are_complete_ordered_inside_the_hospital_and_an_employee_only_pages_their_own_tasks()
    {
        var a = await _env.CreateHospitalAsync("TaskA"); var b = await _env.CreateHospitalAsync("TaskB");
        var idsA = new HashSet<Guid>(); var idsB = new HashSet<Guid>();
        var employee = Guid.NewGuid(); var user = Guid.NewGuid(); var own = new HashSet<Guid>();
        await using var conn = await OpenAsync();
        var baseTime = DateTime.UtcNow.AddDays(-5);
        await InsertAsync(conn, "Employees", new() { ["Id"] = employee, ["HospitalId"] = a.HospitalId, ["UserId"] = user, ["IsActive"] = true, ["IsDeleted"] = false,
            ["NationalId"] = "123456789012", ["PanNumber"] = "ABCDE1234F", ["BankName"] = "Bank", ["BankAccountNumber"] = "123456789012", ["BankIfsc"] = "ABCD0123456" });
        async Task Seed(Guid hospital, int n, HashSet<Guid> into)
        {
            for (var i = 0; i < n; i++)
            {
                var id = Guid.NewGuid(); into.Add(id);
                var mine = hospital == a.HospitalId && i % 4 == 0;
                if (mine) own.Add(id);
                await InsertAsync(conn, "WorkTasks", new()
                {
                    ["Id"] = id, ["HospitalId"] = hospital, ["TaskNumber"] = "WORK-" + i, ["EmployeeId"] = mine ? employee : Guid.NewGuid(),
                    ["CreatedAtUtc"] = baseTime.AddMinutes(i / 3), ["IsDeleted"] = false,
                });
            }
        }
        await Seed(a.HospitalId, 58, idsA); await Seed(b.HospitalId, 7, idsB);
        await CheckAsync("/api/v1/work-tasks", a.Admin, b.Admin, 58, 7, idsA, idsB, false);

        var seen = new List<Guid>();
        for (var page = 1; page < 10; page++)
        {
            var u = new FakeUser(a.HospitalId, user);
            await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_env.ConnectionString).Options, u);
            var result = await new WorkTasksService(db, u, null!).GetTaskPage(page, 5);
            Assert.Equal(own.Count, result.TotalCount);
            seen.AddRange(result.Items.Select(t => t.Id));
        }
        Assert.True(own.SetEquals(seen));
        var stranger = new FakeUser(a.HospitalId, Guid.NewGuid());
        await using var db2 = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_env.ConnectionString).Options, stranger);
        var none = await new WorkTasksService(db2, stranger, null!).GetTaskPage(1, 25);
        Assert.Empty(none.Items); Assert.Equal(0, none.TotalCount);
    }
}
