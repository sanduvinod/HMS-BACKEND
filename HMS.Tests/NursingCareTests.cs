using System.Net;
using System.Text.Json;
using HMS.Domain.Entities;
using HMS.Infrastructure.Persistence;
using HMS.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace HMS.Tests;

[Collection("api")]
public sealed partial class NursingCareTests
{
    private readonly TestEnvironment _env;
    public NursingCareTests(TestEnvironment env) => _env = env;

    private sealed record Staff(Guid UserId, Guid EmployeeId, ApiClient Client);
    private sealed record Ctx(SeededHospital H, Guid FloorId, string FloorName, Guid AdmissionId, Guid PatientId, Guid OtherAdmissionId, Staff Nurse, Staff Other, Guid LabId, Guid GeneralId);

    private static async Task<JsonElement> Ok(ApiClient c, HttpMethod m, string path, object? body = null)
    {
        var (status, text) = await c.SendAsync(m, path, body);
        Assert.True((int)status is >= 200 and < 300, $"{m} {path} -> {(int)status} {text}");
        return string.IsNullOrWhiteSpace(text) ? default : JsonDocument.Parse(text).RootElement.Clone();
    }

    private async Task<Staff> NurseAsync(SeededHospital h, string[] permissions)
    {
        var tag = Guid.NewGuid().ToString("N")[..8];
        var role = await Ok(h.Admin, HttpMethod.Post, "/api/v1/access/roles", new { name = "Nurse role " + tag, permissions });
        var employee = await Ok(h.Admin, HttpMethod.Post, "/api/v1/employees", new
        {
            firstName = "Nurse", lastName = tag, gender = "Female", department = "Nursing", designation = "Nurse",
            phone = "9" + Random.Shared.NextInt64(100000000, 999999999), salary = 1000, email = $"nurse.{tag}@hospital.test", nationalId = "2" + Random.Shared.NextInt64(10000000000, 99999999999),
            panNumber = "ABCDE1234F", bankName = "Test Bank", bankAccountNumber = "123456789012", bankIfsc = "TEST0123456", licenceFileKeys = new[] { $"h_{h.HospitalId}/licence.pdf" },
        });
        var employeeId = employee.GetProperty("id").GetGuid();
        var issued = await Ok(h.Admin, HttpMethod.Post, $"/api/v1/access/users/from-employee/{employeeId}", new { roleIds = new[] { role.GetProperty("id").GetGuid() } });
        var username = issued.GetProperty("username").GetString()!;
        var temporary = issued.GetProperty("temporaryPassword").GetString()!;
        var first = _env.Client(await _env.LoginAsync(username, temporary));
        var changed = await Ok(first, HttpMethod.Post, "/api/v1/auth/change-password", new { currentPassword = temporary, newPassword = TestEnvironment.NewPassword });
        return new Staff(issued.GetProperty("userId").GetGuid(), employeeId, _env.Client(changed.GetProperty("token").GetString()));
    }

    private async Task<Ctx> SeedAsync()
    {
        var h = await _env.CreateHospitalAsync("NursCare");
        var tag = Guid.NewGuid().ToString("N")[..6];
        var floorName = "Floor " + tag;
        var floor = await Ok(h.Admin, HttpMethod.Post, "/api/v1/floors", new { name = floorName, sortOrder = 1, isActive = true, servesOutpatients = false });
        var floorId = floor.GetProperty("id").GetGuid();
        var otherFloor = await Ok(h.Admin, HttpMethod.Post, "/api/v1/floors", new { name = "Other " + tag, sortOrder = 2, isActive = true, servesOutpatients = false });

        var perms = new[] { "nursing.read", "nursing.write" };
        var nurse = await NurseAsync(h, perms);
        var other = await NurseAsync(h, perms);
        await Ok(h.Admin, HttpMethod.Post, $"/api/v1/floors/{floorId}/duty", new { nurseEmployeeId = nurse.EmployeeId });
        await Ok(h.Admin, HttpMethod.Post, $"/api/v1/floors/{otherFloor.GetProperty("id").GetGuid()}/duty", new { nurseEmployeeId = other.EmployeeId });

        var lab = await Ok(h.Admin, HttpMethod.Post, "/api/v1/billing/services", new { name = "CBC " + tag, category = "Laboratory", price = 350, isActive = true });
        var general = await Ok(h.Admin, HttpMethod.Post, "/api/v1/billing/services", new { name = "Dressing " + tag, category = "General", price = 120, isActive = true });

        var hid = h.HospitalId;
        var patientId = Guid.NewGuid();
        var (admissionId, otherAdmissionId) = (Guid.NewGuid(), Guid.NewGuid());
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_env.ConnectionString).Options, new NoUser());
        var emp = new Employee
        {
            Id = Guid.NewGuid(), HospitalId = hid, EmployeeCode = "DR" + tag, FirstName = "Doc", LastName = tag, Gender = "Male", Department = "OPD", Designation = "Doctor",
            JoiningDate = DateOnly.FromDateTime(DateTime.Today), Salary = 1, Phone = "9000000000", IsActive = true,
            NationalId = "234512345678", PanNumber = "ABCDE1234F", BankName = "Test Bank", BankAccountNumber = "123456789012", BankIfsc = "TEST0123456", LicenceFileKeys = new[] { $"h_{hid}/licence.pdf" },
        };
        var doctor = new Doctor { Id = Guid.NewGuid(), HospitalId = hid, EmployeeId = emp.Id, DoctorCode = "D" + tag, Specialization = "General", Qualification = "MBBS", MedicalCouncilRegNo = "R" + tag, SlotDurationMinutes = 15, IsActive = true };
        Patient P(Guid id, string name) => new() { Id = id, HospitalId = hid, Uhid = "U" + id.ToString("N")[..8], FullName = name, Title = "Ms.", Gender = "Female", Phone = "9111111111", AgeYears = 40, IsActive = true };
        var otherPatientId = Guid.NewGuid();
        var ward = new Ward { Id = Guid.NewGuid(), HospitalId = hid, WardCode = "W" + tag, Name = "Ward " + tag, Floor = floorName, GenderType = "Mixed", IsActive = true };
        var ward2 = new Ward { Id = Guid.NewGuid(), HospitalId = hid, WardCode = "X" + tag, Name = "Ward2 " + tag, Floor = "Other " + tag, GenderType = "Mixed", IsActive = true };
        var bed1 = new Bed { Id = Guid.NewGuid(), HospitalId = hid, WardId = ward.Id, BedNumber = "B1", Status = "Occupied", CurrentPatientId = patientId };
        var bed2 = new Bed { Id = Guid.NewGuid(), HospitalId = hid, WardId = ward2.Id, BedNumber = "B2", Status = "Occupied", CurrentPatientId = otherPatientId };
        Admission A(Guid id, Guid pid, Bed bed, string no) => new()
        {
            Id = id, HospitalId = hid, AdmissionNumber = no, PatientId = pid, DoctorId = doctor.Id, BedId = bed.Id, AdmissionReason = "Fever", Status = "Admitted", RoomTier = "General", DailyRoomRate = 1000,
        };
        db.Employees.Add(emp); db.Doctors.Add(doctor);
        db.Patients.AddRange(P(patientId, "Asha Patient"), P(otherPatientId, "Ravi Patient"));
        db.Wards.AddRange(ward, ward2); db.Beds.AddRange(bed1, bed2);
        db.Admissions.AddRange(A(admissionId, patientId, bed1, "ADM-" + tag), A(otherAdmissionId, otherPatientId, bed2, "ADX-" + tag));
        await db.SaveChangesAsync();
        return new Ctx(h, floorId, floorName, admissionId, patientId, otherAdmissionId, nurse, other, lab.GetProperty("id").GetGuid(), general.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task A_nurse_sees_only_the_patients_on_the_floor_they_are_on_duty()
    {
        var c = await SeedAsync();
        var mine = await Ok(c.Nurse.Client, HttpMethod.Get, "/api/v1/nursing/board");
        var items = mine.GetProperty("items").EnumerateArray().ToList();
        Assert.Single(items);
        Assert.Equal("Asha Patient", items[0].GetProperty("patientName").GetString());
        Assert.Equal("IP", items[0].GetProperty("type").GetString());
        Assert.Equal(c.FloorName, items[0].GetProperty("floor").GetString());
        Assert.Equal(c.Nurse.EmployeeId, items[0].GetProperty("nurseEmployeeId").GetGuid());
        Assert.True(mine.GetProperty("scope").GetProperty("restricted").GetBoolean());

        var all = await Ok(c.H.Admin, HttpMethod.Get, "/api/v1/nursing/board?type=IP");
        Assert.True(all.GetProperty("items").GetArrayLength() >= 2);

        var (status, _) = await c.Nurse.Client.SendAsync(HttpMethod.Post, "/api/v1/nursing/vitals",
            new { patientType = "IP", admissionId = c.OtherAdmissionId, pulseRate = 80 });
        Assert.Equal(HttpStatusCode.Forbidden, status);
    }

    [Fact]
    public async Task Vitals_are_linked_to_the_patient_and_nurse_and_kept_as_history()
    {
        var c = await SeedAsync();
        var v = await Ok(c.Nurse.Client, HttpMethod.Post, "/api/v1/nursing/vitals",
            new { patientType = "IP", admissionId = c.AdmissionId, temperatureC = 38.4, pulseRate = 96, systolicBp = 128, diastolicBp = 84, spo2 = 97 });
        Assert.Equal(c.PatientId, v.GetProperty("patientId").GetGuid());
        Assert.Equal(c.Nurse.EmployeeId, v.GetProperty("nurseEmployeeId").GetGuid());
        Assert.StartsWith("Nurse", v.GetProperty("nurseName").GetString());

        var board = await Ok(c.Nurse.Client, HttpMethod.Get, "/api/v1/nursing/board");
        Assert.Equal("Done", board.GetProperty("items")[0].GetProperty("vitalsStatus").GetString());
        Assert.Equal(1, board.GetProperty("kpis").GetProperty("completedVitals").GetInt32());

        await Ok(c.Nurse.Client, HttpMethod.Post, "/api/v1/nursing/vitals", new { patientType = "IP", admissionId = c.AdmissionId, pulseRate = 90 });
        var history = await Ok(c.Nurse.Client, HttpMethod.Get, $"/api/v1/nursing/vitals?patientId={c.PatientId}");
        Assert.Equal(2, history.GetProperty("totalCount").GetInt32());

        foreach (var bad in new object[]
        {
            new { patientType = "IP", admissionId = c.AdmissionId },
            new { patientType = "IP", admissionId = c.AdmissionId, spo2 = 140 },
            new { patientType = "IP", admissionId = c.AdmissionId, systolicBp = 120 },
            new { patientType = "IP", admissionId = c.AdmissionId, systolicBp = 80, diastolicBp = 90 },
        })
        {
            var (s, _) = await c.Nurse.Client.SendAsync(HttpMethod.Post, "/api/v1/nursing/vitals", bad);
            Assert.Equal(HttpStatusCode.BadRequest, s);
        }
    }

    [Fact]
    public async Task Assigning_vitals_names_the_nurse_until_the_vitals_are_recorded()
    {
        var c = await SeedAsync();
        await Ok(c.H.Admin, HttpMethod.Post, "/api/v1/nursing/vitals/assign", new { patientType = "IP", admissionId = c.AdmissionId, nurseEmployeeId = c.Nurse.EmployeeId, note = "Before rounds" });
        var before = await Ok(c.H.Admin, HttpMethod.Get, "/api/v1/nursing/board?type=IP&vitals=Pending");
        var row = before.GetProperty("items").EnumerateArray().First(i => i.GetProperty("admissionId").GetGuid() == c.AdmissionId);
        Assert.Equal("Vitals", row.GetProperty("nurseSource").GetString());
        Assert.Equal(c.Nurse.EmployeeId, row.GetProperty("nurseEmployeeId").GetGuid());

        await Ok(c.Nurse.Client, HttpMethod.Post, "/api/v1/nursing/vitals", new { patientType = "IP", admissionId = c.AdmissionId, pulseRate = 72 });
        var after = await Ok(c.H.Admin, HttpMethod.Get, "/api/v1/nursing/board?type=IP&vitals=Done");
        Assert.Contains(after.GetProperty("items").EnumerateArray(), i => i.GetProperty("admissionId").GetGuid() == c.AdmissionId);
    }

    [Fact]
    public async Task Services_added_by_a_nurse_reach_ip_billing_and_the_laboratory_once()
    {
        var c = await SeedAsync();
        var key = Guid.NewGuid();
        var body = new { patientType = "IP", admissionId = c.AdmissionId, requestKey = key, items = new object[] { new { serviceId = c.LabId, quantity = 1 }, new { serviceId = c.GeneralId, quantity = 2 } } };
        var first = await Ok(c.Nurse.Client, HttpMethod.Post, "/api/v1/nursing/services", body);
        Assert.Equal(2, first.GetArrayLength());
        var lab = first.EnumerateArray().First(r => r.GetProperty("group").GetString() == "Laboratory");
        Assert.Single(lab.GetProperty("orders").EnumerateArray());
        Assert.Equal(350m, lab.GetProperty("unitPrice").GetDecimal());

        var again = await Ok(c.Nurse.Client, HttpMethod.Post, "/api/v1/nursing/services", body);
        Assert.Equal(2, again.GetArrayLength());

        var admission = await Ok(c.H.Admin, HttpMethod.Get, $"/api/v1/admissions/{c.AdmissionId}");
        var charges = admission.GetProperty("charges").EnumerateArray().Where(x => x.GetProperty("description").GetString()!.StartsWith("CBC") || x.GetProperty("description").GetString()!.StartsWith("Dressing")).ToList();
        Assert.Equal(2, charges.Count);

        var worklist = await Ok(c.H.Admin, HttpMethod.Get, "/api/v1/diagnostics/orders?department=Laboratory");
        Assert.Contains(worklist.GetProperty("items").EnumerateArray(), o => o.GetProperty("testName").GetString()!.StartsWith("CBC") && o.GetProperty("patientName").GetString() == "Asha Patient");

        var (dup, dupBody) = await c.Nurse.Client.SendAsync(HttpMethod.Post, "/api/v1/nursing/services",
            new { patientType = "IP", admissionId = c.AdmissionId, requestKey = Guid.NewGuid(), items = new object[] { new { serviceId = c.LabId, quantity = 1 } } });
        Assert.Equal(HttpStatusCode.Conflict, dup);
        Assert.Contains("DUPLICATE_SERVICE", dupBody);

        var board = await Ok(c.Nurse.Client, HttpMethod.Get, "/api/v1/nursing/board");
        Assert.Equal(1, board.GetProperty("kpis").GetProperty("labOpen").GetInt32());
        Assert.Equal(2, board.GetProperty("kpis").GetProperty("servicesToday").GetInt32());
    }

    [Fact]
    public async Task A_lab_order_from_nursing_notifies_the_laboratory()
    {
        var c = await SeedAsync();
        await Ok(c.Nurse.Client, HttpMethod.Post, "/api/v1/nursing/services",
            new { patientType = "IP", admissionId = c.AdmissionId, requestKey = Guid.NewGuid(), items = new object[] { new { serviceId = c.LabId, quantity = 1 } } });
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_env.ConnectionString).Options, new NoUser());
        var n = await db.Notifications.CountAsync(x => x.HospitalId == c.H.HospitalId && x.MenuKey == "laboratory" && x.Message.Contains("Asha Patient"));
        Assert.Equal(1, n);
    }
}
