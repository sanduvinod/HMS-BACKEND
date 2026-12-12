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
public sealed class AnalyticsInsightsTests
{
    private readonly TestEnvironment _env;
    public AnalyticsInsightsTests(TestEnvironment env) => _env = env;

    private sealed class HospitalUser(Guid hospitalId) : ICurrentUserService
    {
        public Guid? UserId => null; public string? Username => "seed"; public Guid? HospitalId => hospitalId;
        public bool IsPlatformAdmin => false; public bool Has(string permission) => true; public string? IpAddress => null;
    }

    private AppDbContext Db(Guid hospital) => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_env.ConnectionString).Options, new HospitalUser(hospital));

    private static async Task<Guid> NewDoctor(SeededHospital h)
    {
        var (s, b) = await h.Admin.SendAsync(HttpMethod.Post, "/api/v1/doctors", new
        {
            firstName = "Asha", lastName = "Rao" + Guid.NewGuid().ToString("N")[..4], gender = "Female", phone = "9" + Random.Shared.NextInt64(100000000, 999999999),
            email = $"d{Guid.NewGuid():N}@h.test", department = "General", specialization = "General", qualification = "MBBS", medicalCouncilRegNo = "REG" + Random.Shared.Next(100000, 999999),
            slotDurationMinutes = 15, opConsultationFee = 500, ipVisitFee = 800, emergencyFee = 1000,
            hospitalOpSharePercentage = 30, hospitalIpSharePercentage = 30, hospitalDiagnosticSharePercentage = 30, hospitalPharmacySharePercentage = 30,
            nationalId = Random.Shared.NextInt64(100000000000, 999999999999).ToString(), panNumber = new string(Enumerable.Range(0, 5).Select(_ => (char)('A' + Random.Shared.Next(26))).ToArray()) + Random.Shared.Next(1000, 9999) + "F",
            bankName = "Test Bank", bankAccountNumber = Random.Shared.NextInt64(100000000, 999999999).ToString(), bankIfsc = "ABCD0123456",
            licenceFileKeys = new[] { $"h_{h.HospitalId}/licence.pdf" },
        });
        Assert.True(s is HttpStatusCode.Created or HttpStatusCode.OK, b);
        return JsonDocument.Parse(b).RootElement.GetProperty("id").GetGuid();
    }

    private static Appointment Appt(Guid patient, Guid doctor, DateOnly date, string status, string time = "10:00") => new()
    {
        TokenNumber = "T" + Guid.NewGuid().ToString("N")[..6], PatientId = patient, PatientName = "P", PatientPhone = "9000000000", DoctorId = doctor,
        DoctorName = "Dr X", AppointmentDate = date, AppointmentTime = time, ConsultationFee = 500, PaymentReceived = true, PaymentMode = "Cash", Status = status,
    };

    private static async Task<JsonElement> Insights(ApiClient c, DateOnly from, DateOnly to, string extra = "")
    {
        var (s, b) = await c.GetAsync($"/api/v1/analytics/insights?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}{extra}");
        Assert.True(s == HttpStatusCode.OK, b);
        return JsonDocument.Parse(b).RootElement.Clone();
    }

    [Fact]
    public async Task Comparison_rates_and_doctor_filter_match_seeded_rows_and_ignore_other_hospitals()
    {
        var a = await _env.CreateHospitalAsync("InA");
        var b = await _env.CreateHospitalAsync("InB");
        var d1 = await NewDoctor(a);
        var d2 = await NewDoctor(a);
        var db2 = await NewDoctor(b);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var from = today.AddDays(-9);
        var inCur = today.AddDays(-2);
        var inPrev = today.AddDays(-15);
        var (ps, pb) = await a.Admin.SendAsync(HttpMethod.Post, "/api/v1/patients", new { fullName = "Zz Second", gender = "Male", age = 30, phone = "9" + Random.Shared.NextInt64(100000000, 999999999), city = "Pune" });
        Assert.True(ps is HttpStatusCode.Created or HttpStatusCode.OK, pb);
        var p2 = JsonDocument.Parse(pb).RootElement.GetProperty("id").GetGuid();

        await using (var db = Db(a.HospitalId))
        {
            db.Appointments.Add(Appt(a.PatientId, d1, inCur, "Completed", "09:15"));
            db.Appointments.Add(Appt(a.PatientId, d1, inCur, "Completed", "09:45"));
            db.Appointments.Add(Appt(p2, d1, inCur, "No Show", "11:00"));
            db.Appointments.Add(Appt(p2, d1, inCur, "Cancelled", "11:30"));
            db.Appointments.Add(Appt(p2, d2, inCur, "Completed", "14:00"));
            db.Appointments.Add(Appt(a.PatientId, d1, inPrev, "Completed"));
            db.Appointments.Add(Appt(a.PatientId, d1, inPrev, "Booked"));
            await db.SaveChangesAsync();
        }
        await using (var db = Db(b.HospitalId))
        {
            for (var i = 0; i < 9; i++) db.Appointments.Add(Appt(b.PatientId, db2, inCur, "Completed"));
            await db.SaveChangesAsync();
        }

        var r = await Insights(a.Admin, from, today);
        var cmp = r.GetProperty("comparison").GetProperty("appointments");
        Assert.Equal(5m, cmp.GetProperty("current").GetDecimal());
        Assert.Equal(2m, cmp.GetProperty("previous").GetDecimal());
        Assert.Equal(150.0m, cmp.GetProperty("changePercent").GetDecimal());
        Assert.Equal(today.AddDays(-10).ToString("yyyy-MM-dd"), r.GetProperty("comparison").GetProperty("previousTo").GetString());
        var ops = r.GetProperty("operations");
        Assert.Equal(60.0m, ops.GetProperty("completionRate").GetDecimal());
        Assert.Equal(20.0m, ops.GetProperty("noShowRate").GetDecimal());
        Assert.Equal(20.0m, ops.GetProperty("cancellationRate").GetDecimal());
        Assert.Equal(2, ops.GetProperty("patientsSeen").GetInt32());
        Assert.Equal(100.0m, ops.GetProperty("repeatVisitRate").GetDecimal());
        Assert.Equal(7, ops.GetProperty("byWeekday").GetArrayLength());
        Assert.Equal(5, ops.GetProperty("byWeekday").EnumerateArray().Sum(x => x.GetProperty("count").GetInt32()));
        Assert.Contains(ops.GetProperty("byHour").EnumerateArray(), x => x.GetProperty("label").GetString() == "09:00" && x.GetProperty("count").GetInt32() == 2);

        var filtered = await Insights(a.Admin, from, today, $"&doctorId={d2}");
        Assert.Equal(1, filtered.GetProperty("operations").GetProperty("appointments").GetInt32());
        Assert.Equal(100.0m, filtered.GetProperty("operations").GetProperty("completionRate").GetDecimal());
        Assert.Equal(d2, filtered.GetProperty("filter").GetProperty("doctorId").GetGuid());

        var rb = await Insights(b.Admin, from, today);
        Assert.Equal(9, rb.GetProperty("operations").GetProperty("appointments").GetInt32());
        var (s, _) = await a.Admin.GetAsync($"/api/v1/analytics/insights?from={from:yyyy-MM-dd}&to={today:yyyy-MM-dd}&doctorId={db2}");
        Assert.Equal(HttpStatusCode.NotFound, s);
    }

    [Fact]
    public async Task Quiet_hospital_returns_zero_rates_and_empty_financial_lists_and_bad_ranges_are_rejected()
    {
        var h = await _env.CreateHospitalAsync("InQ");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var r = await Insights(h.Admin, today.AddDays(-6), today);
        Assert.Equal(0m, r.GetProperty("operations").GetProperty("completionRate").GetDecimal());
        Assert.Equal(JsonValueKind.Null, r.GetProperty("comparison").GetProperty("appointments").GetProperty("changePercent").ValueKind);
        var fin = r.GetProperty("financial");
        Assert.Equal(4, fin.GetProperty("outstandingAgeing").GetArrayLength());
        Assert.Equal(0, fin.GetProperty("topServices").GetArrayLength());
        var (s, _) = await h.Admin.GetAsync($"/api/v1/analytics/insights?from={today:yyyy-MM-dd}&to={today.AddDays(-1):yyyy-MM-dd}");
        Assert.Equal(HttpStatusCode.BadRequest, s);
    }

    [Fact]
    public async Task Anonymous_and_platform_callers_are_refused_for_insights()
    {
        var (s, _) = await _env.Client().GetAsync("/api/v1/analytics/insights?from=2026-01-01&to=2026-01-02");
        Assert.Equal(HttpStatusCode.Unauthorized, s);
        var (p, _) = await _env.SuperAdmin.GetAsync("/api/v1/analytics/insights?from=2026-01-01&to=2026-01-02");
        Assert.True(p is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized, p.ToString());
    }

    [Fact]
    public async Task Financial_insight_ranks_services_categories_doctors_and_ages_unpaid_balances()
    {
        var a = await _env.CreateHospitalAsync("InF");
        var b = await _env.CreateHospitalAsync("InG");
        var now = DateTime.UtcNow;
        OpInvoice Inv(Guid hospital, Guid patient, DateTime date, string doctor, decimal net, decimal due, params (string Cat, string Item, decimal Price, int Qty)[] lines)
        {
            var inv = new OpInvoice
            {
                HospitalId = hospital, InvoiceNumber = "OP-T-" + Guid.NewGuid().ToString("N")[..8], PatientId = patient, PatientName = "P", DoctorName = doctor,
                InvoiceDate = date, GrossSubtotal = net, NetTotal = net, TotalPaid = net - due, BalanceDue = due, PaymentStatus = due > 0 ? "PartiallyPaid" : "Paid", PaymentMode = "Cash",
            };
            foreach (var l in lines) inv.Lines.Add(new OpInvoiceLine { Category = l.Cat, ItemName = l.Item, Price = l.Price, Quantity = l.Qty, LineTotal = l.Price * l.Qty, IsPaid = due == 0 });
            return inv;
        }
        await using (var db = Db(a.HospitalId))
        {
            db.OpInvoices.Add(Inv(a.HospitalId, a.PatientId, now.AddDays(-1), "Dr Asha", 1500, 0, ("Consultation", "Consult", 500, 1), ("Diagnostics", "CBC", 500, 2)));
            db.OpInvoices.Add(Inv(a.HospitalId, a.PatientId, now.AddDays(-2), "Dr Asha", 500, 0, ("Diagnostics", "CBC", 500, 1)));
            await db.SaveChangesAsync();
        }
        await using (var db = Db(a.HospitalId))
        {
            db.OpInvoices.Add(Inv(a.HospitalId, a.PatientId, now.AddDays(-45), "Dr Old", 300, 300, ("Consultation", "Consult", 300, 1)));
            await db.SaveChangesAsync();
        }
        await using (var db = Db(b.HospitalId))
        {
            db.OpInvoices.Add(Inv(b.HospitalId, b.PatientId, now.AddDays(-1), "Dr Other", 9999, 0, ("Diagnostics", "CBC", 9999, 1)));
            await db.SaveChangesAsync();
        }

        var today = DateOnly.FromDateTime(now);
        var f = (await Insights(a.Admin, today.AddDays(-7), today)).GetProperty("financial");
        var cats = f.GetProperty("opRevenueByCategory").EnumerateArray().ToDictionary(x => x.GetProperty("label").GetString()!, x => x.GetProperty("amount").GetDecimal());
        Assert.Equal(1500m, cats["Diagnostics"]);
        Assert.Equal(500m, cats["Consultation"]);
        var top = f.GetProperty("topServices")[0];
        Assert.Equal("CBC", top.GetProperty("label").GetString());
        Assert.Equal(3, top.GetProperty("count").GetInt32());
        var docs = f.GetProperty("opBilledByDoctor").EnumerateArray().ToList();
        Assert.Single(docs);
        Assert.Equal(2000m, docs[0].GetProperty("amount").GetDecimal());
        var ageing = f.GetProperty("outstandingAgeing").EnumerateArray().ToDictionary(x => x.GetProperty("label").GetString()!, x => x.GetProperty("amount").GetDecimal());
        Assert.Equal(300m, ageing["31-60 days"]);
        Assert.Equal(0m, ageing["0-30 days"]);
        Assert.DoesNotContain("Dr Other", f.GetRawText());
    }
}
