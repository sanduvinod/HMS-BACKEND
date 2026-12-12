using System.Net;
using System.Text.Json;
using HMS.Domain.Entities;
using HMS.Application.Common.Interfaces;
using HMS.Application.Services;
using HMS.Infrastructure.Persistence;
using HMS.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace HMS.Tests;

[Collection("api")]
public sealed class AnalyticsTests
{
    private readonly TestEnvironment _env;
    public AnalyticsTests(TestEnvironment env) => _env = env;

    private sealed class HospitalUser(Guid hospitalId) : ICurrentUserService
    {
        public Guid? UserId => null; public string? Username => "seed"; public Guid? HospitalId => hospitalId;
        public bool IsPlatformAdmin => false; public bool Has(string permission) => true; public string? IpAddress => null;
    }

    private AppDbContext Db(Guid hospital) => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_env.ConnectionString).Options, new HospitalUser(hospital));

    private async Task<(Guid DoctorId, string Name)> NewDoctor(SeededHospital h, string spec)
    {
        var (s, b) = await h.Admin.SendAsync(HttpMethod.Post, "/api/v1/doctors", new
        {
            firstName = "Asha", lastName = "Rao" + Guid.NewGuid().ToString("N")[..4], gender = "Female", phone = "9" + Random.Shared.NextInt64(100000000, 999999999),
            email = $"d{Guid.NewGuid():N}@h.test", department = spec, specialization = spec, qualification = "MBBS", medicalCouncilRegNo = "REG" + Random.Shared.Next(100000, 999999),
            slotDurationMinutes = 15, opConsultationFee = 500, ipVisitFee = 800, emergencyFee = 1000,
            hospitalOpSharePercentage = 30, hospitalIpSharePercentage = 30, hospitalDiagnosticSharePercentage = 30, hospitalPharmacySharePercentage = 30,
            nationalId = Random.Shared.NextInt64(100000000000, 999999999999).ToString(), panNumber = PanLetters() + Random.Shared.Next(1000, 9999) + "F",
            bankName = "Test Bank", bankAccountNumber = Random.Shared.NextInt64(100000000, 999999999).ToString(), bankIfsc = "ABCD0123456",
            licenceFileKeys = new[] { $"h_{h.HospitalId}/licence.pdf" },
        });
        Assert.True(s is HttpStatusCode.Created or HttpStatusCode.OK, b);
        var root = JsonDocument.Parse(b).RootElement;
        var name = root.TryGetProperty("name", out var n) ? n.GetString() : root.GetProperty("fullName").GetString();
        return (root.GetProperty("id").GetGuid(), "Dr " + name);
    }

    private static string PanLetters() => new string(Enumerable.Range(0, 5).Select(_ => (char)('A' + Random.Shared.Next(26))).ToArray());

    private static Appointment Appt(Guid patient, Guid doctor, string doctorName, DateOnly date, string status, decimal fee) => new()
    {
        TokenNumber = "T" + Guid.NewGuid().ToString("N")[..6], PatientId = patient, PatientName = "P", PatientPhone = "9000000000", DoctorId = doctor,
        DoctorName = doctorName, AppointmentDate = date, AppointmentTime = "10:00", ConsultationFee = fee, PaymentReceived = true, PaymentMode = "Cash", Status = status,
    };

    private static async Task<JsonElement> Overview(ApiClient c, DateOnly from, DateOnly to)
    {
        var (s, b) = await c.GetAsync($"/api/v1/analytics/overview?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}");
        Assert.True(s == HttpStatusCode.OK, b);
        return JsonDocument.Parse(b).RootElement.Clone();
    }

    [Fact]
    public async Task Figures_match_independent_sql_and_ignore_other_hospitals()
    {
        var a = await _env.CreateHospitalAsync("AnA");
        var b = await _env.CreateHospitalAsync("AnB");
        var (docA, nameA) = await NewDoctor(a, "Cardiology");
        var (docB, nameB) = await NewDoctor(b, "Cardiology");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var d1 = today.AddDays(-3);
        var statuses = new[] { "Completed", "Completed", "Booked", "Cancelled", "No Show" };

        await using (var db = Db(a.HospitalId))
        {
            foreach (var (st, i) in statuses.Select((s, i) => (s, i)))
                db.Appointments.Add(Appt(a.PatientId, docA, nameA, i < 3 ? d1 : today, st, 500));
            await db.SaveChangesAsync();
        }
        await using (var db = Db(b.HospitalId))
        {
            for (var i = 0; i < 7; i++) db.Appointments.Add(Appt(b.PatientId, docB, nameB, d1, "Completed", 900));
            await db.SaveChangesAsync();
        }

        var o = await Overview(a.Admin, today.AddDays(-10), today);
        var appts = o.GetProperty("appointments");
        Assert.Equal(5, appts.GetProperty("total").GetInt32());
        var byStatus = appts.GetProperty("byStatus").EnumerateArray().ToDictionary(x => x.GetProperty("label").GetString()!, x => x.GetProperty("count").GetInt32());
        Assert.Equal(2, byStatus["Completed"]);
        Assert.Equal(1, byStatus["Cancelled"]);
        var top = appts.GetProperty("topDoctors")[0];
        Assert.Equal(5, top.GetProperty("appointments").GetInt32());
        Assert.Equal(2, top.GetProperty("completed").GetInt32());
        Assert.Equal(1000m, top.GetProperty("consultationFees").GetDecimal());

        await using var conn = new NpgsqlConnection(_env.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(@"SELECT count(*) FROM ""Appointments"" WHERE ""HospitalId"" = @h AND ""AppointmentDate"" BETWEEN @f AND @t", conn);
        cmd.Parameters.AddWithValue("h", a.HospitalId); cmd.Parameters.AddWithValue("f", today.AddDays(-10)); cmd.Parameters.AddWithValue("t", today);
        Assert.Equal(5L, (long)(await cmd.ExecuteScalarAsync())!);

        var trend = o.GetProperty("ipOpTrend").EnumerateArray().ToDictionary(x => x.GetProperty("bucket").GetString()!, x => x.GetProperty("outpatient").GetInt32());
        Assert.Equal(3, trend[d1.ToString("yyyy-MM-dd")]);
        Assert.Equal(0, trend[today.ToString("yyyy-MM-dd")]);
        Assert.Equal(11, trend.Count);

        var ob = await Overview(b.Admin, today.AddDays(-10), today);
        Assert.Equal(7, ob.GetProperty("appointments").GetProperty("total").GetInt32());
        Assert.DoesNotContain(nameA, ob.GetRawText());
    }

    [Fact]
    public async Task Collections_use_the_hospitals_local_day_and_beds_report_occupancy()
    {
        var a = await _env.CreateHospitalAsync("AnC");
        var b = await _env.CreateHospitalAsync("AnCo");
        var day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-5);
        var at = (int h, int m) => DateTime.SpecifyKind(day.ToDateTime(new TimeOnly(h, m)), DateTimeKind.Utc);
        PharmacySale Sale(Guid patient, DateTime when, decimal total) => new()
        { SaleNumber = "PH" + Guid.NewGuid().ToString("N")[..8], PatientId = patient, PatientName = "P", PrescriptionReference = "-", Subtotal = total, Total = total, SoldAtUtc = when, PaymentMode = "UPI", PaymentReference = "-" };

        await using (var db = Db(a.HospitalId))
        {
            db.PharmacySales.Add(Sale(a.PatientId, at(17, 0), 100));
            db.PharmacySales.Add(Sale(a.PatientId, at(20, 0), 250));
            var ward = new Ward { WardCode = "W" + Guid.NewGuid().ToString("N")[..4], Name = "Ward One", Floor = "1", GenderType = "Unisex", IsActive = true };
            db.Wards.Add(ward);
            await db.SaveChangesAsync();
            foreach (var st in new[] { "Occupied", "Occupied", "Available", "Available" })
                db.Beds.Add(new Bed { WardId = ward.Id, BedNumber = "B" + Guid.NewGuid().ToString("N")[..5], Status = st });
            await db.SaveChangesAsync();
        }
        await using (var db = Db(b.HospitalId))
        {
            db.PharmacySales.Add(Sale(b.PatientId, at(17, 0), 9999));
            await db.SaveChangesAsync();
        }

        var o = await Overview(a.Admin, day.AddDays(-1), day.AddDays(2));
        var rev = o.GetProperty("revenue");
        var byDay = rev.GetProperty("trend").EnumerateArray().ToDictionary(x => x.GetProperty("bucket").GetString()!, x => x.GetProperty("pharmacy").GetDecimal());
        Assert.Equal(100m, byDay[day.ToString("yyyy-MM-dd")]);
        Assert.Equal(250m, byDay[day.AddDays(1).ToString("yyyy-MM-dd")]);
        Assert.Equal(350m, rev.GetProperty("totalCollected").GetDecimal());
        Assert.Equal("UPI", rev.GetProperty("byPaymentMode")[0].GetProperty("label").GetString());

        var beds = o.GetProperty("beds");
        Assert.Equal(4, beds.GetProperty("total").GetInt32());
        Assert.Equal(2, beds.GetProperty("occupied").GetInt32());
        Assert.Equal(50m, beds.GetProperty("occupancyPercent").GetDecimal());
        Assert.Equal("Ward One", beds.GetProperty("byWard")[0].GetProperty("ward").GetString());

        var ob = await Overview(b.Admin, day.AddDays(-1), day.AddDays(2));
        Assert.Equal(9999m, ob.GetProperty("revenue").GetProperty("totalCollected").GetDecimal());
        Assert.Equal(0, ob.GetProperty("beds").GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Patient_registrations_and_gender_are_counted_per_hospital()
    {
        var a = await _env.CreateHospitalAsync("AnP");
        var b = await _env.CreateHospitalAsync("AnPo");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await using var conn = new NpgsqlConnection(_env.ConnectionString);
        await conn.OpenAsync();
        await using (var cmd = new NpgsqlCommand(@"UPDATE ""Patients"" SET ""RegisteredDate"" = @d WHERE ""Id"" = @id", conn))
        { cmd.Parameters.AddWithValue("d", today.AddDays(-2)); cmd.Parameters.AddWithValue("id", a.PatientId); await cmd.ExecuteNonQueryAsync(); }

        var o = await Overview(a.Admin, today.AddDays(-5), today);
        var p = o.GetProperty("patients");
        Assert.Equal(1, p.GetProperty("newInRange").GetInt32());
        Assert.Equal(1, p.GetProperty("totalActive").GetInt32());
        var reg = p.GetProperty("registrations").EnumerateArray().ToDictionary(x => x.GetProperty("bucket").GetString()!, x => x.GetProperty("value").GetInt32());
        Assert.Equal(1, reg[today.AddDays(-2).ToString("yyyy-MM-dd")]);
        Assert.Equal(6, reg.Count);
        Assert.Equal("Female", p.GetProperty("byGender")[0].GetProperty("label").GetString());
        Assert.DoesNotContain(b.PatientName, o.GetRawText());
    }

    [Fact]
    public async Task Long_ranges_are_rolled_up_to_months_and_invalid_ranges_are_rejected()
    {
        var a = await _env.CreateHospitalAsync("AnR");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var o = await Overview(a.Admin, today.AddDays(-200), today);
        Assert.Equal("month", o.GetProperty("granularity").GetString());
        Assert.InRange(o.GetProperty("patients").GetProperty("registrations").GetArrayLength(), 7, 8);
        foreach (var (f, t) in new[] { (today, today.AddDays(-1)), (today.AddDays(-400), today) })
        {
            var (s, _) = await a.Admin.GetAsync($"/api/v1/analytics/overview?from={f:yyyy-MM-dd}&to={t:yyyy-MM-dd}");
            Assert.Equal(HttpStatusCode.BadRequest, s);
        }
        var (missing, _) = await a.Admin.GetAsync("/api/v1/analytics/overview");
        Assert.Equal(HttpStatusCode.BadRequest, missing);
    }

    [Fact]
    public async Task Anonymous_and_platform_callers_are_refused()
    {
        var (s, _) = await _env.Client().GetAsync("/api/v1/analytics/overview?from=2026-01-01&to=2026-01-02");
        Assert.Equal(HttpStatusCode.Unauthorized, s);
        var (p, _) = await _env.SuperAdmin.GetAsync("/api/v1/analytics/overview?from=2026-01-01&to=2026-01-02");
        Assert.True(p is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized, p.ToString());
    }

    [Fact]
    public void Time_zone_must_have_a_fixed_offset()
    {
        Assert.Equal(TimeSpan.FromMinutes(330), AnalyticsService.ResolveOffset("Asia/Kolkata"));
        Assert.Equal(TimeSpan.Zero, AnalyticsService.ResolveOffset("UTC"));
        Assert.Throws<InvalidOperationException>(() => AnalyticsService.ResolveOffset("America/New_York"));
        Assert.Throws<InvalidOperationException>(() => AnalyticsService.ResolveOffset("Not/AZone"));
    }
}
