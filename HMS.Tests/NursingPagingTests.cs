using System.Net;
using System.Text.Json;
using HMS.Tests.Infrastructure;
using Npgsql;
using Xunit;

namespace HMS.Tests;

[Collection("api")]
public sealed class NursingPagingTests
{
    private readonly TestEnvironment _env;
    public NursingPagingTests(TestEnvironment env) => _env = env;

    private sealed record Data(SeededHospital A, SeededHospital B, Guid Adm1, Guid Adm2, HashSet<Guid> EntryIdsA, HashSet<Guid> EntryIdsB, HashSet<Guid> TaskIdsA);

    private async Task<Data> SeedAsync()
    {
        var a = await _env.CreateHospitalAsync("NursA");
        var b = await _env.CreateHospitalAsync("NursB");
        var adm1 = Guid.NewGuid(); var adm2 = Guid.NewGuid();
        var entriesA = new HashSet<Guid>(); var entriesB = new HashSet<Guid>(); var tasksA = new HashSet<Guid>();
        await using var conn = new NpgsqlConnection(_env.ConnectionString);
        await conn.OpenAsync();
        await using (var replica = new NpgsqlCommand("SET session_replication_role = replica", conn)) await replica.ExecuteNonQueryAsync();
        var baseTime = DateTime.UtcNow.AddDays(-3);

        async Task Entry(Guid hospital, Guid admission, int i, HashSet<Guid> into)
        {
            var id = Guid.NewGuid(); into.Add(id);
            await using var cmd = new NpgsqlCommand(@"INSERT INTO ""NursingEntries"" (""Id"",""HospitalId"",""AdmissionId"",""NurseEmployeeId"",""NurseName"",""Kind"",""Text"",""RecordedAtUtc"",""CreatedAtUtc"",""UpdatedAtUtc"",""IsDeleted"")
                VALUES (@id,@h,@a,@n,'Nurse','Vitals',@t,@r,now(),now(),false)", conn);
            cmd.Parameters.AddWithValue("id", id); cmd.Parameters.AddWithValue("h", hospital); cmd.Parameters.AddWithValue("a", admission);
            cmd.Parameters.AddWithValue("n", Guid.NewGuid()); cmd.Parameters.AddWithValue("t", "entry " + i);
            cmd.Parameters.AddWithValue("r", baseTime.AddMinutes(i / 3));
            await cmd.ExecuteNonQueryAsync();
        }
        for (var i = 0; i < 130; i++) await Entry(a.HospitalId, i % 4 == 0 ? adm2 : adm1, i, entriesA);
        for (var i = 0; i < 20; i++) await Entry(b.HospitalId, adm1, i, entriesB);

        async Task Task_(Guid hospital, Guid admission, int i, bool done, HashSet<Guid>? into)
        {
            var id = Guid.NewGuid(); into?.Add(id);
            await using var cmd = new NpgsqlCommand(@"INSERT INTO ""CareTasks"" (""Id"",""HospitalId"",""AdmissionId"",""Name"",""AssigneeEmployeeId"",""AssigneeName"",""Priority"",""DueAtUtc"",""Done"",""CreatedAtUtc"",""UpdatedAtUtc"",""IsDeleted"")
                VALUES (@id,@h,@a,@name,gen_random_uuid(),'Nurse','Routine',@due,@done,now(),now(),false)", conn);
            cmd.Parameters.AddWithValue("id", id); cmd.Parameters.AddWithValue("h", hospital); cmd.Parameters.AddWithValue("a", admission);
            cmd.Parameters.AddWithValue("name", "task " + i); cmd.Parameters.AddWithValue("due", baseTime.AddHours(i / 2)); cmd.Parameters.AddWithValue("done", done);
            await cmd.ExecuteNonQueryAsync();
        }
        for (var i = 0; i < 60; i++) await Task_(a.HospitalId, i % 3 == 0 ? adm2 : adm1, i, i % 5 == 0, tasksA);
        for (var i = 0; i < 10; i++) await Task_(b.HospitalId, adm1, i, false, null);
        return new Data(a, b, adm1, adm2, entriesA, entriesB, tasksA);
    }

    private static JsonElement Parse(string body) => JsonDocument.Parse(body).RootElement.Clone();

    private static async Task<List<JsonElement>> AllPages(ApiClient c, string path, int pageSize, Action<JsonElement>? each = null)
    {
        var items = new List<JsonElement>(); var page = 1; int total;
        do
        {
            var (status, body) = await c.GetAsync($"{path}{(path.Contains('?') ? "&" : "?")}paged=true&page={page}&pageSize={pageSize}");
            Assert.Equal(HttpStatusCode.OK, status);
            var root = Parse(body);
            each?.Invoke(root);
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

    [Fact]
    public async Task Entries_without_paged_still_return_the_whole_list_as_a_plain_array()
    {
        var d = await SeedAsync();
        var (status, body) = await d.A.Admin.GetAsync("/api/v1/nursing/entries?page=1&pageSize=5");
        Assert.Equal(HttpStatusCode.OK, status);
        var root = Parse(body);
        Assert.Equal(JsonValueKind.Array, root.ValueKind);
        Assert.Equal(130, root.GetArrayLength());
    }

    [Fact]
    public async Task Entry_pages_together_equal_the_whole_list_without_repeats_or_gaps_and_never_include_another_hospital()
    {
        var d = await SeedAsync();
        var whole = Parse((await d.A.Admin.GetAsync("/api/v1/nursing/entries")).Body).EnumerateArray().Select(e => e.GetProperty("id").GetGuid()).ToList();
        foreach (var size in new[] { 7, 25, 100 })
        {
            var paged = await AllPages(d.A.Admin, "/api/v1/nursing/entries", size);
            var ids = paged.Select(e => e.GetProperty("id").GetGuid()).ToList();
            Assert.Equal(130, ids.Count);
            Assert.Equal(ids.Count, ids.Distinct().Count());
            Assert.True(d.EntryIdsA.SetEquals(ids));
            Assert.Empty(ids.Intersect(d.EntryIdsB));
            Assert.True(whole.OrderBy(x => x).SequenceEqual(ids.OrderBy(x => x)));
            var times = paged.Select(e => e.GetProperty("recordedAtUtc").GetDateTime()).ToList();
            Assert.True(times.Zip(times.Skip(1), (x, y) => x >= y).All(ok => ok), "newest first");
        }
        var (_, first) = await d.A.Admin.GetAsync("/api/v1/nursing/entries?paged=true&page=1&pageSize=1000");
        Assert.Equal(100, Parse(first).GetProperty("pageSize").GetInt32());
        var (_, beyond) = await d.A.Admin.GetAsync("/api/v1/nursing/entries?paged=true&page=99&pageSize=25");
        Assert.Equal(0, Parse(beyond).GetProperty("items").GetArrayLength());
        Assert.Equal(130, Parse(beyond).GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Entry_pages_respect_the_admission_and_date_filters()
    {
        var d = await SeedAsync();
        var expectedAdm2 = 33;
        var admRows = await AllPages(d.A.Admin, $"/api/v1/nursing/entries?admissionId={d.Adm2}", 10);
        Assert.Equal(expectedAdm2, admRows.Count);
        Assert.All(admRows, e => Assert.Equal(d.Adm2, e.GetProperty("admissionId").GetGuid()));

        var future = DateOnly.FromDateTime(DateTime.Now.AddDays(2)).ToString("yyyy-MM-dd");
        var (_, none) = await d.A.Admin.GetAsync($"/api/v1/nursing/entries?paged=true&from={future}");
        Assert.Equal(0, Parse(none).GetProperty("totalCount").GetInt32());
        var past = DateOnly.FromDateTime(DateTime.Now.AddDays(-30)).ToString("yyyy-MM-dd");
        var (_, all) = await d.A.Admin.GetAsync($"/api/v1/nursing/entries?paged=true&from={past}&to={future}");
        Assert.Equal(130, Parse(all).GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Another_hospital_cannot_read_these_entries_even_with_the_same_admission_id()
    {
        var d = await SeedAsync();
        var rows = await AllPages(d.B.Admin, $"/api/v1/nursing/entries?admissionId={d.Adm1}", 50);
        Assert.Equal(20, rows.Count);
        Assert.True(d.EntryIdsB.SetEquals(rows.Select(e => e.GetProperty("id").GetGuid())));
    }

    [Fact]
    public async Task Task_pages_equal_the_whole_list_in_the_same_order_and_report_the_open_count()
    {
        var d = await SeedAsync();
        var wholeBody = Parse((await d.A.Admin.GetAsync("/api/v1/nursing/tasks")).Body);
        Assert.Equal(JsonValueKind.Array, wholeBody.ValueKind);
        var whole = wholeBody.EnumerateArray().ToList();
        Assert.Equal(60, whole.Count);

        var openSeen = new List<int>();
        var paged = await AllPages(d.A.Admin, "/api/v1/nursing/tasks", 8, root => openSeen.Add(root.GetProperty("openCount").GetInt32()));
        var ids = paged.Select(t => t.GetProperty("id").GetGuid()).ToList();
        Assert.Equal(60, ids.Count);
        Assert.Equal(60, ids.Distinct().Count());
        Assert.True(d.TaskIdsA.SetEquals(ids));
        Assert.All(openSeen, n => Assert.Equal(48, n));
        var done = paged.Select(t => t.GetProperty("done").GetBoolean()).ToList();
        Assert.True(done.Zip(done.Skip(1), (x, y) => !x || y).All(ok => ok), "open tasks come first");
        var key = (JsonElement t) => (t.GetProperty("done").GetBoolean(), t.GetProperty("dueAtUtc").GetDateTime());
        Assert.True(whole.Select(key).SequenceEqual(paged.Select(key)));

        var open = await AllPages(d.A.Admin, "/api/v1/nursing/tasks?done=false", 20);
        Assert.Equal(48, open.Count);
        var finished = await AllPages(d.A.Admin, "/api/v1/nursing/tasks?done=true", 20);
        Assert.Equal(12, finished.Count);
    }

    [Fact]
    public async Task The_paged_queries_can_use_the_new_indexes()
    {
        await using var conn = new NpgsqlConnection(_env.ConnectionString);
        await conn.OpenAsync();
        async Task<string> Plan(string sql)
        {
            await using (var off = new NpgsqlCommand("SET enable_seqscan = off; SET enable_bitmapscan = off; SET enable_sort = off", conn)) await off.ExecuteNonQueryAsync();
            await using var cmd = new NpgsqlCommand("EXPLAIN " + sql, conn);
            var text = new System.Text.StringBuilder();
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) text.AppendLine(r.GetString(0));
            return text.ToString();
        }
        Assert.Contains("IX_NursingEntries_HospitalId_RecordedAtUtc_Id", await Plan(
            "SELECT \"Id\" FROM \"NursingEntries\" WHERE \"HospitalId\" = '11111111-1111-1111-1111-111111111111' AND NOT \"IsDeleted\" ORDER BY \"RecordedAtUtc\" DESC, \"Id\" LIMIT 25"));
        Assert.Contains("IX_CareTasks_HospitalId_Done_DueAtUtc_Id", await Plan(
            "SELECT \"Id\" FROM \"CareTasks\" WHERE \"HospitalId\" = '11111111-1111-1111-1111-111111111111' AND NOT \"IsDeleted\" ORDER BY \"Done\", \"DueAtUtc\", \"Id\" LIMIT 25"));
        Assert.Equal(2L, await new NpgsqlCommand(
            "SELECT count(*) FROM pg_index i JOIN pg_class c ON c.oid = i.indexrelid WHERE i.indisvalid AND c.relname IN ('IX_NursingEntries_HospitalId_RecordedAtUtc_Id','IX_CareTasks_HospitalId_Done_DueAtUtc_Id')", conn).ExecuteScalarAsync());
    }
}
