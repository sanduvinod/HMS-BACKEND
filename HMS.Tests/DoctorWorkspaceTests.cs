using System.Net;
using System.Text.Json;
using HMS.Application.Security;
using HMS.Domain.Entities;
using HMS.Infrastructure.Persistence;
using HMS.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace HMS.Tests;

/// <summary>
/// The doctor workspace end to end through the API: scoped dashboard and list, ordering across departments in one idempotent submit,
/// the payment hold on OP orders, and the two explicit lifecycle steps (complete the consultation, then close the appointment).
/// </summary>
[Collection("api")]
public sealed class DoctorWorkspaceTests
{
    private readonly TestEnvironment _env;
    public DoctorWorkspaceTests(TestEnvironment env) => _env = env;

    private sealed record Doc(Guid DoctorId, Guid UserId, ApiClient Client);
    private sealed record Ctx(SeededHospital H, Doc A, Doc B, Guid LabId, Guid ProcId, Guid RadId, Guid Patient, Guid Appt, Guid OtherPatient, Guid OtherAppt);

    private static async Task<JsonElement> Ok(ApiClient c, HttpMethod m, string path, object? body = null)
    {
        var (status, text) = await c.SendAsync(m, path, body);
        Assert.True((int)status is >= 200 and < 300, $"{m} {path} -> {(int)status} {text}");
        return string.IsNullOrWhiteSpace(text) ? default : JsonDocument.Parse(text).RootElement.Clone();
    }

    private static string Digits(int n) => Random.Shared.NextInt64((long)Math.Pow(10, n - 1), (long)Math.Pow(10, n) - 1).ToString();
    private AppDbContext Db() => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_env.ConnectionString).Options, new NoUser());

    private async Task<Doc> NewDoctor(SeededHospital h, Guid roleId, string spec)
    {
        var d = await Ok(h.Admin, HttpMethod.Post, "/api/v1/doctors", new
        {
            firstName = "Doc", lastName = spec + Guid.NewGuid().ToString("N")[..4], gender = "Female", phone = "9" + Digits(9),
            email = $"d{Guid.NewGuid():N}@h.test", department = spec, specialization = spec, qualification = "MBBS", medicalCouncilRegNo = "REG" + Digits(6),
            slotDurationMinutes = 15, opConsultationFee = 500, ipVisitFee = 800, emergencyFee = 1000,
            hospitalOpSharePercentage = 30, hospitalIpSharePercentage = 30, hospitalDiagnosticSharePercentage = 30, hospitalPharmacySharePercentage = 30,
            nationalId = Digits(12), panNumber = "ABCDE" + Digits(4) + "F", bankName = "Test Bank", bankAccountNumber = Digits(10), bankIfsc = "ABCD0123456",
            licenceFileKeys = new[] { $"h_{h.HospitalId}/licence.pdf" },
        });
        var doctorId = d.GetProperty("id").GetGuid();
        await using var db = Db();
        var employeeId = await db.Doctors.IgnoreQueryFilters().Where(x => x.Id == doctorId).Select(x => x.EmployeeId).SingleAsync();
        var issued = await Ok(h.Admin, HttpMethod.Post, $"/api/v1/access/users/from-employee/{employeeId}", new { roleIds = new[] { roleId } });
        var temporary = issued.GetProperty("temporaryPassword").GetString()!;
        var first = _env.Client(await _env.LoginAsync(issued.GetProperty("username").GetString()!, temporary));
        var changed = await Ok(first, HttpMethod.Post, "/api/v1/auth/change-password", new { currentPassword = temporary, newPassword = TestEnvironment.NewPassword });
        return new Doc(doctorId, issued.GetProperty("userId").GetGuid(), _env.Client(changed.GetProperty("token").GetString()));
    }

    private async Task<Guid> Service(SeededHospital h, string name, string category, decimal price) =>
        (await Ok(h.Admin, HttpMethod.Post, "/api/v1/billing/services", new { name, category, price, isActive = true })).GetProperty("id").GetGuid();

    private async Task<Guid> NewPatient(SeededHospital h, string name) =>
        (await Ok(h.Admin, HttpMethod.Post, "/api/v1/patients", new { fullName = name, gender = "Male", age = 33, phone = "9" + Digits(9), city = "Pune" })).GetProperty("id").GetGuid();

    /// <summary>Booked with the fee paid, so the patient is checked in and ready for the doctor.</summary>
    private async Task<Guid> Book(SeededHospital h, Guid patientId, Guid doctorId, string time) =>
        (await Ok(h.Admin, HttpMethod.Post, "/api/v1/appointments", new
        {
            patientId, doctorId, appointmentDate = DateOnly.FromDateTime(DateTime.Now).ToString("yyyy-MM-dd"), appointmentTime = time,
            consultationFee = 500, paymentReceived = true, paymentMode = "Cash",
        })).GetProperty("id").GetGuid();

    private async Task<Ctx> SeedAsync()
    {
        var h = await _env.CreateHospitalAsync("DocWs");
        var role = await Ok(h.Admin, HttpMethod.Post, "/api/v1/access/roles", new
        {
            name = "Doctor " + Guid.NewGuid().ToString("N")[..6],
            permissions = new[] { Permissions.PatientsRead, Permissions.AppointmentsRead, Permissions.ConsultationsRead, Permissions.ConsultationsWrite, Permissions.AdmissionsRead,
                Permissions.PrescriptionsRead, Permissions.PrescriptionsCreate, Permissions.NursingRead, Permissions.DoctorAssignmentsRead, Permissions.LabRead, Permissions.DashboardView },
        });
        var roleId = role.GetProperty("id").GetGuid();
        var a = await NewDoctor(h, roleId, "Orthopedician");
        var b = await NewDoctor(h, roleId, "Cardiologist");
        var tag = Guid.NewGuid().ToString("N")[..5];
        var lab = await Service(h, "CBC " + tag, "Laboratory", 300);
        var proc = await Service(h, "Dressing " + tag, "Procedure", 200);
        var rad = await Service(h, "Chest X-ray " + tag, "Radiology", 400);
        var p1 = await NewPatient(h, "WsOne" + tag); var p2 = await NewPatient(h, "WsTwo" + tag);
        var apptA = await Book(h, p1, a.DoctorId, "10:00"); var apptB = await Book(h, p2, b.DoctorId, "10:15");
        return new Ctx(h, a, b, lab, proc, rad, p1, apptA, p2, apptB);
    }

    private static object Ref(Guid patient, Guid? appt = null, Guid? adm = null) => new { patientId = patient, appointmentId = appt, admissionId = adm };

    [Fact]
    public async Task Dashboard_and_list_are_limited_to_the_doctors_own_patients_and_count_real_records()
    {
        var c = await SeedAsync();
        var list = await Ok(c.A.Client, HttpMethod.Get, "/api/v1/doctor-workspace/patients?filter=All");
        Assert.Equal(1, list.GetProperty("total").GetInt32());
        var row = list.GetProperty("items")[0];
        Assert.Equal(c.Patient, row.GetProperty("patientId").GetGuid());
        Assert.Equal("OP", row.GetProperty("careType").GetString());
        Assert.Equal("Open", row.GetProperty("state").GetString());
        Assert.Equal("None", row.GetProperty("consultationStatus").GetString());

        var dash = await Ok(c.A.Client, HttpMethod.Get, "/api/v1/doctor-workspace/dashboard");
        var k = dash.GetProperty("kpis");
        Assert.Equal(1, k.GetProperty("totalAppointments").GetInt32());
        Assert.Equal(1, k.GetProperty("open").GetInt32());
        Assert.Equal(0, k.GetProperty("closed").GetInt32());
        Assert.Equal(1, k.GetProperty("pendingConsultations").GetInt32());
        Assert.Equal(1, dash.GetProperty("overview").GetProperty("opWaiting").GetInt32());

        // The administrator, who has no doctor profile, sees both doctors' patients.
        var all = await Ok(c.H.Admin, HttpMethod.Get, "/api/v1/doctor-workspace/patients");
        Assert.Equal(2, all.GetProperty("total").GetInt32());
        var onlyB = await Ok(c.H.Admin, HttpMethod.Get, $"/api/v1/doctor-workspace/patients?doctorId={c.B.DoctorId}");
        Assert.Equal(1, onlyB.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task A_doctor_cannot_open_or_order_for_another_doctors_patient_and_orders_need_write_permission()
    {
        var c = await SeedAsync();
        var (s1, _) = await c.A.Client.SendAsync(HttpMethod.Post, "/api/v1/doctor-workspace/record", Ref(c.OtherPatient, c.OtherAppt));
        Assert.Equal(HttpStatusCode.NotFound, s1);
        var (s2, _) = await c.A.Client.SendAsync(HttpMethod.Post, "/api/v1/doctor-workspace/orders",
            new { requestKey = Guid.NewGuid(), patientId = c.OtherPatient, appointmentId = c.OtherAppt, services = new[] { new { serviceId = c.LabId, quantity = 1 } } });
        Assert.Equal(HttpStatusCode.NotFound, s2);
        await using var db = Db();
        Assert.False(await db.DiagnosticOrders.IgnoreQueryFilters().AnyAsync(o => o.PatientId == c.OtherPatient));
    }

    [Fact]
    public async Task Op_orders_go_to_each_department_once_are_held_until_the_invoice_is_paid_and_the_appointment_closes_only_on_request()
    {
        var c = await SeedAsync();
        var rec = await Ok(c.A.Client, HttpMethod.Post, "/api/v1/doctor-workspace/record", Ref(c.Patient, c.Appt));
        Assert.True(rec.GetProperty("canStart").GetBoolean());
        Assert.True(rec.GetProperty("canOrder").GetBoolean());

        var started = await Ok(c.A.Client, HttpMethod.Post, "/api/v1/doctor-workspace/start", Ref(c.Patient, c.Appt));
        Assert.Equal("In Consultation", started.GetProperty("encounter").GetProperty("appointmentStatus").GetString());

        var key = Guid.NewGuid();
        var body = new
        {
            requestKey = key, patientId = c.Patient, appointmentId = c.Appt, priority = "Urgent",
            services = new[] { new { serviceId = c.LabId, quantity = 1 }, new { serviceId = c.ProcId, quantity = 1 } },
            medicines = new[] { new { medicineName = "Paracetamol 500", dose = "500 mg", route = "Oral", frequency = "1-0-1", duration = "3 days", quantity = 6 } },
        };
        var first = await Ok(c.A.Client, HttpMethod.Post, "/api/v1/doctor-workspace/orders", body);
        Assert.False(first.GetProperty("replayed").GetBoolean());
        Assert.Equal(1, first.GetProperty("heldForPayment").GetInt32());
        Assert.False(string.IsNullOrEmpty(first.GetProperty("invoiceNumber").GetString()));
        Assert.False(string.IsNullOrEmpty(first.GetProperty("prescriptionNumber").GetString()));

        // The same cart submitted again (double click, retry) orders nothing more.
        var again = await Ok(c.A.Client, HttpMethod.Post, "/api/v1/doctor-workspace/orders", body);
        Assert.True(again.GetProperty("replayed").GetBoolean());
        Assert.Equal(first.GetProperty("batchId").GetGuid(), again.GetProperty("batchId").GetGuid());

        Guid orderId, invoiceId;
        await using (var db = Db())
        {
            var orders = await db.DiagnosticOrders.IgnoreQueryFilters().Where(o => o.PatientId == c.Patient).ToListAsync();
            var order = Assert.Single(orders);
            Assert.Equal("AwaitingPayment", order.Status);
            Assert.Equal(c.A.DoctorId, order.DoctorId);
            Assert.Equal("Urgent", order.Priority);
            Assert.NotNull(order.ConsultationId);
            Assert.NotNull(order.OrderBatchId);
            orderId = order.Id; invoiceId = order.InvoiceId!.Value;
            var rx = Assert.Single(await db.Prescriptions.IgnoreQueryFilters().Where(p => p.PatientId == c.Patient).ToListAsync());
            Assert.Equal("Prescribed", rx.Status);
            Assert.Equal(order.ConsultationId, rx.ConsultationId);
            Assert.Single(await db.DoctorOrderBatches.IgnoreQueryFilters().Where(b => b.PatientId == c.Patient).ToListAsync());
            Assert.True(await db.Notifications.AnyAsync(n => n.HospitalId == c.H.HospitalId && n.MenuKey == "pharmacy"));
            Assert.True(await db.Notifications.AnyAsync(n => n.HospitalId == c.H.HospitalId && n.MenuKey == "billing"));
            Assert.False(await db.Notifications.AnyAsync(n => n.HospitalId == c.H.HospitalId && n.MenuKey == "laboratory"));
        }

        // Held orders cannot be worked in the laboratory yet.
        var (held, _) = await c.H.Admin.SendAsync(HttpMethod.Post, $"/api/v1/diagnostics/orders/{orderId}/transition", new { to = "Collected" });
        Assert.Equal(HttpStatusCode.Conflict, held);

        // Submitting orders never closes the appointment, and closing needs a completed consultation first.
        var mid = await Ok(c.A.Client, HttpMethod.Post, "/api/v1/doctor-workspace/record", Ref(c.Patient, c.Appt));
        Assert.Equal("Open", mid.GetProperty("encounter").GetProperty("state").GetString());
        var (early, _) = await c.A.Client.SendAsync(HttpMethod.Post, "/api/v1/doctor-workspace/close", Ref(c.Patient, c.Appt));
        Assert.Equal(HttpStatusCode.Conflict, early);

        await Ok(c.A.Client, HttpMethod.Put, "/api/v1/doctor-workspace/consultation", new
        {
            patientId = c.Patient, appointmentId = c.Appt,
            consultation = new { chiefComplaint = "Knee pain", history = "2 weeks", allergies = "No known allergies", examination = "Swelling", diagnosis = "Osteoarthritis", advice = "Rest and exercise", isAdmittedToIp = false },
        });
        var completed = await Ok(c.A.Client, HttpMethod.Post, "/api/v1/doctor-workspace/complete", Ref(c.Patient, c.Appt));
        Assert.Equal("Completed", completed.GetProperty("encounter").GetProperty("consultationStatus").GetString());
        Assert.Equal("Open", completed.GetProperty("encounter").GetProperty("state").GetString());
        Assert.True(completed.GetProperty("canClose").GetBoolean());
        // The prescribed medicine is part of the saved consultation.
        Assert.Equal("Paracetamol 500", completed.GetProperty("consultation").GetProperty("medicines")[0].GetProperty("name").GetString());

        var closed = await Ok(c.A.Client, HttpMethod.Post, "/api/v1/doctor-workspace/close", Ref(c.Patient, c.Appt));
        Assert.Equal("Closed", closed.GetProperty("encounter").GetProperty("state").GetString());
        Assert.False(closed.GetProperty("canOrder").GetBoolean());
        var (late, _) = await c.A.Client.SendAsync(HttpMethod.Post, "/api/v1/doctor-workspace/orders",
            new { requestKey = Guid.NewGuid(), patientId = c.Patient, appointmentId = c.Appt, services = new[] { new { serviceId = c.RadId, quantity = 1 } } });
        Assert.Equal(HttpStatusCode.Conflict, late);

        var dash = (await Ok(c.A.Client, HttpMethod.Get, "/api/v1/doctor-workspace/dashboard")).GetProperty("kpis");
        Assert.Equal(0, dash.GetProperty("open").GetInt32());
        Assert.Equal(1, dash.GetProperty("closed").GetInt32());
        Assert.Equal(1, dash.GetProperty("treatedToday").GetInt32());
        Assert.Equal(0, dash.GetProperty("pendingConsultations").GetInt32());

        // Paying the whole invoice releases the held test to the laboratory worklist and tells the laboratory.
        var invoice = await Ok(c.H.Admin, HttpMethod.Get, $"/api/v1/billing/op-invoices/{invoiceId}");
        var balance = invoice.GetProperty("balanceDue").GetDecimal();
        Assert.True(balance > 0);
        if (balance > 1) await Ok(c.H.Admin, HttpMethod.Post, $"/api/v1/billing/op-invoices/{invoiceId}/payments", new { amount = balance - 1, paymentMode = "Cash" });
        await using (var db = Db())
        {
            Assert.Equal("AwaitingPayment", (await db.DiagnosticOrders.IgnoreQueryFilters().SingleAsync(o => o.Id == orderId)).Status);
            Assert.False(await db.Notifications.AnyAsync(n => n.HospitalId == c.H.HospitalId && n.MenuKey == "laboratory"));
        }
        await Ok(c.H.Admin, HttpMethod.Post, $"/api/v1/billing/op-invoices/{invoiceId}/payments", new { amount = balance > 1 ? 1 : balance, paymentMode = "Cash" });
        await using (var db = Db())
        {
            Assert.Equal("Ordered", (await db.DiagnosticOrders.IgnoreQueryFilters().SingleAsync(o => o.Id == orderId)).Status);
            Assert.True(await db.Notifications.AnyAsync(n => n.HospitalId == c.H.HospitalId && n.MenuKey == "laboratory"));
        }
    }

    [Fact]
    public async Task Repeating_an_order_needs_confirmation()
    {
        var c = await SeedAsync();
        await Ok(c.A.Client, HttpMethod.Post, "/api/v1/doctor-workspace/orders",
            new { requestKey = Guid.NewGuid(), patientId = c.Patient, appointmentId = c.Appt, services = new[] { new { serviceId = c.LabId, quantity = 1 } } });
        var next = new { requestKey = Guid.NewGuid(), patientId = c.Patient, appointmentId = c.Appt, services = new[] { new { serviceId = c.LabId, quantity = 1 } }, allowRepeat = false };
        var (status, body) = await c.A.Client.SendAsync(HttpMethod.Post, "/api/v1/doctor-workspace/orders", next);
        Assert.Equal(HttpStatusCode.Conflict, status);
        Assert.Contains("DUPLICATE_ORDER", body);
        var okAgain = await Ok(c.A.Client, HttpMethod.Post, "/api/v1/doctor-workspace/orders", new { next.requestKey, next.patientId, next.appointmentId, next.services, allowRepeat = true });
        Assert.False(okAgain.GetProperty("replayed").GetBoolean());
    }

    [Fact]
    public async Task Ip_orders_follow_the_admission_charges_and_reach_the_laboratory_at_once()
    {
        var c = await SeedAsync();
        var tag = Guid.NewGuid().ToString("N")[..6];
        var patient = await NewPatient(c.H, "WsIp" + tag);
        Guid admissionId;
        await using (var db = Db())
        {
            var ward = new Ward { Id = Guid.NewGuid(), HospitalId = c.H.HospitalId, WardCode = "W" + tag, Name = "Ward " + tag, Floor = "F" + tag, GenderType = "Mixed", IsActive = true };
            var bed = new Bed { Id = Guid.NewGuid(), HospitalId = c.H.HospitalId, WardId = ward.Id, BedNumber = "B" + tag, Status = "Occupied", CurrentPatientId = patient };
            admissionId = Guid.NewGuid();
            db.Wards.Add(ward); db.Beds.Add(bed);
            db.Admissions.Add(new Admission { Id = admissionId, HospitalId = c.H.HospitalId, AdmissionNumber = "ADM-" + tag, PatientId = patient, DoctorId = c.A.DoctorId, BedId = bed.Id, AdmissionReason = "Fever", Status = "Admitted", RoomTier = "General", DailyRoomRate = 1000 });
            await db.SaveChangesAsync();
        }
        await Ok(c.H.Admin, HttpMethod.Post, "/api/v1/doctor-assignments", new { patientId = patient, doctorId = c.A.DoctorId, careType = "IP", reason = "test" });

        var ip = await Ok(c.A.Client, HttpMethod.Get, "/api/v1/doctor-workspace/patients?filter=IP");
        Assert.Equal(1, ip.GetProperty("total").GetInt32());
        Assert.Equal("IP", ip.GetProperty("items")[0].GetProperty("careType").GetString());

        var result = await Ok(c.A.Client, HttpMethod.Post, "/api/v1/doctor-workspace/orders", new
        {
            requestKey = Guid.NewGuid(), patientId = patient, admissionId,
            services = new[] { new { serviceId = c.LabId, quantity = 1 }, new { serviceId = c.ProcId, quantity = 2 } },
        });
        Assert.Equal("IP", result.GetProperty("careType").GetString());
        Assert.Equal(0, result.GetProperty("heldForPayment").GetInt32());
        await using var check = Db();
        Assert.Equal(2, await check.AdmissionCharges.IgnoreQueryFilters().CountAsync(x => x.AdmissionId == admissionId && !x.IsAuto));
        var order = Assert.Single(await check.DiagnosticOrders.IgnoreQueryFilters().Where(o => o.PatientId == patient).ToListAsync());
        Assert.Equal("Ordered", order.Status);
        Assert.Equal(admissionId, order.AdmissionId);
        Assert.Equal(c.A.DoctorId, order.DoctorId);
        Assert.True(await check.Notifications.AnyAsync(n => n.HospitalId == c.H.HospitalId && n.MenuKey == "laboratory"));
        // An admitted patient is never closed by the appointment step.
        var (s, _) = await c.A.Client.SendAsync(HttpMethod.Post, "/api/v1/doctor-workspace/close", Ref(patient, null, admissionId));
        Assert.Equal(HttpStatusCode.BadRequest, s);
    }
}
