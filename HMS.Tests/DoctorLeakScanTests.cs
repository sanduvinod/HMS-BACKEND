using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using HMS.Application.Security;
using HMS.Infrastructure.Persistence;
using HMS.Domain.Entities;
using HMS.Tests.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HMS.Tests;

/// <summary>Calls every GET route as doctor A, filling the ids with doctor B's records, and fails if anything of B's patients comes back.</summary>
[Collection("api")]
public sealed class DoctorLeakScanTests
{
    private readonly TestEnvironment _env;
    public DoctorLeakScanTests(TestEnvironment env) => _env = env;

    private static async Task<JsonElement> Ok(ApiClient c, HttpMethod m, string path, object? body = null)
    {
        var (status, text) = await c.SendAsync(m, path, body);
        Assert.True((int)status is >= 200 and < 300, $"{m} {path} -> {(int)status} {text}");
        return string.IsNullOrWhiteSpace(text) ? default : JsonDocument.Parse(text).RootElement.Clone();
    }

    private static string Digits(int n) => Random.Shared.NextInt64((long)Math.Pow(10, n - 1), (long)Math.Pow(10, n) - 1).ToString();

    private async Task<(Guid DoctorId, ApiClient Client)> NewDoctor(SeededHospital h, Guid roleId, string spec)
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
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_env.ConnectionString).Options, new NoUser());
        var employeeId = await db.Doctors.IgnoreQueryFilters().Where(x => x.Id == doctorId).Select(x => x.EmployeeId).SingleAsync();
        var issued = await Ok(h.Admin, HttpMethod.Post, $"/api/v1/access/users/from-employee/{employeeId}", new { roleIds = new[] { roleId } });
        var temporary = issued.GetProperty("temporaryPassword").GetString()!;
        var first = _env.Client(await _env.LoginAsync(issued.GetProperty("username").GetString()!, temporary));
        var changed = await Ok(first, HttpMethod.Post, "/api/v1/auth/change-password", new { currentPassword = temporary, newPassword = TestEnvironment.NewPassword });
        return (doctorId, _env.Client(changed.GetProperty("token").GetString()));
    }

    [Fact]
    public async Task No_get_route_returns_another_doctors_patient_data_to_a_doctor()
    {
        var h = await _env.CreateHospitalAsync("DocLeak");
        var tag = Guid.NewGuid().ToString("N")[..5];
        var codes = PermissionCatalog.All.Select(p => p.Code)
            .Where(c => !c.StartsWith("platform.") && c != Permissions.DoctorWorkspaceAllPatients && c != Permissions.DoctorAssignmentsManage).ToArray();
        var role = await Ok(h.Admin, HttpMethod.Post, "/api/v1/access/roles", new { name = "Wide doctor " + tag, permissions = codes });
        var roleId = role.GetProperty("id").GetGuid();
        var a = await NewDoctor(h, roleId, "Orthopedician");
        var b = await NewDoctor(h, roleId, "Cardiologist");

        async Task<Guid> Patient(string name) => (await Ok(h.Admin, HttpMethod.Post, "/api/v1/patients", new { fullName = name, gender = "Male", age = 33, phone = "9" + Digits(9), city = "Pune" })).GetProperty("id").GetGuid();
        var nameB = "LeakBeeOp" + tag; var nameBIp = "LeakBeeIp" + tag;
        var p1 = await Patient("LeakAyeOp" + tag); var p2 = await Patient(nameB); var p4 = await Patient(nameBIp);
        var today = DateOnly.FromDateTime(DateTime.Now).ToString("yyyy-MM-dd");
        async Task<Guid> Book(Guid p, Guid d, string t) => (await Ok(h.Admin, HttpMethod.Post, "/api/v1/appointments", new { patientId = p, doctorId = d, appointmentDate = today, appointmentTime = t, paymentReceived = false })).GetProperty("id").GetGuid();
        await Book(p1, a.DoctorId, "10:00"); var apptB = await Book(p2, b.DoctorId, "10:15");

        Guid admB;
        {
            var t = Guid.NewGuid().ToString("N")[..6]; var hid = h.HospitalId; admB = Guid.NewGuid();
            await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_env.ConnectionString).Options, new NoUser());
            var ward = new Ward { Id = Guid.NewGuid(), HospitalId = hid, WardCode = "W" + t, Name = "Ward " + t, Floor = "F" + t, GenderType = "Mixed", IsActive = true };
            var bed = new Bed { Id = Guid.NewGuid(), HospitalId = hid, WardId = ward.Id, BedNumber = "B" + t, Status = "Occupied", CurrentPatientId = p4 };
            db.Wards.Add(ward); db.Beds.Add(bed);
            db.Admissions.Add(new Admission { Id = admB, HospitalId = hid, AdmissionNumber = "ADM-" + t, PatientId = p4, DoctorId = b.DoctorId, BedId = bed.Id, AdmissionReason = "Fever", Status = "Admitted", RoomTier = "General", DailyRoomRate = 1000 });
            await db.SaveChangesAsync();
        }
        await Ok(h.Admin, HttpMethod.Post, "/api/v1/doctor-assignments", new { patientId = p4, doctorId = b.DoctorId, careType = "IP", reason = "test" });

        var lab = await Ok(h.Admin, HttpMethod.Post, "/api/v1/billing/services", new { name = "Leak CBC " + tag, category = "Laboratory", price = 300, isActive = true });
        var labId = lab.GetProperty("id").GetGuid();
        var nurse = await Ok(h.Admin, HttpMethod.Post, "/api/v1/employees", new
        {
            firstName = "Nurse", lastName = tag, gender = "Female", department = "Nursing", designation = "Nurse", phone = "9" + Digits(9), salary = 1000, email = $"n{tag}@h.test",
            nationalId = "2" + Digits(11), panNumber = "ABCDE1234F", bankName = "Test Bank", bankAccountNumber = "123456789012", bankIfsc = "TEST0123456", licenceFileKeys = new[] { $"h_{h.HospitalId}/licence.pdf" },
        });
        var nurseId = nurse.GetProperty("id").GetGuid();
        await Ok(h.Admin, HttpMethod.Post, "/api/v1/nursing/vitals", new { patientType = "IP", admissionId = admB, nurseEmployeeId = nurseId, pulseRate = 88 });
        var svc = await Ok(h.Admin, HttpMethod.Post, "/api/v1/nursing/services", new { patientType = "IP", admissionId = admB, requestKey = Guid.NewGuid(), nurseEmployeeId = nurseId, items = new object[] { new { serviceId = labId, quantity = 1 } } });
        var (invStatus, invText) = await h.Admin.SendAsync(HttpMethod.Post, "/api/v1/billing/op-invoices", new { patientId = p2, doctorName = "Dr B", lines = new object[] { new { serviceId = labId, quantity = 1 } } });
        var invoiceB = (int)invStatus is >= 200 and < 300 ? JsonDocument.Parse(invText).RootElement.GetProperty("id").GetGuid() : Guid.NewGuid();

        var orderB = Guid.Empty;
        {
            await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_env.ConnectionString).Options, new NoUser());
            orderB = await db.DiagnosticOrders.IgnoreQueryFilters().Where(o => o.PatientId == p2 || o.PatientId == p4).Select(o => o.Id).FirstAsync();
        }

        var markers = new[] { p2.ToString(), p4.ToString(), apptB.ToString(), admB.ToString(), invoiceB.ToString(), orderB.ToString(), nameB, nameBIp };
        var fills = new Dictionary<string, Guid[]>
        {
            ["patient"] = new[] { p2, p4 }, ["admission"] = new[] { admB }, ["appointment"] = new[] { apptB }, ["invoice"] = new[] { invoiceB }, ["order"] = new[] { orderB },
        };
        var routes = _env.Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods.Contains("GET") == true)
            .Select(e => e.RoutePattern).Where(p => p.RawText!.StartsWith("api/v1/", StringComparison.OrdinalIgnoreCase) && !p.RawText.Contains("superadmin", StringComparison.OrdinalIgnoreCase)
                // The audit log is an administrator permission (audit.read), not part of a doctor's workspace.
                && !p.RawText.Equals("api/v1/access/audit", StringComparison.OrdinalIgnoreCase))
            .GroupBy(p => p.RawText!).Select(g => g.First()).OrderBy(p => p.RawText).ToList();
        Assert.True(routes.Count > 40);

        var leaks = new List<string>(); var errors = new List<string>(); var bodies = 0;
        foreach (var pattern in routes)
        {
            var raw = pattern.RawText!;
            var names = pattern.Parameters.Select(p => p.Name).ToList();
            var candidates = new List<Dictionary<string, string>>();
            if (names.Count == 0) candidates.Add(new());
            else
            {
                var pools = names.Select(n => fills.FirstOrDefault(f => n.Contains(f.Key, StringComparison.OrdinalIgnoreCase)).Value
                    ?? (n.Equals("id", StringComparison.OrdinalIgnoreCase) ? fills.Values.SelectMany(v => v).ToArray() : null)).ToList();
                if (pools.Any(p => p == null)) continue;
                var mapped = names.Select((n, i) => (n, pools[i]!)).ToList();
                if (mapped.Count > 2) continue;
                foreach (var x in mapped[0].Item2)
                    foreach (var y in mapped.Count > 1 ? mapped[1].Item2 : new Guid[] { Guid.Empty })
                    {
                        var d = new Dictionary<string, string> { [mapped[0].n] = x.ToString() };
                        if (mapped.Count > 1) d[mapped[1].n] = y.ToString();
                        candidates.Add(d);
                    }
            }
            foreach (var c in candidates)
            {
                var path = "/" + Regex.Replace(raw, @"\{\*?(\w+)(:[^}]*)?\??\}", m => c.TryGetValue(m.Groups[1].Value, out var v) ? v : Guid.NewGuid().ToString());
                var (status, body) = await a.Client.GetAsync(path);
                if ((int)status >= 500) errors.Add($"{raw} -> {(int)status}");
                if (status == HttpStatusCode.OK) bodies++;
                foreach (var m in markers)
                    if (body.Contains(m, StringComparison.OrdinalIgnoreCase)) leaks.Add($"{path} -> {(int)status} leaks '{m[..Math.Min(14, m.Length)]}'");
            }
        }
        Assert.True(bodies > 20, "The scan should reach many endpoints.");
        Assert.True(leaks.Count == 0, "Doctor A can read doctor B's patients through:\n" + string.Join("\n", leaks.Distinct()));
        Assert.True(errors.Count == 0, "Server errors:\n" + string.Join("\n", errors.Distinct()));
    }
}
