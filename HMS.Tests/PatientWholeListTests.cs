using System.Text.Json;
using HMS.Application.DTOs;
using HMS.Infrastructure.Persistence;
using HMS.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace HMS.Tests;

[Collection("api")]
public sealed class PatientWholeListTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private readonly TestEnvironment _env;
    public PatientWholeListTests(TestEnvironment env) => _env = env;

    private static PatientDto Old(HMS.Domain.Entities.Patient p)
    {
        int? age = p.AgeYears;
        if (p.Dob is DateOnly dob)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var years = today.Year - dob.Year;
            if (dob > today.AddYears(-years)) years--;
            age = Math.Max(years, 0);
        }
        return new PatientDto
        {
            Id = p.Id, HospitalId = p.HospitalId, Uhid = p.Uhid, FullName = p.FullName, Dob = p.Dob, Age = age, Title = p.Title, Gender = p.Gender,
            BloodGroup = p.BloodGroup, Phone = p.Phone, AlternatePhone = p.AlternatePhone, Email = p.Email, NationalId = p.NationalId,
            Occupation = p.Occupation, AddressLine1 = p.AddressLine1, City = p.City, PostalCode = p.PostalCode,
            EmergencyContactName = p.EmergencyContactName, EmergencyContactPhone = p.EmergencyContactPhone,
            RegisteredDate = p.RegisteredDate, IsActive = p.IsActive,
        };
    }

    [Fact]
    public async Task The_unpaged_list_is_identical_to_the_old_mapping_with_and_without_search_and_stays_inside_the_hospital()
    {
        var h = await _env.CreateHospitalAsync("Whole");
        var other = await _env.CreateHospitalAsync("WholeOther");
        for (var i = 0; i < 24; i++)
        {
            foreach (var client in new[] { h.Admin, other.Admin })
            {
                object body = i % 3 == 0
                    ? new { fullName = $"Whole Sharma {i}", title = "Mr.", gender = "Male", dob = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-(20 + i)).AddDays(-i * 11)).ToString("yyyy-MM-dd"), phone = "98" + Random.Shared.NextInt64(10000000, 99999999), city = "Pune", email = $"w{i}@x.test", bloodGroup = "O+" }
                    : new { fullName = $"Whole Patel {i}", title = i % 2 == 0 ? "Ms." : "Mrs.", gender = i % 2 == 0 ? "Female" : "Other", age = 5 + i, phone = "97" + Random.Shared.NextInt64(10000000, 99999999), city = (string?)null };
                var (status, text) = await client.SendAsync(HttpMethod.Post, "/api/v1/patients", body);
                Assert.True(status is System.Net.HttpStatusCode.Created or System.Net.HttpStatusCode.OK, text);
            }
        }

        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_env.ConnectionString).Options, new NoUser());
        foreach (var search in new string?[] { null, "", "sharma", "PATEL", "pune", "9", "nomatchatall" })
        {
            var url = "/api/v1/patients" + (search is null ? "" : "?search=" + Uri.EscapeDataString(search));
            var (status, body) = await h.Admin.GetAsync(url);
            Assert.Equal(System.Net.HttpStatusCode.OK, status);
            var actual = JsonSerializer.Deserialize<List<PatientDto>>(body, Web)!;

            var query = db.Patients.IgnoreQueryFilters().Where(p => !p.IsDeleted && p.HospitalId == h.HospitalId);
            if (!string.IsNullOrWhiteSpace(search))
            {
                var q = search.Trim().ToLower();
                query = query.Where(p => p.Uhid.ToLower().Contains(q) || p.FullName.ToLower().Contains(q) || p.Phone.Contains(q) || (p.City != null && p.City.ToLower().Contains(q)));
            }
            var expected = (await query.OrderByDescending(p => p.CreatedAtUtc).ThenBy(p => p.Id).AsNoTracking().ToListAsync()).Select(Old).ToList();

            Assert.Equal(expected.Count, actual.Count);
            Assert.Equal(
                expected.OrderBy(x => x.Id).Select(x => JsonSerializer.Serialize(x, Web)),
                actual.OrderBy(x => x.Id).Select(x => JsonSerializer.Serialize(x, Web)));
            Assert.All(actual, a => Assert.Equal(h.HospitalId, a.HospitalId));
            if (search is null) Assert.Equal(25, actual.Count);
        }
        Assert.Contains(await GetAll(h), x => x.Dob != null && x.Age > 0);
        Assert.Contains(await GetAll(h), x => x.Dob == null && x.Age != null);
    }

    private static async Task<List<PatientDto>> GetAll(SeededHospital h) =>
        JsonSerializer.Deserialize<List<PatientDto>>((await h.Admin.GetAsync("/api/v1/patients")).Body, Web)!;
}
