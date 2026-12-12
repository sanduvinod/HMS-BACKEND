using System.Net;
using System.Text.Json;
using HMS.Domain.Entities;
using HMS.Infrastructure.Persistence;
using HMS.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace HMS.Tests;

public sealed partial class NursingCareTests
{
    private AppDbContext Db() => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_env.ConnectionString).Options, new NoUser());

    private async Task<Guid> DoctorOfAsync(Guid hospitalId)
    {
        await using var db = Db();
        return await db.Doctors.IgnoreQueryFilters().Where(d => d.HospitalId == hospitalId).Select(d => d.Id).FirstAsync();
    }

    private async Task<Guid> TodayAppointmentAsync(Ctx c, Guid doctorId)
    {
        await using var db = Db();
        var ap = new Appointment
        {
            Id = Guid.NewGuid(), HospitalId = c.H.HospitalId, TokenNumber = "T" + Random.Shared.Next(100, 999), PatientId = c.PatientId, PatientName = "Asha Patient", PatientPhone = "9111111111",
            DoctorId = doctorId, DoctorName = "Doc", AppointmentDate = DateOnly.FromDateTime(DateTime.Now), AppointmentTime = "10:00", PaymentMode = "Cash", Status = "Booked",
        };
        db.Appointments.Add(ap);
        await db.SaveChangesAsync();
        return ap.Id;
    }

    [Fact]
    public async Task Current_vitals_return_the_latest_and_previous_readings()
    {
        var c = await SeedAsync();
        var empty = await Ok(c.Nurse.Client, HttpMethod.Get, $"/api/v1/nursing/vitals/current?patientId={c.PatientId}");
        Assert.Equal(JsonValueKind.Null, empty.GetProperty("latest").ValueKind);
        Assert.False(empty.GetProperty("recordedToday").GetBoolean());

        await Ok(c.Nurse.Client, HttpMethod.Post, "/api/v1/nursing/vitals", new { patientType = "IP", admissionId = c.AdmissionId, pulseRate = 80 });
        await Ok(c.Nurse.Client, HttpMethod.Post, "/api/v1/nursing/vitals", new { patientType = "IP", admissionId = c.AdmissionId, pulseRate = 92 });
        var cur = await Ok(c.Nurse.Client, HttpMethod.Get, $"/api/v1/nursing/vitals/current?patientId={c.PatientId}");
        Assert.Equal(92, cur.GetProperty("latest").GetProperty("pulseRate").GetInt32());
        Assert.Equal(80, cur.GetProperty("previous").GetProperty("pulseRate").GetInt32());
        Assert.True(cur.GetProperty("recordedToday").GetBoolean());
        Assert.Equal(c.AdmissionId, cur.GetProperty("latest").GetProperty("admissionId").GetGuid());
    }

    [Fact]
    public async Task Vitals_can_be_recorded_for_an_op_appointment_and_listed_by_it()
    {
        var c = await SeedAsync();
        var doctor = await DoctorOfAsync(c.H.HospitalId);
        var appointment = await TodayAppointmentAsync(c, doctor);
        var v = await Ok(c.H.Admin, HttpMethod.Post, "/api/v1/nursing/vitals",
            new { patientType = "OP", appointmentId = appointment, nurseEmployeeId = c.Nurse.EmployeeId, pulseRate = 74, spo2 = 99 });
        Assert.Equal("OP", v.GetProperty("patientType").GetString());
        Assert.Equal(appointment, v.GetProperty("appointmentId").GetGuid());
        Assert.Equal(c.Nurse.EmployeeId, v.GetProperty("nurseEmployeeId").GetGuid());
        var list = await Ok(c.H.Admin, HttpMethod.Get, $"/api/v1/nursing/vitals?patientId={c.PatientId}");
        Assert.Equal(1, list.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task A_patient_can_be_assigned_and_reassigned_to_a_doctor_and_nurse_for_ip_and_op()
    {
        var c = await SeedAsync();
        var doctor = await DoctorOfAsync(c.H.HospitalId);

        // IP: doctor + nurse; the nurse is also written to the admission's nurse assignment.
        var a = await Ok(c.Nurse.Client, HttpMethod.Put, "/api/v1/nursing/assignments/patients",
            new { patientType = "IP", admissionId = c.AdmissionId, doctorId = doctor, nurseEmployeeId = c.Nurse.EmployeeId, note = "Review fever" });
        Assert.Equal(doctor, a.GetProperty("doctorId").GetGuid());
        Assert.StartsWith("Dr. Doc", a.GetProperty("doctorName").GetString());
        Assert.Equal(c.Nurse.EmployeeId, a.GetProperty("nurseEmployeeId").GetGuid());
        Assert.Equal(0, a.GetProperty("reassignCount").GetInt32());
        var admissionNurses = await Ok(c.H.Admin, HttpMethod.Get, "/api/v1/nursing/assignments");
        Assert.Contains(admissionNurses.EnumerateArray(), x => x.GetProperty("admissionId").GetGuid() == c.AdmissionId && x.GetProperty("nurseEmployeeId").GetGuid() == c.Nurse.EmployeeId);

        // Reassign the nurse only: the doctor stays, the same row is reused.
        var b = await Ok(c.H.Admin, HttpMethod.Put, "/api/v1/nursing/assignments/patients",
            new { patientType = "IP", admissionId = c.AdmissionId, nurseEmployeeId = c.Other.EmployeeId });
        Assert.Equal(a.GetProperty("id").GetGuid(), b.GetProperty("id").GetGuid());
        Assert.Equal(doctor, b.GetProperty("doctorId").GetGuid());
        Assert.Equal(c.Other.EmployeeId, b.GetProperty("nurseEmployeeId").GetGuid());
        Assert.Equal(1, b.GetProperty("reassignCount").GetInt32());

        // OP: the appointment gets its own assignment and the board shows the nurse and doctor.
        var appointment = await TodayAppointmentAsync(c, doctor);
        await Ok(c.H.Admin, HttpMethod.Put, "/api/v1/nursing/assignments/patients",
            new { patientType = "OP", appointmentId = appointment, doctorId = doctor, nurseEmployeeId = c.Nurse.EmployeeId });
        var board = await Ok(c.H.Admin, HttpMethod.Get, "/api/v1/nursing/board?type=OP");
        var row = board.GetProperty("items").EnumerateArray().Single(x => x.GetProperty("appointmentId").GetGuid() == appointment);
        Assert.Equal(c.Nurse.EmployeeId, row.GetProperty("nurseEmployeeId").GetGuid());
        Assert.Equal("Patient", row.GetProperty("nurseSource").GetString());
        Assert.Equal(doctor, row.GetProperty("assignedDoctorId").GetGuid());

        var page = await Ok(c.H.Admin, HttpMethod.Get, $"/api/v1/nursing/assignments/patients?patientId={c.PatientId}&paged=true");
        Assert.Equal(2, page.GetProperty("totalCount").GetInt32());
        var byDoctor = await Ok(c.H.Admin, HttpMethod.Get, $"/api/v1/nursing/assignments/patients?doctorId={doctor}&type=OP");
        Assert.Equal(1, byDoctor.GetArrayLength());

        foreach (var bad in new object[]
        {
            new { patientType = "IP", admissionId = c.AdmissionId },
            new { patientType = "IP", admissionId = c.AdmissionId, doctorId = Guid.NewGuid() },
            new { patientType = "IP", admissionId = c.AdmissionId, nurseEmployeeId = doctor },
        })
        {
            var (s, _) = await c.H.Admin.SendAsync(HttpMethod.Put, "/api/v1/nursing/assignments/patients", bad);
            Assert.Equal(HttpStatusCode.BadRequest, s);
        }
    }

    [Fact]
    public async Task Assigning_a_doctor_notifies_the_doctor_workspace_and_is_audited()
    {
        var c = await SeedAsync();
        var doctor = await DoctorOfAsync(c.H.HospitalId);
        var body = new { patientType = "IP", admissionId = c.AdmissionId, doctorId = doctor, nurseEmployeeId = c.Nurse.EmployeeId };
        await Ok(c.Nurse.Client, HttpMethod.Put, "/api/v1/nursing/assignments/patients", body);
        await Ok(c.Nurse.Client, HttpMethod.Put, "/api/v1/nursing/assignments/patients", body); // same doctor again: no second notification

        await using var db = Db();
        var notes = await db.Notifications.Where(n => n.HospitalId == c.H.HospitalId && n.MenuKey == "doctor-workspace").ToListAsync();
        var note = Assert.Single(notes);
        Assert.Equal("Patient assigned", note.Title);
        Assert.Contains("Asha Patient", note.Message);
        Assert.Contains("Dr. Doc", note.Message);

        await Ok(c.H.Admin, HttpMethod.Put, "/api/v1/nursing/assignments/patients", new { patientType = "IP", admissionId = c.AdmissionId, nurseEmployeeId = c.Other.EmployeeId });
        Assert.Single(await db.Notifications.Where(n => n.HospitalId == c.H.HospitalId && n.MenuKey == "doctor-workspace").ToListAsync());

        var actions = await db.AuditEvents.IgnoreQueryFilters().Where(a => a.HospitalId == c.H.HospitalId && a.EntityType == nameof(PatientAssignment)).Select(a => a.Action).ToListAsync();
        Assert.Contains("nursing.patient_assigned", actions);
        Assert.Contains("nursing.patient_reassigned", actions);
    }

    [Fact]
    public async Task Another_hospital_cannot_see_or_use_the_vitals_and_assignments()
    {
        var c = await SeedAsync();
        var doctor = await DoctorOfAsync(c.H.HospitalId);
        await Ok(c.Nurse.Client, HttpMethod.Post, "/api/v1/nursing/vitals", new { patientType = "IP", admissionId = c.AdmissionId, pulseRate = 80 });
        await Ok(c.H.Admin, HttpMethod.Put, "/api/v1/nursing/assignments/patients", new { patientType = "IP", admissionId = c.AdmissionId, doctorId = doctor });

        var intruder = await _env.CreateHospitalAsync("Intruder");
        var vitals = await Ok(intruder.Admin, HttpMethod.Get, $"/api/v1/nursing/vitals?patientId={c.PatientId}");
        Assert.Equal(0, vitals.GetProperty("totalCount").GetInt32());
        var cur = await Ok(intruder.Admin, HttpMethod.Get, $"/api/v1/nursing/vitals/current?patientId={c.PatientId}");
        Assert.Equal(JsonValueKind.Null, cur.GetProperty("latest").ValueKind);
        var list = await Ok(intruder.Admin, HttpMethod.Get, $"/api/v1/nursing/assignments/patients?patientId={c.PatientId}&paged=true");
        Assert.Equal(0, list.GetProperty("totalCount").GetInt32());

        var (s1, _) = await intruder.Admin.SendAsync(HttpMethod.Post, "/api/v1/nursing/vitals", new { patientType = "IP", admissionId = c.AdmissionId, pulseRate = 70 });
        Assert.Equal(HttpStatusCode.NotFound, s1);
        var (s2, _) = await intruder.Admin.SendAsync(HttpMethod.Put, "/api/v1/nursing/assignments/patients", new { patientType = "IP", admissionId = c.AdmissionId, doctorId = doctor });
        Assert.Equal(HttpStatusCode.NotFound, s2);

        // The intruder's own admin cannot assign another hospital's doctor either.
        await using var db = Db();
        Assert.Equal(1, await db.PatientAssignments.IgnoreQueryFilters().CountAsync(a => a.PatientId == c.PatientId));
    }

    [Fact]
    public async Task Vitals_and_assignments_need_the_right_permissions()
    {
        var c = await SeedAsync();
        var doctor = await DoctorOfAsync(c.H.HospitalId);
        var reader = await NurseAsync(c.H, new[] { "nursing.read" });
        var none = await NurseAsync(c.H, new[] { "patients.read" });
        var doctorOnly = await NurseAsync(c.H, new[] { "consultations.read" });
        var assign = new { patientType = "IP", admissionId = c.AdmissionId, doctorId = doctor };
        var vitals = new { patientType = "IP", admissionId = c.AdmissionId, pulseRate = 80 };

        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.SendAsync(HttpMethod.Put, "/api/v1/nursing/assignments/patients", assign)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.SendAsync(HttpMethod.Post, "/api/v1/nursing/vitals", vitals)).Status);
        Assert.Equal(HttpStatusCode.OK, (await reader.Client.SendAsync(HttpMethod.Get, $"/api/v1/nursing/assignments/patients?patientId={c.PatientId}")).Status);

        foreach (var (m, p) in new[] { (HttpMethod.Get, $"/api/v1/nursing/vitals?patientId={c.PatientId}"), (HttpMethod.Get, $"/api/v1/nursing/vitals/current?patientId={c.PatientId}"),
                     (HttpMethod.Get, "/api/v1/nursing/assignments/patients"), (HttpMethod.Put, "/api/v1/nursing/assignments/patients"), (HttpMethod.Post, "/api/v1/nursing/vitals") })
            Assert.Equal(HttpStatusCode.Forbidden, (await none.Client.SendAsync(m, p, m == HttpMethod.Get ? null : assign)).Status);

        // A doctor (consultations.read) can read vitals and assignments but not write.
        Assert.Equal(HttpStatusCode.OK, (await doctorOnly.Client.SendAsync(HttpMethod.Get, $"/api/v1/nursing/vitals/current?patientId={c.PatientId}")).Status);
        Assert.Equal(HttpStatusCode.OK, (await doctorOnly.Client.SendAsync(HttpMethod.Get, $"/api/v1/nursing/vitals?patientId={c.PatientId}")).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await doctorOnly.Client.SendAsync(HttpMethod.Post, "/api/v1/nursing/vitals", vitals)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await doctorOnly.Client.SendAsync(HttpMethod.Put, "/api/v1/nursing/assignments/patients", assign)).Status);
    }
}
