using System.Net;
using System.Text.Json;
using HMS.Tests.Infrastructure;
using Xunit;

namespace HMS.Tests;

/// <summary>The OPD consultation paper is built from the records and only exists once the visit is completed.</summary>
[Collection("api")]
public sealed class OpdPaperTests
{
    private readonly TestEnvironment _env;
    public OpdPaperTests(TestEnvironment env) => _env = env;
    private static string Digits(int n) => Random.Shared.NextInt64((long)Math.Pow(10, n - 1), (long)Math.Pow(10, n) - 1).ToString();

    private static async Task<JsonElement> Ok(ApiClient c, HttpMethod m, string path, object? body = null)
    {
        var (status, text) = await c.SendAsync(m, path, body);
        Assert.True((int)status is >= 200 and < 300, $"{m} {path} -> {(int)status} {text}");
        return string.IsNullOrWhiteSpace(text) ? default : JsonDocument.Parse(text).RootElement.Clone();
    }

    [Fact]
    public async Task Paper_is_refused_until_completed_and_then_carries_doctor_patient_and_visit_details()
    {
        var h = await _env.CreateHospitalAsync("OpdPaper");
        var reg = "REG" + Digits(6);
        var d = await Ok(h.Admin, HttpMethod.Post, "/api/v1/doctors", new
        {
            firstName = "Ambavaram", lastName = "Vishnavi", gender = "Female", phone = "9" + Digits(9),
            email = $"d{Guid.NewGuid():N}@h.test", department = "Medical", specialization = "Pediatrics", qualification = "MBBS, MD Pediatrics", medicalCouncilRegNo = reg,
            slotDurationMinutes = 15, opConsultationFee = 500, ipVisitFee = 800, emergencyFee = 1000,
            hospitalOpSharePercentage = 40, hospitalIpSharePercentage = 40, hospitalDiagnosticSharePercentage = 40, hospitalPharmacySharePercentage = 40,
            nationalId = Digits(12), panNumber = "ABCDE" + Digits(4) + "F", bankName = "Test Bank", bankAccountNumber = Digits(10), bankIfsc = "ABCD0123456",
            licenceFileKeys = new[] { $"h_{h.HospitalId}/licence.pdf" },
        });
        var doctorId = d.GetProperty("id").GetGuid();
        var patient = await Ok(h.Admin, HttpMethod.Post, "/api/v1/patients", new { fullName = "QA TEST Baby", title = "Ms.", age = 2, phone = "9" + Digits(9), city = "Hyderabad", addressLine1 = "Matrusri Nagar", postalCode = "500049" });
        var patientId = patient.GetProperty("id").GetGuid();
        var today = DateOnly.FromDateTime(DateTime.Now).ToString("yyyy-MM-dd");
        var appt = await Ok(h.Admin, HttpMethod.Post, "/api/v1/appointments", new { patientId, doctorId, appointmentDate = today, appointmentTime = "10:00", paymentReceived = true, paymentMode = "Cash", consultationFee = 500 });
        var id = appt.GetProperty("id").GetGuid();

        var (early, _) = await h.Admin.SendAsync(HttpMethod.Get, $"/api/v1/appointments/{id}/opd-paper");
        Assert.Equal(HttpStatusCode.BadRequest, early);

        await Ok(h.Admin, HttpMethod.Put, $"/api/v1/appointments/{id}/status?status=Completed");
        var paper = await Ok(h.Admin, HttpMethod.Get, $"/api/v1/appointments/{id}/opd-paper");
        Assert.Equal("MBBS, MD Pediatrics", paper.GetProperty("doctorQualification").GetString());
        Assert.Equal(reg, paper.GetProperty("doctorRegistrationNo").GetString());
        Assert.Contains("Ambavaram", paper.GetProperty("doctorName").GetString());
        Assert.Equal("QA TEST Baby", paper.GetProperty("patientName").GetString());
        Assert.Equal("Ms.", patient.GetProperty("title").GetString());
        Assert.False(string.IsNullOrEmpty(paper.GetProperty("uhid").GetString()));
        Assert.Contains("Matrusri Nagar", paper.GetProperty("address").GetString());
        Assert.Equal("10:00", paper.GetProperty("appointmentTime").GetString());
    }

    [Fact]
    public async Task Opening_the_paper_completes_a_checked_in_visit_and_refuses_one_not_checked_in()
    {
        var h = await _env.CreateHospitalAsync("OpdOpen");
        var d = await Ok(h.Admin, HttpMethod.Post, "/api/v1/doctors", new
        {
            firstName = "Open", lastName = "Paper", gender = "Female", phone = "9" + Digits(9),
            email = $"d{Guid.NewGuid():N}@h.test", department = "Medical", specialization = "General Medicine", qualification = "MBBS", medicalCouncilRegNo = "REG" + Digits(6),
            slotDurationMinutes = 15, opConsultationFee = 500, ipVisitFee = 800, emergencyFee = 1000,
            hospitalOpSharePercentage = 40, hospitalIpSharePercentage = 40, hospitalDiagnosticSharePercentage = 40, hospitalPharmacySharePercentage = 40,
            nationalId = Digits(12), panNumber = "ABCDE" + Digits(4) + "F", bankName = "Test Bank", bankAccountNumber = Digits(10), bankIfsc = "ABCD0123456",
            licenceFileKeys = new[] { $"h_{h.HospitalId}/licence.pdf" },
        });
        var doctorId = d.GetProperty("id").GetGuid();
        var patientId = (await Ok(h.Admin, HttpMethod.Post, "/api/v1/patients", new { fullName = "QA TEST Open", title = "Mr.", age = 30, phone = "9" + Digits(9), city = "Pune" })).GetProperty("id").GetGuid();
        var today = DateOnly.FromDateTime(DateTime.Now).ToString("yyyy-MM-dd");
        var booked = (await Ok(h.Admin, HttpMethod.Post, "/api/v1/appointments", new { patientId, doctorId, appointmentDate = today, appointmentTime = "11:00", paymentReceived = false })).GetProperty("id").GetGuid();

        var (early, _) = await h.Admin.SendAsync(HttpMethod.Post, $"/api/v1/appointments/{booked}/opd-paper");
        Assert.Equal(HttpStatusCode.BadRequest, early);

        await Ok(h.Admin, HttpMethod.Put, $"/api/v1/appointments/{booked}/status?status=Checked in");
        var paper = await Ok(h.Admin, HttpMethod.Post, $"/api/v1/appointments/{booked}/opd-paper");
        Assert.Equal("Completed", paper.GetProperty("status").GetString());
        Assert.Equal("Completed", (await Ok(h.Admin, HttpMethod.Get, $"/api/v1/appointments/{booked}")).GetProperty("status").GetString());

        // Opening it again just returns the paper.
        await Ok(h.Admin, HttpMethod.Post, $"/api/v1/appointments/{booked}/opd-paper");
    }
}
