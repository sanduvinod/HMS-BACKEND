using System.Net;
using System.Text.Json;
using HMS.Tests.Infrastructure;
using Npgsql;
using Xunit;

namespace HMS.Tests;

[Collection("api")]
public sealed class PrescriptionPagingTests
{
    private const string Path = "/api/v1/pharmacy/prescriptions";
    private readonly TestEnvironment _env;
    public PrescriptionPagingTests(TestEnvironment env) => _env = env;

    private sealed record Data(SeededHospital A, SeededHospital B, Guid PatientA, HashSet<Guid> IdsA, HashSet<Guid> IdsB);

    private async Task<Data> SeedAsync()
    {
        var a = await _env.CreateHospitalAsync("RxA");
        var b = await _env.CreateHospitalAsync("RxB");
        var patient = Guid.NewGuid();
        var idsA = new HashSet<Guid>(); var idsB = new HashSet<Guid>();
        await using var conn = new NpgsqlConnection(_env.ConnectionString);
        await conn.OpenAsync();
        await using (var replica = new NpgsqlCommand("SET session_replication_role = replica", conn)) await replica.ExecuteNonQueryAsync();
        var baseTime = DateTime.UtcNow.AddDays(-5);

        async Task Rx(Guid hospital, Guid patientId, int i, string status, HashSet<Guid> into)
        {
            var id = Guid.NewGuid(); into.Add(id);
            await using (var cmd = new NpgsqlCommand(@"INSERT INTO ""Prescriptions"" (""Id"",""HospitalId"",""PrescriptionNumber"",""PatientId"",""PatientName"",""DoctorName"",""PrescriptionDate"",""TotalAmount"",""AmountReceived"",""IsExternalPharmacy"",""Status"",""CreatedAtUtc"",""UpdatedAtUtc"",""IsDeleted"")
                VALUES (@id,@h,@num,@p,'Patient','Doctor',current_date,10,false,false,@s,@c,now(),false)", conn))
            {
                cmd.Parameters.AddWithValue("id", id); cmd.Parameters.AddWithValue("h", hospital); cmd.Parameters.AddWithValue("num", "RX-" + i + "-" + hospital.ToString("N")[..4]);
                cmd.Parameters.AddWithValue("p", patientId); cmd.Parameters.AddWithValue("s", status);
                cmd.Parameters.AddWithValue("c", baseTime.AddMinutes(i / 3));
                await cmd.ExecuteNonQueryAsync();
            }
            for (var k = 0; k < 2; k++)
            {
                await using var item = new NpgsqlCommand(@"INSERT INTO ""PrescriptionItems"" (""Id"",""PrescriptionId"",""MedicineName"",""Dose"",""Form"",""Route"",""Frequency"",""Duration"",""Quantity"",""DispensedQuantity"",""UnitPrice"",""LineTotal"")
                    VALUES (gen_random_uuid(),@id,@m,'1','Tab','Oral','BD','5d',10,0,1,10)", conn);
                item.Parameters.AddWithValue("id", id); item.Parameters.AddWithValue("m", "Med " + k);
                await item.ExecuteNonQueryAsync();
            }
        }
        for (var i = 0; i < 70; i++) await Rx(a.HospitalId, i % 4 == 0 ? patient : Guid.NewGuid(), i, i % 5 == 0 ? "Dispensed" : "Prescribed", idsA);
        for (var i = 0; i < 12; i++) await Rx(b.HospitalId, patient, i, "Prescribed", idsB);
        return new Data(a, b, patient, idsA, idsB);
    }

    private static JsonElement Parse(string body) => JsonDocument.Parse(body).RootElement.Clone();

    private static async Task<List<JsonElement>> AllPages(ApiClient c, string query, int pageSize)
    {
        var items = new List<JsonElement>(); var page = 1; int total;
        do
        {
            var (status, body) = await c.GetAsync($"{Path}?{query}{(query.Length > 0 ? "&" : "")}paged=true&page={page}&pageSize={pageSize}");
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

    [Fact]
    public async Task Without_paged_the_whole_list_is_still_a_plain_array()
    {
        var d = await SeedAsync();
        var (status, body) = await d.A.Admin.GetAsync($"{Path}?page=1&pageSize=5");
        Assert.Equal(HttpStatusCode.OK, status);
        var root = Parse(body);
        Assert.Equal(JsonValueKind.Array, root.ValueKind);
        Assert.Equal(70, root.GetArrayLength());
    }

    [Fact]
    public async Task Pages_together_equal_the_whole_list_newest_first_with_items_and_without_another_hospital()
    {
        var d = await SeedAsync();
        var whole = Parse((await d.A.Admin.GetAsync(Path)).Body).EnumerateArray().ToDictionary(e => e.GetProperty("id").GetGuid());
        foreach (var size in new[] { 7, 25, 100 })
        {
            var paged = await AllPages(d.A.Admin, "", size);
            var ids = paged.Select(e => e.GetProperty("id").GetGuid()).ToList();
            Assert.Equal(70, ids.Count);
            Assert.Equal(ids.Count, ids.Distinct().Count());
            Assert.True(d.IdsA.SetEquals(ids));
            Assert.Empty(ids.Intersect(d.IdsB));
            var times = paged.Select(e => e.GetProperty("createdAtUtc").GetDateTime()).ToList();
            Assert.True(times.Zip(times.Skip(1), (x, y) => x >= y).All(ok => ok), "newest first");
            foreach (var row in paged)
                Assert.Equal(whole[row.GetProperty("id").GetGuid()].GetRawText(), row.GetRawText());
            Assert.All(paged, e => Assert.Equal(2, e.GetProperty("items").GetArrayLength()));
        }
        var (_, first) = await d.A.Admin.GetAsync($"{Path}?paged=true&pageSize=1000");
        Assert.Equal(100, Parse(first).GetProperty("pageSize").GetInt32());
        var (_, beyond) = await d.A.Admin.GetAsync($"{Path}?paged=true&page=99&pageSize=25");
        Assert.Equal(0, Parse(beyond).GetProperty("items").GetArrayLength());
        Assert.Equal(70, Parse(beyond).GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Pages_respect_the_status_and_patient_filters_and_stay_inside_the_hospital()
    {
        var d = await SeedAsync();
        var dispensed = await AllPages(d.A.Admin, "status=dispensed", 10);
        Assert.Equal(14, dispensed.Count);
        Assert.All(dispensed, e => Assert.Equal("Dispensed", e.GetProperty("status").GetString()));

        var mine = await AllPages(d.A.Admin, $"patientId={d.PatientA}", 10);
        Assert.Equal(18, mine.Count);
        Assert.All(mine, e => Assert.True(d.IdsA.Contains(e.GetProperty("id").GetGuid())));

        var other = await AllPages(d.B.Admin, $"patientId={d.PatientA}", 50);
        Assert.Equal(12, other.Count);
        Assert.True(d.IdsB.SetEquals(other.Select(e => e.GetProperty("id").GetGuid())));
    }
}
