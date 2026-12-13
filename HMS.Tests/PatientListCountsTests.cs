using System.Text.Json;
using HMS.Application.DTOs;
using HMS.Infrastructure.Persistence;
using HMS.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace HMS.Tests;

[Collection("api")]
public sealed class PatientListCountsTests
{
    private readonly TestEnvironment _env;
    public PatientListCountsTests(TestEnvironment env) => _env = env;

    private sealed record Seeded(SeededHospital Hospital, SeededHospital Other);

    private static readonly string[] Cities = { "Pune", "Mumbai", "Nagpur", "Delhi" };
    private static readonly string[] Genders = { "Male", "Female", "Other" };
    private static readonly string[] Names = { "Anita Sharma", "Ravi Patel", "Sunita Rao", "Amit Verma", "Meera Nair", "Zed Quark" };

    private async Task<Seeded> SeedAsync()
    {
        var h = await _env.CreateHospitalAsync("Counts");
        var other = await _env.CreateHospitalAsync("CountsOther");
        foreach (var (client, label) in new[] { (h.Admin, "A"), (other.Admin, "B") })
        {
            for (var i = 0; i < 18; i++)
            {
                var (status, body) = await client.SendAsync(HttpMethod.Post, "/api/v1/patients", new
                {
                    fullName = $"{Names[i % Names.Length]} {label}{i}", title = "Mr.", gender = Genders[i % 3], age = 20 + i,
                    phone = "98" + Random.Shared.NextInt64(10000000, 99999999), city = Cities[i % Cities.Length],
                });
                Assert.True(status is System.Net.HttpStatusCode.Created or System.Net.HttpStatusCode.OK, body);
            }
        }
        await using var conn = new NpgsqlConnection(_env.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(@"
            UPDATE ""Patients"" SET ""RegisteredDate"" = current_date - (abs(hashtext(""Id""::text)) % 40)::int WHERE ""HospitalId"" IN (@a, @b);
            UPDATE ""Patients"" SET ""Gender"" = 'female ' WHERE ""Id"" = (SELECT ""Id"" FROM ""Patients"" WHERE ""HospitalId"" = @a AND ""Gender"" = 'Female' ORDER BY ""Uhid"" LIMIT 1);", conn);
        cmd.Parameters.AddWithValue("a", h.HospitalId);
        cmd.Parameters.AddWithValue("b", other.HospitalId);
        await cmd.ExecuteNonQueryAsync();
        return new Seeded(h, other);
    }

    private async Task<(int TotalAll, int Period, int Total, Dictionary<string, int> Genders, List<Guid> Ids)> OriginalAsync(Guid hospital, PatientListQuery r)
    {
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_env.ConnectionString).Options, new NoUser());
        var all = db.Patients.IgnoreQueryFilters().Where(p => !p.IsDeleted && p.HospitalId == hospital);
        var totalAll = await all.CountAsync();
        var dated = all;
        if (r.From is DateOnly from) dated = dated.Where(p => p.RegisteredDate >= from);
        if (r.To is DateOnly to) dated = dated.Where(p => p.RegisteredDate <= to);
        var period = await dated.CountAsync();
        var searched = dated;
        if (!string.IsNullOrWhiteSpace(r.Search))
        {
            var q = r.Search.Trim().ToLower();
            searched = searched.Where(p => p.Uhid.ToLower().Contains(q) || p.FullName.ToLower().Contains(q) || p.Phone.Contains(q) || (p.City != null && p.City.ToLower().Contains(q)));
        }
        var rows = await searched.GroupBy(p => p.Gender).Select(g => new { g.Key, Count = g.Count() }).ToListAsync();
        var genders = rows.GroupBy(x => (x.Key ?? "").Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Count), StringComparer.OrdinalIgnoreCase);
        var query = searched;
        if (!string.IsNullOrWhiteSpace(r.Gender))
        {
            var g = r.Gender.Trim().ToLower();
            query = query.Where(p => p.Gender.ToLower() == g);
        }
        var total = await query.CountAsync();
        var desc = !string.Equals(r.SortOrder, "asc", StringComparison.OrdinalIgnoreCase);
        IOrderedQueryable<HMS.Domain.Entities.Patient> ordered = (r.SortBy ?? "registered").Trim().ToLowerInvariant() switch
        {
            "name" => desc ? query.OrderByDescending(p => p.FullName) : query.OrderBy(p => p.FullName),
            "uhid" => desc ? query.OrderByDescending(p => p.Uhid) : query.OrderBy(p => p.Uhid),
            "phone" => desc ? query.OrderByDescending(p => p.Phone) : query.OrderBy(p => p.Phone),
            "city" => desc ? query.OrderByDescending(p => p.City) : query.OrderBy(p => p.City),
            _ => desc ? query.OrderByDescending(p => p.CreatedAtUtc) : query.OrderBy(p => p.CreatedAtUtc),
        };
        var page = Math.Max(r.Page, 1); var size = Math.Clamp(r.PageSize, 1, 100);
        var ids = await ordered.ThenBy(p => p.Id).Skip((page - 1) * size).Take(size).Select(p => p.Id).ToListAsync();
        return (totalAll, period, total, genders, ids);
    }

    private static string Qs(PatientListQuery r)
    {
        var parts = new List<string> { $"page={r.Page}", $"pageSize={r.PageSize}" };
        if (r.Search != null) parts.Add("search=" + Uri.EscapeDataString(r.Search));
        if (r.Gender != null) parts.Add("gender=" + Uri.EscapeDataString(r.Gender));
        if (r.From != null) parts.Add("from=" + r.From.Value.ToString("yyyy-MM-dd"));
        if (r.To != null) parts.Add("to=" + r.To.Value.ToString("yyyy-MM-dd"));
        if (r.SortBy != null) parts.Add("sortBy=" + r.SortBy);
        if (r.SortOrder != null) parts.Add("sortOrder=" + r.SortOrder);
        return "/api/v1/patients?" + string.Join("&", parts);
    }

    [Fact]
    public async Task Counts_items_and_gender_split_equal_the_original_method_for_every_filter_combination()
    {
        var s = await SeedAsync();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var searches = new string?[] { null, "", "  ", "a", "sh", "SHARMA", " patel ", "Pune", "zzzz", "9", "98", "uhid-", "%", "_", "ravi patel a" };
        var genders = new string?[] { null, "Male", "female", " Other ", "Unknown" };
        var ranges = new (DateOnly?, DateOnly?)[] { (null, null), (today, today), (today.AddDays(-10), null), (null, today.AddDays(-20)), (today.AddDays(-30), today.AddDays(-5)), (today.AddDays(1), null) };
        var sorts = new (string?, string?)[] { (null, null), ("name", "asc"), ("city", "desc"), ("uhid", "asc") };

        var checkedCases = 0;
        var rnd = new Random(7);
        foreach (var search in searches)
        foreach (var gender in genders)
        {
            var (from, to) = ranges[checkedCases % ranges.Length];
            var (sortBy, sortOrder) = sorts[checkedCases % sorts.Length];
            var request = new PatientListQuery { Search = search, Gender = gender, From = from, To = to, SortBy = sortBy, SortOrder = sortOrder, Page = 1 + rnd.Next(2), PageSize = new[] { 5, 25 }[rnd.Next(2)] };
            await CompareAsync(s, request);
            checkedCases++;
        }
        foreach (var (from, to) in ranges)
            foreach (var search in new string?[] { null, "a" })
                await CompareAsync(s, new PatientListQuery { Search = search, From = from, To = to, PageSize = 100 });
        Assert.True(checkedCases >= 75);
    }

    private async Task CompareAsync(Seeded s, PatientListQuery request)
    {
        var (status, body) = await s.Hospital.Admin.GetAsync(Qs(request));
        Assert.Equal(System.Net.HttpStatusCode.OK, status);
        var actual = JsonSerializer.Deserialize<PatientPageDto>(body, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        var expected = await OriginalAsync(s.Hospital.HospitalId, request);
        var label = Qs(request);
        Assert.True(expected.TotalAll == actual.TotalAll, $"TotalAll {label}");
        Assert.True(expected.Period == actual.PeriodCount, $"PeriodCount {label}: expected {expected.Period}, got {actual.PeriodCount}");
        Assert.True(expected.Total == actual.TotalCount, $"TotalCount {label}: expected {expected.Total}, got {actual.TotalCount}");
        Assert.True(expected.Genders.OrderBy(k => k.Key).SequenceEqual(actual.GenderCounts.OrderBy(k => k.Key)), $"GenderCounts {label}: expected {string.Join(",", expected.Genders)}, got {string.Join(",", actual.GenderCounts)}");
        Assert.True(expected.Ids.SequenceEqual(actual.Items.Select(i => i.Id)), $"Items {label}");
        Assert.Equal(request.Page < 1 ? 1 : request.Page, actual.Page);
    }

    [Fact]
    public async Task Another_hospitals_patients_never_enter_any_count()
    {
        var s = await SeedAsync();
        var (_, body) = await s.Hospital.Admin.GetAsync("/api/v1/patients?page=1&pageSize=100");
        var page = JsonSerializer.Deserialize<PatientPageDto>(body, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Assert.Equal(19, page.TotalAll);
        Assert.Equal(19, page.TotalCount);
        Assert.Equal(19, page.PeriodCount);
        Assert.Equal(19, page.GenderCounts.Values.Sum());
        Assert.DoesNotContain(page.Items, i => i.Id == s.Other.PatientId);

        var (_, otherBody) = await s.Other.Admin.GetAsync("/api/v1/patients?page=1&pageSize=100&search=Sharma");
        var otherPage = JsonSerializer.Deserialize<PatientPageDto>(otherBody, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Assert.Equal(19, otherPage.TotalAll);
        Assert.DoesNotContain(otherPage.Items, i => i.Id == s.Hospital.PatientId);
    }

    [Fact]
    public async Task A_hospital_with_no_matching_patients_returns_zero_counts_and_an_empty_split()
    {
        var s = await SeedAsync();
        var (_, body) = await s.Hospital.Admin.GetAsync("/api/v1/patients?page=1&pageSize=25&search=nobodyhasthisname");
        var page = JsonSerializer.Deserialize<PatientPageDto>(body, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Assert.Equal(0, page.TotalCount);
        Assert.Equal(19, page.TotalAll);
        Assert.Equal(19, page.PeriodCount);
        Assert.Empty(page.GenderCounts);
        Assert.Empty(page.Items);
    }
}
