using System.Net;
using System.Text.Json;
using HMS.Infrastructure.Persistence;
using HMS.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace HMS.Tests;

/// <summary>An OP bill carries its doctor, the doctor's share is credited, and the share can be settled once (through the retrying production connection).</summary>
[Collection("api")]
public sealed class PayoutFlowTests
{
    private readonly TestEnvironment _env;
    public PayoutFlowTests(TestEnvironment env) => _env = env;

    private static async Task<JsonElement> Ok(ApiClient c, HttpMethod m, string path, object? body = null)
    {
        var (status, text) = await c.SendAsync(m, path, body);
        Assert.True((int)status is >= 200 and < 300, $"{m} {path} -> {(int)status} {text}");
        return string.IsNullOrWhiteSpace(text) ? default : JsonDocument.Parse(text).RootElement.Clone();
    }

    private static string Digits(int n) => Random.Shared.NextInt64((long)Math.Pow(10, n - 1), (long)Math.Pow(10, n) - 1).ToString();

    [Fact]
    public async Task Op_bill_records_its_doctor_and_the_share_settles_once()
    {
        var h = await _env.CreateHospitalAsync("payout");
        var last = "Share" + Guid.NewGuid().ToString("N")[..4];
        var d = await Ok(h.Admin, HttpMethod.Post, "/api/v1/doctors", new
        {
            firstName = "Dr", lastName = last, gender = "Female", phone = "9" + Digits(9),
            email = $"d{Guid.NewGuid():N}@h.test", department = "Medical", specialization = "General Medicine", qualification = "MBBS", medicalCouncilRegNo = "REG" + Digits(6),
            slotDurationMinutes = 15, opConsultationFee = 500, ipVisitFee = 800, emergencyFee = 1000,
            hospitalOpSharePercentage = 40, hospitalIpSharePercentage = 40, hospitalDiagnosticSharePercentage = 40, hospitalPharmacySharePercentage = 40,
            nationalId = Digits(12), panNumber = "ABCDE" + Digits(4) + "F", bankName = "Test Bank", bankAccountNumber = Digits(10), bankIfsc = "ABCD0123456",
            licenceFileKeys = new[] { $"h_{h.HospitalId}/licence.pdf" },
        });
        var doctorId = d.GetProperty("id").GetGuid();
        var patientId = (await Ok(h.Admin, HttpMethod.Post, "/api/v1/patients", new { fullName = "Payout Patient", gender = "Male", age = 40, phone = "9" + Digits(9), city = "Pune" })).GetProperty("id").GetGuid();

        // The bill form sends the dropdown label, "name · speciality", as the doctor name.
        var inv = await Ok(h.Admin, HttpMethod.Post, "/api/v1/billing/op-invoices", new
        {
            patientId, patientName = "Payout Patient", doctorName = "Dr " + last + " · General Medicine",
            totalPaid = 500, paymentMode = "Cash", lines = new object[] { new { consultationDoctorId = doctorId, quantity = 1 } },
        });
        var invoiceId = inv.GetProperty("id").GetGuid();
        await using (var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_env.ConnectionString).Options, new NoUser()))
        {
            var row = await db.OpInvoices.IgnoreQueryFilters().SingleAsync(i => i.Id == invoiceId);
            Assert.Equal(doctorId, row.DoctorId);
            Assert.DoesNotContain("·", row.DoctorName);
        }

        var recipients = await Ok(h.Admin, HttpMethod.Get, "/api/v1/payments/doctor/recipients");
        Assert.Contains(doctorId.ToString(), recipients.ToString());

        var settled = await Ok(h.Admin, HttpMethod.Post, $"/api/v1/payments/doctor/recipients/{doctorId}/settle", new { paymentMode = "Cash", remarks = "Test settlement" });
        Assert.True(settled.GetProperty("amount").GetDecimal() > 0);

        var (again, _) = await h.Admin.SendAsync(HttpMethod.Post, $"/api/v1/payments/doctor/recipients/{doctorId}/settle", new { paymentMode = "Cash", remarks = "Again" });
        Assert.Equal(HttpStatusCode.Conflict, again);
    }
}
