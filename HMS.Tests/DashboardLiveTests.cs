using System.Net;
using System.Text.Json;
using HMS.Application.Common.Interfaces;
using HMS.Domain.Entities;
using HMS.Infrastructure.Persistence;
using HMS.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace HMS.Tests;

[Collection("api")]
public sealed class DashboardLiveTests
{
    private readonly TestEnvironment _env;
    public DashboardLiveTests(TestEnvironment env) => _env = env;

    private sealed class HospitalUser(Guid hospitalId) : ICurrentUserService
    {
        public Guid? UserId => null; public string? Username => "seed"; public Guid? HospitalId => hospitalId;
        public bool IsPlatformAdmin => false; public bool Has(string permission) => true; public string? IpAddress => null;
    }

    private AppDbContext Db(Guid hospital) => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_env.ConnectionString).Options, new HospitalUser(hospital));

    private static async Task<Guid> NewDoctor(SeededHospital h, string spec)
    {
        var (s, b) = await h.Admin.SendAsync(HttpMethod.Post, "/api/v1/doctors", new
        {
            firstName = "Asha", lastName = "Rao" + Guid.NewGuid().ToString("N")[..4], gender = "Female", phone = "9" + Random.Shared.NextInt64(100000000, 999999999),
            email = $"d{Guid.NewGuid():N}@h.test", department = spec, specialization = spec, qualification = "MBBS", medicalCouncilRegNo = "REG" + Random.Shared.Next(100000, 999999),
            slotDurationMinutes = 15, opConsultationFee = 500, ipVisitFee = 800, emergencyFee = 1000,
            hospitalOpSharePercentage = 30, hospitalIpSharePercentage = 30, hospitalDiagnosticSharePercentage = 30, hospitalPharmacySharePercentage = 30,
            nationalId = Random.Shared.NextInt64(100000000000, 999999999999).ToString(), panNumber = new string(Enumerable.Range(0, 5).Select(_ => (char)('A' + Random.Shared.Next(26))).ToArray()) + Random.Shared.Next(1000, 9999) + "F",
            bankName = "Test Bank", bankAccountNumber = Random.Shared.NextInt64(100000000, 999999999).ToString(), bankIfsc = "ABCD0123456",
            licenceFileKeys = new[] { $"h_{h.HospitalId}/licence.pdf" },
        });
        Assert.True(s is HttpStatusCode.Created or HttpStatusCode.OK, b);
        return JsonDocument.Parse(b).RootElement.GetProperty("id").GetGuid();
    }

    private static DateOnly LocalToday() => DateOnly.FromDateTime(DateTime.UtcNow.AddMinutes(330));

    private static Appointment Appt(Guid patient, Guid doctor, string status, string time, DateOnly? date = null) => new()
    {
        TokenNumber = "T" + Guid.NewGuid().ToString("N")[..6], PatientId = patient, PatientName = "P", PatientPhone = "9000000000", DoctorId = doctor,
        DoctorName = "Dr X", AppointmentDate = date ?? LocalToday(), AppointmentTime = time, ConsultationFee = 500, PaymentReceived = true, PaymentMode = "Cash", Status = status,
    };

    private static async Task<JsonElement> Live(ApiClient c, string query = "")
    {
        var (s, b) = await c.GetAsync("/api/v1/analytics/live" + query);
        Assert.True(s == HttpStatusCode.OK, b);
        return JsonDocument.Parse(b).RootElement.Clone();
    }

    [Fact]
    public async Task Todays_appointments_queue_filters_and_other_hospitals_do_not_leak()
    {
        var a = await _env.CreateHospitalAsync("LvA");
        var b = await _env.CreateHospitalAsync("LvB");
        var cardio = await NewDoctor(a, "Cardiology");
        var ortho = await NewDoctor(a, "Orthopaedics");
        var other = await NewDoctor(b, "Cardiology");
        await using (var db = Db(a.HospitalId))
        {
            db.Appointments.Add(Appt(a.PatientId, cardio, "Booked", "00:00"));
            db.Appointments.Add(Appt(a.PatientId, cardio, "Booked", "23:59"));
            db.Appointments.Add(Appt(a.PatientId, cardio, "Checked in", "10:00"));
            db.Appointments.Add(Appt(a.PatientId, ortho, "Completed", "09:00"));
            db.Appointments.Add(Appt(a.PatientId, ortho, "Cancelled", "09:30"));
            db.Appointments.Add(Appt(a.PatientId, cardio, "Booked", "10:00", LocalToday().AddDays(-1)));
            await db.SaveChangesAsync();
        }
        await using (var db = Db(b.HospitalId))
        {
            for (var i = 0; i < 6; i++) db.Appointments.Add(Appt(b.PatientId, other, "Booked", "10:00"));
            await db.SaveChangesAsync();
        }

        var r = await Live(a.Admin);
        var ap = r.GetProperty("appointments");
        Assert.Equal(5, ap.GetProperty("todayTotal").GetInt32());
        Assert.Equal(2, ap.GetProperty("pending").GetInt32());
        Assert.Equal(1, ap.GetProperty("overdue").GetInt32());
        Assert.Equal(5, ap.GetProperty("today").GetArrayLength());
        Assert.Equal("00:00", ap.GetProperty("today")[0].GetProperty("time").GetString());
        Assert.Contains(r.GetProperty("alerts").EnumerateArray(), x => x.GetProperty("screen").GetString() == "appointments");
        Assert.Contains("Cardiology", r.GetProperty("departments").EnumerateArray().Select(x => x.GetString()));

        var byDoctor = await Live(a.Admin, $"?doctorId={ortho}");
        Assert.Equal(2, byDoctor.GetProperty("appointments").GetProperty("todayTotal").GetInt32());
        var byDept = await Live(a.Admin, "?department=Cardiology");
        Assert.Equal(3, byDept.GetProperty("appointments").GetProperty("todayTotal").GetInt32());

        var rb = await Live(b.Admin);
        Assert.Equal(6, rb.GetProperty("appointments").GetProperty("todayTotal").GetInt32());
        var (s, _) = await a.Admin.GetAsync($"/api/v1/analytics/live?doctorId={other}");
        Assert.Equal(HttpStatusCode.NotFound, s);
    }

    [Fact]
    public async Task Stock_levels_raise_alerts_and_only_this_hospitals_medicines_count()
    {
        var a = await _env.CreateHospitalAsync("LvC");
        var b = await _env.CreateHospitalAsync("LvD");
        Medicine Med(Guid hospital, int stock, int reorder) => new()
        {
            HospitalId = hospital, MedicineCode = "M" + Guid.NewGuid().ToString("N")[..8], Name = "Med" + Guid.NewGuid().ToString("N")[..4], Form = "Tablet", Unit = "strip",
            UnitPrice = 10, StockQuantity = stock, DrugSchedule = "None", ReorderLevel = reorder, IsActive = true,
        };
        await using (var db = Db(a.HospitalId))
        {
            db.Medicines.Add(Med(a.HospitalId, 0, 5));
            db.Medicines.Add(Med(a.HospitalId, 3, 5));
            db.Medicines.Add(Med(a.HospitalId, 50, 5));
            await db.SaveChangesAsync();
        }
        await using (var db = Db(b.HospitalId)) { for (var i = 0; i < 4; i++) db.Medicines.Add(Med(b.HospitalId, 0, 5)); await db.SaveChangesAsync(); }

        var r = await Live(a.Admin);
        var ph = r.GetProperty("pharmacy");
        Assert.Equal(1, ph.GetProperty("outOfStock").GetInt32());
        Assert.Equal(1, ph.GetProperty("lowStock").GetInt32());
        var alerts = r.GetProperty("alerts").EnumerateArray().Select(x => x.GetProperty("severity").GetString()).ToList();
        Assert.Equal("critical", alerts[0]);
        Assert.Equal(4, (await Live(b.Admin)).GetProperty("pharmacy").GetProperty("outOfStock").GetInt32());
    }

    [Fact]
    public async Task Anonymous_and_platform_callers_are_refused_for_live()
    {
        var (s, _) = await _env.Client().GetAsync("/api/v1/analytics/live");
        Assert.Equal(HttpStatusCode.Unauthorized, s);
        var (p, _) = await _env.SuperAdmin.GetAsync("/api/v1/analytics/live");
        Assert.True(p is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized, p.ToString());
    }
}
