using System.Text.Json;
using HMS.Application.Common;
using HMS.Application.Common.Interfaces;
using HMS.Domain.Entities;
using HMS.Tests.Infrastructure;
using Xunit;

namespace HMS.Tests;

/// <summary>The API decides which action buttons a row offers, from its status and the user's permissions.</summary>
[Collection("api")]
public sealed class RowActionsTests
{
    private readonly TestEnvironment _env;
    public RowActionsTests(TestEnvironment env) => _env = env;
    private static string Digits(int n) => Random.Shared.NextInt64((long)Math.Pow(10, n - 1), (long)Math.Pow(10, n) - 1).ToString();

    private sealed class FakeUser : ICurrentUserService
    {
        private readonly HashSet<string> _has;
        public FakeUser(params string[] has) => _has = has.ToHashSet();
        public Guid? UserId => Guid.NewGuid();
        public string? Username => "t";
        public Guid? HospitalId => Guid.NewGuid();
        public bool IsPlatformAdmin => false;
        public bool Has(string permission) => _has.Contains(permission);
        public string? IpAddress => null;
    }

    private static Appointment Appt(string status, DateOnly date) => new() { Status = status, AppointmentDate = date };

    [Fact]
    public void Appointment_actions_follow_the_flow_and_the_users_permissions()
    {
        var today = new DateOnly(2026, 12, 13);
        var all = new FakeUser("appointments.update_status", "billing.create", "billing.read");
        Assert.Equal(new[] { "view", "check_in", "reschedule", "cancel" }, RowActions.Appointment(Appt("Booked", today), all, false, today));
        Assert.Equal(new[] { "view", "reschedule", "cancel" }, RowActions.Appointment(Appt("Booked", today.AddDays(2)), all, false, today)); // too early to check in
        Assert.Equal(new[] { "view", "opd" }, RowActions.Appointment(Appt("Checked in", today), all, false, today));
        Assert.Equal(new[] { "view", "opd", "bill" }, RowActions.Appointment(Appt("Completed", today), all, false, today));
        Assert.Equal(new[] { "view", "opd", "invoice" }, RowActions.Appointment(Appt("Completed", today), all, true, today));
        Assert.Equal(new[] { "view" }, RowActions.Appointment(Appt("Cancelled", today), all, false, today));

        var readOnly = new FakeUser();
        Assert.Equal(new[] { "view" }, RowActions.Appointment(Appt("Booked", today), readOnly, false, today));
        Assert.Equal(new[] { "view" }, RowActions.Appointment(Appt("Checked in", today), readOnly, false, today));
        Assert.Equal(new[] { "view", "opd" }, RowActions.Appointment(Appt("Completed", today), readOnly, false, today)); // a completed paper only needs read
    }

    [Fact]
    public void Bill_actions_depend_on_status_balance_and_permissions()
    {
        var cashier = new FakeUser("billing.collect");
        Assert.Equal(new[] { "view", "invoice", "collect" }, RowActions.OpInvoice(100, cashier));
        Assert.Equal(new[] { "view", "invoice" }, RowActions.OpInvoice(0, cashier));
        var ward = new FakeUser("admissions.charges.add", "admissions.discharge", "billing.collect");
        Assert.Equal(new[] { "view", "invoice", "add_services", "collect", "discharge" }, RowActions.Admission("Admitted", 50, ward));
        Assert.Equal(new[] { "view", "invoice", "collect" }, RowActions.Admission("Discharged", 50, ward));
    }

    [Fact]
    public void Diagnostic_actions_follow_the_order_status()
    {
        var lab = new FakeUser("lab.collect", "lab.results");
        DiagnosticOrder O(string s, bool recv = false) => new() { Department = "Laboratory", Status = s, ExternalReceivedAtUtc = recv ? DateTime.UtcNow : null };
        Assert.Equal(new[] { "collect_sample", "cancel" }, RowActions.Diagnostic(O("Ordered"), lab));
        Assert.Equal(new[] { "enter_values", "send_external", "cancel" }, RowActions.Diagnostic(O("Collected"), lab));
        Assert.Equal(new[] { "result_received", "bring_back", "cancel" }, RowActions.Diagnostic(O("ExternalSent"), lab));
        Assert.Equal(new[] { "enter_values", "bring_back", "cancel" }, RowActions.Diagnostic(O("ExternalSent", true), lab));
        Assert.Equal(new[] { "generate_report", "view" }, RowActions.Diagnostic(O("Completed"), lab));
        Assert.Empty(RowActions.Diagnostic(O("Ordered"), new FakeUser()));
    }

    [Fact]
    public async Task The_appointment_list_returns_allowedActions_that_change_with_the_visit()
    {
        var h = await _env.CreateHospitalAsync("Actions");
        async Task<JsonElement> Ok(HttpMethod m, string p, object? b = null) { var (s, t) = await h.Admin.SendAsync(m, p, b); Assert.True((int)s is >= 200 and < 300, $"{p} -> {(int)s} {t}"); return string.IsNullOrWhiteSpace(t) ? default : JsonDocument.Parse(t).RootElement.Clone(); }
        var d = await Ok(HttpMethod.Post, "/api/v1/doctors", new
        {
            firstName = "Act", lastName = "Ions", gender = "Female", phone = "9" + Digits(9), email = $"d{Guid.NewGuid():N}@h.test", department = "Medical", specialization = "General Medicine",
            qualification = "MBBS", medicalCouncilRegNo = "REG" + Digits(6), slotDurationMinutes = 15, opConsultationFee = 500, ipVisitFee = 800, emergencyFee = 1000,
            hospitalOpSharePercentage = 40, hospitalIpSharePercentage = 40, hospitalDiagnosticSharePercentage = 40, hospitalPharmacySharePercentage = 40,
            nationalId = Digits(12), panNumber = "ABCDE" + Digits(4) + "F", bankName = "Test Bank", bankAccountNumber = Digits(10), bankIfsc = "ABCD0123456", licenceFileKeys = new[] { $"h_{h.HospitalId}/licence.pdf" },
        });
        var patientId = (await Ok(HttpMethod.Post, "/api/v1/patients", new { fullName = "QA TEST Actions", title = "Mr.", age = 30, phone = "9" + Digits(9), city = "Pune" })).GetProperty("id").GetGuid();
        var today = DateOnly.FromDateTime(DateTime.Now).ToString("yyyy-MM-dd");
        var id = (await Ok(HttpMethod.Post, "/api/v1/appointments", new { patientId, doctorId = d.GetProperty("id").GetGuid(), appointmentDate = today, appointmentTime = "09:30", paymentReceived = false })).GetProperty("id").GetGuid();

        async Task<string[]> Actions() => (await Ok(HttpMethod.Get, $"/api/v1/appointments/{id}")).GetProperty("allowedActions").EnumerateArray().Select(x => x.GetString()!).ToArray();
        Assert.Equal(new[] { "view", "check_in", "reschedule", "cancel" }, await Actions());
        await Ok(HttpMethod.Put, $"/api/v1/appointments/{id}/status?status=Checked in");
        Assert.Equal(new[] { "view", "opd" }, await Actions());
        await Ok(HttpMethod.Post, $"/api/v1/appointments/{id}/opd-paper");
        Assert.Equal(new[] { "view", "opd", "bill" }, await Actions());
    }
}
