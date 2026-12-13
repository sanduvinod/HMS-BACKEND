using System.Net;
using System.Text.Json;
using HMS.Tests.Infrastructure;
using Xunit;

namespace HMS.Tests;

/// <summary>The Registration dropdown is the only referral record on a patient: it links by id, and shares follow the money actually received.</summary>
[Collection("api")]
public sealed class ReferralLinkTests
{
    private readonly TestEnvironment _env;
    public ReferralLinkTests(TestEnvironment env) => _env = env;

    private const string Url = "/api/v1/settings/referral-doctors";
    private static string Digits(int n) => Random.Shared.NextInt64((long)Math.Pow(10, n - 1), (long)Math.Pow(10, n) - 1).ToString();

    private static async Task<JsonElement> Ok(ApiClient c, HttpMethod m, string path, object? body = null)
    {
        var (status, text) = await c.SendAsync(m, path, body);
        Assert.True((int)status is >= 200 and < 300, $"{m} {path} -> {(int)status} {text}");
        return string.IsNullOrWhiteSpace(text) ? default : JsonDocument.Parse(text).RootElement.Clone();
    }

    private static object Referral(string name, string phone) => new
    {
        name, phone, kind = "Amount", value = 0, notes = "QA TEST",
        opConsultationSharePercentage = 30m, opHospitalSharePercentage = 70m, ipConsultationSharePercentage = 10m, ipHospitalSharePercentage = 90m,
        aadhaarNumber = "123412341234", panNumber = "ABCDE1234F", bankName = "State Bank", bankAccountNumber = "123456789012", bankIfsc = "SBIN0001234",
    };

    [Fact]
    public async Task Patient_links_to_the_registration_and_the_share_follows_the_money_received()
    {
        var h = await _env.CreateHospitalAsync("RefLink");
        var refName = "Dr Link " + Guid.NewGuid().ToString("N")[..6];
        var refPhone = "9" + Digits(9);
        await Ok(h.Admin, HttpMethod.Post, Url, Referral(refName, refPhone));
        var refId = (await Ok(h.Admin, HttpMethod.Get, Url + "?search=" + Uri.EscapeDataString(refName))).GetProperty("items")[0].GetProperty("id").GetGuid();

        // The caller's copy of the name and phone is ignored: the registration is the record.
        var patient = await Ok(h.Admin, HttpMethod.Post, "/api/v1/patients", new
        {
            fullName = "Referral Patient", title = "Mr.", age = 40, phone = "9" + Digits(9), city = "Pune",
            registrationId = refId, registrationName = "Someone Else", registrationPhone = "0000000000",
        });
        var patientId = patient.GetProperty("id").GetGuid();
        Assert.Equal(refId, patient.GetProperty("registrationId").GetGuid());
        Assert.Equal(refName, patient.GetProperty("registrationName").GetString());
        Assert.Equal(refPhone, patient.GetProperty("registrationPhone").GetString());
        Assert.False(patient.TryGetProperty("referredBy", out _));

        // Not a registration of this hospital: refused.
        var (badStatus, _) = await h.Admin.SendAsync(HttpMethod.Post, "/api/v1/patients", new
        {
            fullName = "Bad Referral", title = "Mr.", age = 40, phone = "9" + Digits(9), city = "Pune", registrationId = Guid.NewGuid(),
        });
        Assert.Equal(HttpStatusCode.BadRequest, badStatus);

        var last = "Link" + Guid.NewGuid().ToString("N")[..4];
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

        // A bill (consultation 500 plus any registration fee) with only 200 received: the share is 30% of what was received, not of the bill.
        await Ok(h.Admin, HttpMethod.Post, "/api/v1/billing/op-invoices", new
        {
            patientId, patientName = "Referral Patient", doctorName = "Dr " + last, totalPaid = 200, paymentMode = "Cash",
            lines = new object[] { new { consultationDoctorId = doctorId, quantity = 1 } },
        });

        var totals = await Ok(h.Admin, HttpMethod.Get, $"/api/v1/payments/referral/recipients/{refId}/totals");
        Assert.True(totals.GetProperty("generatedAmount").GetDecimal() >= 500m, totals.ToString());
        Assert.Equal(200m, totals.GetProperty("receivedAmount").GetDecimal());
        // The 200 is spread over the bill lines, so the consultation line gets 500/600 of it (166.67) and the doctor 30% of that.
        Assert.Equal(50m, totals.GetProperty("recipientAmount").GetDecimal());
        Assert.InRange(totals.GetProperty("hospitalAmount").GetDecimal(), 100m, 150m);
        Assert.Equal(50m, totals.GetProperty("outstandingAmount").GetDecimal());
        Assert.Equal(0m, totals.GetProperty("settledAmount").GetDecimal());

        // Renaming the registration does not lose the link.
        await Ok(h.Admin, HttpMethod.Put, $"{Url}/{refId}", Referral(refName + " Renamed", refPhone));

        var detail = await Ok(h.Admin, HttpMethod.Get, $"/api/v1/payments/referral/recipients/{refId}");
        Assert.True(detail.GetProperty("generatedAmount").GetDecimal() >= 500m);
        Assert.Equal(200m, detail.GetProperty("receivedAmount").GetDecimal());
        var bill = detail.GetProperty("bills")[0];
        Assert.Equal(detail.GetProperty("generatedAmount").GetDecimal(), bill.GetProperty("generatedAmount").GetDecimal());
        Assert.Equal(200m, bill.GetProperty("receivedAmount").GetDecimal());

        var settled = await Ok(h.Admin, HttpMethod.Post, $"/api/v1/payments/referral/recipients/{refId}/settle", new { paymentMode = "Cash", remarks = "QA TEST settlement" });
        Assert.Equal(50m, settled.GetProperty("amount").GetDecimal());

        var after = await Ok(h.Admin, HttpMethod.Get, $"/api/v1/payments/referral/recipients/{refId}/totals");
        Assert.Equal(50m, after.GetProperty("settledAmount").GetDecimal());
        Assert.Equal(0m, after.GetProperty("outstandingAmount").GetDecimal());
    }
}
