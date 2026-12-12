using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using HMS.Application.Security;
using HMS.Domain.Entities;
using HMS.Infrastructure.Persistence;
using HMS.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace HMS.Tests;

/// <summary>Doctor-level data isolation: a doctor reaches only the patients assigned to them, enforced by the server.</summary>
[Collection("api")]
public sealed class DoctorIsolationTests
{
    private readonly TestEnvironment _env;
    public DoctorIsolationTests(TestEnvironment env) => _env = env;

    private sealed record Doc(Guid DoctorId, Guid UserId, ApiClient Client);
    private sealed record Ctx(SeededHospital H, Doc A, Doc B, Guid P1, Guid P2, Guid ApptA, Guid ApptB, Guid AdmA, Guid AdmB, Guid P3, Guid P4);

    private static async Task<JsonElement> Ok(ApiClient c, HttpMethod m, string path, object? body = null)
    {
        var (status, text) = await c.SendAsync(m, path, body);
        Assert.True((int)status is >= 200 and < 300, $"{m} {path} -> {(int)status} {text}");
        return string.IsNullOrWhiteSpace(text) ? default : JsonDocument.Parse(text).RootElement.Clone();
    }

    private static string Digits(int n) => Random.Shared.NextInt64((long)Math.Pow(10, n - 1), (long)Math.Pow(10, n) - 1).ToString();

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
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_env.ConnectionString).Options, new NoUser());
        var employeeId = await db.Doctors.IgnoreQueryFilters().Where(x => x.Id == doctorId).Select(x => x.EmployeeId).SingleAsync();
        var issued = await Ok(h.Admin, HttpMethod.Post, $"/api/v1/access/users/from-employee/{employeeId}", new { roleIds = new[] { roleId } });
        var temporary = issued.GetProperty("temporaryPassword").GetString()!;
        var first = _env.Client(await _env.LoginAsync(issued.GetProperty("username").GetString()!, temporary));
        var changed = await Ok(first, HttpMethod.Post, "/api/v1/auth/change-password", new { currentPassword = temporary, newPassword = TestEnvironment.NewPassword });
        return new Doc(doctorId, issued.GetProperty("userId").GetGuid(), _env.Client(changed.GetProperty("token").GetString()));
    }

    private async Task<Guid> NewPatient(SeededHospital h, string name) =>
        (await Ok(h.Admin, HttpMethod.Post, "/api/v1/patients", new { fullName = name, gender = "Male", age = 33, phone = "9" + Digits(9), city = "Pune" })).GetProperty("id").GetGuid();

    private async Task<Guid> Book(SeededHospital h, Guid patientId, Guid doctorId, string time) =>
        (await Ok(h.Admin, HttpMethod.Post, "/api/v1/appointments", new
        {
            patientId, doctorId, appointmentDate = DateOnly.FromDateTime(DateTime.Now).ToString("yyyy-MM-dd"), appointmentTime = time, paymentReceived = false,
        })).GetProperty("id").GetGuid();

    private async Task<Guid> SeedAdmission(SeededHospital h, Guid patientId, Guid doctorId)
    {
        var tag = Guid.NewGuid().ToString("N")[..6]; var hid = h.HospitalId; var id = Guid.NewGuid();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_env.ConnectionString).Options, new NoUser());
        var ward = new Ward { Id = Guid.NewGuid(), HospitalId = hid, WardCode = "W" + tag, Name = "Ward " + tag, Floor = "F" + tag, GenderType = "Mixed", IsActive = true };
        var bed = new Bed { Id = Guid.NewGuid(), HospitalId = hid, WardId = ward.Id, BedNumber = "B" + tag, Status = "Occupied", CurrentPatientId = patientId };
        db.Wards.Add(ward); db.Beds.Add(bed);
        db.Admissions.Add(new Admission { Id = id, HospitalId = hid, AdmissionNumber = "ADM-" + tag, PatientId = patientId, DoctorId = doctorId, BedId = bed.Id, AdmissionReason = "Fever", Status = "Admitted", RoomTier = "General", DailyRoomRate = 1000 });
        await db.SaveChangesAsync();
        return id;
    }

    private Task Assign(SeededHospital h, Guid patientId, Guid doctorId, string careType) =>
        Ok(h.Admin, HttpMethod.Post, "/api/v1/doctor-assignments", new { patientId, doctorId, careType, reason = "test" });

    private async Task<Ctx> SeedAsync()
    {
        var h = await _env.CreateHospitalAsync("DocIso");
        var role = await Ok(h.Admin, HttpMethod.Post, "/api/v1/access/roles", new
        {
            name = "Doctor " + Guid.NewGuid().ToString("N")[..6],
            permissions = new[] { Permissions.PatientsRead, Permissions.PatientsUpdate, Permissions.AppointmentsRead, Permissions.AppointmentsUpdateStatus, Permissions.ConsultationsRead,
                Permissions.ConsultationsWrite, Permissions.AdmissionsRead, Permissions.NursingRead, Permissions.PrescriptionsRead, Permissions.DoctorAssignmentsRead, Permissions.LabRead,
                Permissions.BillingRead, Permissions.BillingCollect, Permissions.MembershipsRead, Permissions.MembershipsSell, Permissions.PharmacyDispense, Permissions.DashboardView, Permissions.ReportsCashRead, Permissions.DoctorPaymentsRead, Permissions.DoctorPaymentsManage,
                Permissions.MrdRead, Permissions.MrdManage, Permissions.EquipmentRead },
        });
        var roleId = role.GetProperty("id").GetGuid();
        var a = await NewDoctor(h, roleId, "Orthopedician");
        var b = await NewDoctor(h, roleId, "Cardiologist");
        var tag = Guid.NewGuid().ToString("N")[..5];
        var p1 = await NewPatient(h, "IsoOne" + tag); var p2 = await NewPatient(h, "IsoTwo" + tag);
        var p3 = await NewPatient(h, "IsoIpA" + tag); var p4 = await NewPatient(h, "IsoIpB" + tag);
        // Booking assigns the patient to the booked doctor (OP).
        var apptA = await Book(h, p1, a.DoctorId, "10:00"); var apptB = await Book(h, p2, b.DoctorId, "10:15");
        var admA = await SeedAdmission(h, p3, a.DoctorId); var admB = await SeedAdmission(h, p4, b.DoctorId);
        await Assign(h, p3, a.DoctorId, "IP"); await Assign(h, p4, b.DoctorId, "IP");
        return new Ctx(h, a, b, p1, p2, apptA, apptB, admA, admB, p3, p4);
    }

    private static async Task<(HttpStatusCode, string)> Get(ApiClient c, string path) => await c.GetAsync(path);

    [Fact]
    public async Task Doctor_sees_only_assigned_patients_in_every_patient_list()
    {
        var c = await SeedAsync();
        foreach (var path in new[] { "/api/v1/patients", "/api/v1/patients?page=1&pageSize=100", "/api/v1/patients?search=Iso&page=1&pageSize=100" })
        {
            var (s, body) = await Get(c.A.Client, path);
            Assert.Equal(HttpStatusCode.OK, s);
            Assert.Contains(c.P1.ToString(), body);
            Assert.Contains(c.P3.ToString(), body);
            Assert.DoesNotContain(c.P2.ToString(), body);
            Assert.DoesNotContain(c.P4.ToString(), body);
        }
        // The administrator is unaffected.
        var (_, all) = await Get(c.H.Admin, "/api/v1/patients?page=1&pageSize=100");
        Assert.Contains(c.P2.ToString(), all);
    }

    [Fact]
    public async Task Doctor_cannot_open_another_doctors_patient_by_id_url_or_history()
    {
        var c = await SeedAsync();
        Assert.Equal(HttpStatusCode.OK, (await Get(c.A.Client, $"/api/v1/patients/{c.P1}")).Item1);
        Assert.Equal(HttpStatusCode.NotFound, (await Get(c.A.Client, $"/api/v1/patients/{c.P2}")).Item1);
        Assert.Equal(HttpStatusCode.NotFound, (await Get(c.A.Client, $"/api/v1/patients/{c.P2}/history")).Item1);
        Assert.Equal(HttpStatusCode.NotFound, (await Get(c.A.Client, $"/api/v1/patients/{Guid.NewGuid()}")).Item1);
        var put = await c.A.Client.SendAsync(HttpMethod.Put, $"/api/v1/patients/{c.P2}", new { fullName = "Hijacked" });
        Assert.Equal(HttpStatusCode.NotFound, put.Status);
        var (_, still) = await Get(c.H.Admin, $"/api/v1/patients/{c.P2}");
        Assert.DoesNotContain("Hijacked", still);
    }

    [Fact]
    public async Task Doctor_appointments_are_own_and_a_supplied_doctor_id_is_ignored()
    {
        var c = await SeedAsync();
        foreach (var path in new[] { "/api/v1/appointments", $"/api/v1/appointments?doctorId={c.B.DoctorId}", $"/api/v1/appointments?page=1&doctorId={c.B.DoctorId}" })
        {
            var (s, body) = await Get(c.A.Client, path);
            Assert.Equal(HttpStatusCode.OK, s);
            // Naming another doctor can only narrow what the caller may see, never widen it.
            if (!path.Contains("doctorId")) Assert.Contains(c.ApptA.ToString(), body);
            Assert.DoesNotContain(c.ApptB.ToString(), body);
        }
        Assert.Equal(HttpStatusCode.NotFound, (await Get(c.A.Client, $"/api/v1/appointments/{c.ApptB}")).Item1);
        var st = await c.A.Client.SendAsync(HttpMethod.Put, $"/api/v1/appointments/{c.ApptB}/status?status=Cancelled&reason=x");
        Assert.Equal(HttpStatusCode.NotFound, st.Status);
    }

    [Fact]
    public async Task Doctor_cannot_write_consultations_for_other_patients_or_under_another_doctor()
    {
        var c = await SeedAsync();
        object Body(Guid patient, Guid doctor) => new { kind = "Consultation", status = "Draft", patientId = patient, doctorId = doctor, chiefComplaint = "Pain", diagnosis = "" };
        Assert.False((await c.A.Client.SendAsync(HttpMethod.Post, "/api/v1/clinical/consultations", Body(c.P2, c.A.DoctorId))).Status is >= (HttpStatusCode)200 and < (HttpStatusCode)300);
        Assert.False((await c.A.Client.SendAsync(HttpMethod.Post, "/api/v1/clinical/consultations", Body(c.P1, c.B.DoctorId))).Status is >= (HttpStatusCode)200 and < (HttpStatusCode)300);
        var own = await Ok(c.A.Client, HttpMethod.Post, "/api/v1/clinical/consultations", Body(c.P1, c.A.DoctorId));
        var other = await Ok(c.H.Admin, HttpMethod.Post, "/api/v1/clinical/consultations", Body(c.P2, c.B.DoctorId));
        var otherId = other.GetProperty("id").GetGuid();

        foreach (var path in new[] { "/api/v1/clinical/consultations", "/api/v1/clinical/consultations?paged=true", $"/api/v1/clinical/consultations?doctorId={c.B.DoctorId}", $"/api/v1/clinical/consultations?patientId={c.P2}" })
        {
            var (s, body) = await Get(c.A.Client, path);
            Assert.Equal(HttpStatusCode.OK, s);
            if (!path.Contains("doctorId") && !path.Contains("patientId")) Assert.Contains(own.GetProperty("id").GetString()!, body);
            Assert.DoesNotContain(otherId.ToString(), body);
        }
        Assert.Equal(HttpStatusCode.NotFound, (await Get(c.A.Client, $"/api/v1/clinical/consultations/{otherId}")).Item1);
        Assert.Equal(HttpStatusCode.NotFound, (await c.A.Client.SendAsync(HttpMethod.Put, $"/api/v1/clinical/consultations/{otherId}", Body(c.P2, c.A.DoctorId))).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await c.A.Client.SendAsync(HttpMethod.Post, $"/api/v1/clinical/consultations/{otherId}/finalize")).Status);
    }

    [Fact]
    public async Task Ip_admissions_follow_the_ip_assignment()
    {
        var c = await SeedAsync();
        var (s, list) = await Get(c.A.Client, "/api/v1/admissions?paged=true");
        Assert.Equal(HttpStatusCode.OK, s);
        Assert.Contains(c.AdmA.ToString(), list);
        Assert.DoesNotContain(c.AdmB.ToString(), list);
        var (_, plain) = await Get(c.A.Client, "/api/v1/admissions");
        Assert.DoesNotContain(c.AdmB.ToString(), plain);
        Assert.Equal(HttpStatusCode.OK, (await Get(c.A.Client, $"/api/v1/admissions/{c.AdmA}")).Item1);
        Assert.Equal(HttpStatusCode.NotFound, (await Get(c.A.Client, $"/api/v1/admissions/{c.AdmB}")).Item1);
        Assert.False((await c.A.Client.SendAsync(HttpMethod.Post, $"/api/v1/admissions/{c.AdmB}/discharge")).Status is >= (HttpStatusCode)200 and < (HttpStatusCode)300);
        var (_, entries) = await Get(c.A.Client, $"/api/v1/nursing/entries?admissionId={c.AdmB}&paged=true");
        Assert.DoesNotContain(c.AdmB.ToString(), entries);
        // An OP-only assignment does not open the patient's IP admission.
        var (_, vitals) = await Get(c.A.Client, $"/api/v1/nursing/vitals?patientId={c.P4}");
        Assert.DoesNotContain(c.P4.ToString(), vitals);
    }

    [Fact]
    public async Task Missing_garbage_expired_and_stale_tokens_are_refused()
    {
        var c = await SeedAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, (await Get(_env.Client(null), "/api/v1/patients")).Item1);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Get(_env.Client("not.a.token"), "/api/v1/patients")).Item1);
        var stamp = await _env.SecurityStampOfAsync(c.A.UserId);
        var expired = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken("HMS", "HMS-Clients",
            new[] { new Claim(ClaimTypes.NameIdentifier, c.A.UserId.ToString()), new Claim("security_stamp", stamp), new Claim("hospital_id", c.H.HospitalId.ToString()) },
            notBefore: DateTime.UtcNow.AddHours(-2), expires: DateTime.UtcNow.AddHours(-1),
            signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_env.JwtSecret)), SecurityAlgorithms.HmacSha256)));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Get(_env.Client(expired), "/api/v1/patients")).Item1);
        var stale = _env.MintToken(c.A.UserId, "old-stamp", c.H.HospitalId);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Get(_env.Client(stale), "/api/v1/patients")).Item1);
    }

    [Fact]
    public async Task Reassignment_moves_access_keeps_history_and_the_original_consultation()
    {
        var c = await SeedAsync();
        var consult = await Ok(c.A.Client, HttpMethod.Post, "/api/v1/clinical/consultations",
            new { kind = "Consultation", status = "Draft", patientId = c.P1, doctorId = c.A.DoctorId, chiefComplaint = "Knee", diagnosis = "" });
        var consultId = consult.GetProperty("id").GetGuid();

        await Ok(c.H.Admin, HttpMethod.Post, "/api/v1/doctor-assignments/reassign", new { patientId = c.P1, toDoctorId = c.B.DoctorId, careType = "OP", reason = "Specialist change" });

        Assert.Equal(HttpStatusCode.NotFound, (await Get(c.A.Client, $"/api/v1/patients/{c.P1}")).Item1);
        Assert.DoesNotContain(c.P1.ToString(), (await Get(c.A.Client, "/api/v1/patients?page=1&pageSize=100")).Item2);
        Assert.Equal(HttpStatusCode.OK, (await Get(c.B.Client, $"/api/v1/patients/{c.P1}")).Item1);
        // The old doctor cannot add to the record any more, but the record keeps its original doctor and stays readable to its author.
        Assert.Equal(HttpStatusCode.NotFound, (await c.A.Client.SendAsync(HttpMethod.Post, $"/api/v1/clinical/consultations/{consultId}/finalize")).Status);
        var original = await Ok(c.A.Client, HttpMethod.Get, $"/api/v1/clinical/consultations/{consultId}");
        Assert.Equal(c.A.DoctorId, original.GetProperty("doctorId").GetGuid());
        var viaNew = await Ok(c.B.Client, HttpMethod.Get, $"/api/v1/clinical/consultations/{consultId}");
        Assert.Equal(c.A.DoctorId, viaNew.GetProperty("doctorId").GetGuid());

        var history = await Ok(c.H.Admin, HttpMethod.Get, $"/api/v1/doctor-assignments/patient/{c.P1}/history");
        var rows = history.EnumerateArray().Where(x => x.GetProperty("careType").GetString() == "OP").ToList();
        Assert.Equal(2, rows.Count);
        Assert.Single(rows, x => x.GetProperty("isActive").GetBoolean() && x.GetProperty("doctorId").GetGuid() == c.B.DoctorId);
        Assert.Single(rows, x => !x.GetProperty("isActive").GetBoolean() && x.GetProperty("doctorId").GetGuid() == c.A.DoctorId);
    }

    [Fact]
    public async Task Billing_memberships_pharmacy_and_hospital_wide_figures_follow_the_assignment()
    {
        var c = await SeedAsync();
        Guid inv1 = Guid.NewGuid(), inv2 = Guid.NewGuid(), mem2 = Guid.NewGuid(), sale1 = Guid.NewGuid(), sale2 = Guid.NewGuid(), walk = Guid.NewGuid();
        var tag = Guid.NewGuid().ToString("N")[..6];
        // Membership needs a real plan; create one through the API and use it.
        var planJson = await Ok(c.H.Admin, HttpMethod.Post, "/api/v1/memberships/plans", new { name = "Gold" + tag, months = 12, purchaseFee = 0, renewalFee = 0, discountPercent = 5, includesPharmacy = false, services = new[] { "OP consultation" } });
        var planId = planJson.GetProperty("id").GetGuid();
        await using (var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_env.ConnectionString).Options, new NoUser()))
        {
                db.OpInvoices.AddRange(
                    new OpInvoice { Id = inv1, HospitalId = c.H.HospitalId, InvoiceNumber = "OP-" + tag + "1", PatientId = c.P1, PatientName = "P1", DoctorName = "Dr", NetTotal = 100, GrossSubtotal = 100, BalanceDue = 100, PaymentStatus = "Unpaid", PaymentMode = "Cash" },
                    new OpInvoice { Id = inv2, HospitalId = c.H.HospitalId, InvoiceNumber = "OP-" + tag + "2", PatientId = c.P2, PatientName = "P2", DoctorName = "Dr", NetTotal = 100, GrossSubtotal = 100, BalanceDue = 100, PaymentStatus = "Unpaid", PaymentMode = "Cash" });
                db.PharmacySales.AddRange(
                    new PharmacySale { Id = sale1, HospitalId = c.H.HospitalId, SaleNumber = "RX-" + tag + "1", PatientId = c.P1, PatientName = "S1", PrescriptionReference = "r", Subtotal = 50, Total = 50, PaymentMode = "Cash", PaymentReference = "", SaleType = "OP" },
                    new PharmacySale { Id = sale2, HospitalId = c.H.HospitalId, SaleNumber = "RX-" + tag + "2", PatientId = c.P2, PatientName = "S2", PrescriptionReference = "r", Subtotal = 50, Total = 50, PaymentMode = "Cash", PaymentReference = "", SaleType = "OP" },
                    new PharmacySale { Id = walk, HospitalId = c.H.HospitalId, SaleNumber = "RX-" + tag + "3", PatientId = null, PatientName = "Walk", PrescriptionReference = "r", Subtotal = 50, Total = 50, PaymentMode = "Cash", PaymentReference = "", SaleType = "Walk-in" });
            db.PatientMemberships.Add(new PatientMembership { Id = mem2, HospitalId = c.H.HospitalId, MembershipNumber = "MEM-" + tag, PatientId = c.P2, MembershipPlanId = planId, PlanName = "Gold", StartDate = DateOnly.FromDateTime(DateTime.Now), EndDate = DateOnly.FromDateTime(DateTime.Now).AddYears(1), PaymentMode = "Cash", PaymentReference = "", PurchaseType = "Purchase" });
            await db.SaveChangesAsync();
        }

        // Invoices: lists, page totals, by id, history, advance, collect.
        foreach (var path in new[] { "/api/v1/billing/op-invoices", "/api/v1/billing/op-invoices?paged=true&pageSize=100" })
        {
            var (s, body) = await Get(c.A.Client, path);
            Assert.Equal(HttpStatusCode.OK, s);
            Assert.Contains(inv1.ToString(), body); Assert.DoesNotContain(inv2.ToString(), body);
        }
        Assert.Equal(HttpStatusCode.OK, (await Get(c.A.Client, $"/api/v1/billing/op-invoices/{inv1}")).Item1);
        Assert.Equal(HttpStatusCode.NotFound, (await Get(c.A.Client, $"/api/v1/billing/op-invoices/{inv2}")).Item1);
        Assert.Equal(HttpStatusCode.NotFound, (await Get(c.A.Client, $"/api/v1/billing/op-invoices/{inv2}/history")).Item1);
        Assert.Equal(HttpStatusCode.NotFound, (await Get(c.A.Client, $"/api/v1/billing/op-invoices/advance/{c.P2}")).Item1);
        var (collect, _) = await c.A.Client.SendAsync(HttpMethod.Post, $"/api/v1/billing/op-invoices/{inv2}/payments", new { amount = 10, paymentMode = "Cash" });
        Assert.Equal(HttpStatusCode.NotFound, collect);
        Assert.Contains(inv2.ToString(), (await Get(c.H.Admin, "/api/v1/billing/op-invoices")).Item2);

        // Pharmacy sales: own patient only; walk-in sales and other doctors' patients are hidden; return is refused.
        foreach (var path in new[] { "/api/v1/pharmacy/sales", "/api/v1/pharmacy/sales/page?page=1&pageSize=100" })
        {
            var (s, body) = await Get(c.A.Client, path);
            Assert.Equal(HttpStatusCode.OK, s);
            Assert.Contains(sale1.ToString(), body); Assert.DoesNotContain(sale2.ToString(), body); Assert.DoesNotContain(walk.ToString(), body);
        }
        var (ret, _) = await c.A.Client.SendAsync(HttpMethod.Post, $"/api/v1/pharmacy/sales/{sale2}/returns", new { saleLineId = Guid.NewGuid(), quantity = 1, reason = "x" });
        Assert.Equal(HttpStatusCode.NotFound, ret);

        // Memberships: another doctor's patient is hidden and cannot be cancelled.
        foreach (var path in new[] { "/api/v1/memberships", "/api/v1/memberships?paged=true&pageSize=100" })
        {
            var (s, body) = await Get(c.A.Client, path);
            Assert.Equal(HttpStatusCode.OK, s);
            Assert.DoesNotContain(mem2.ToString(), body);
        }
        Assert.Equal(HttpStatusCode.NotFound, (await c.A.Client.SendAsync(HttpMethod.Post, $"/api/v1/memberships/{mem2}/cancel", new { })).Item1);
        Assert.Contains(mem2.ToString(), (await Get(c.H.Admin, "/api/v1/memberships")).Item2);

        // Hospital-wide figures are closed to a doctor account; the live dashboard shows only their own day.
        var today = DateOnly.FromDateTime(DateTime.Now).ToString("yyyy-MM-dd");
        Assert.Equal(HttpStatusCode.Forbidden, (await Get(c.A.Client, $"/api/v1/reports/cash?from={today}&to={today}")).Item1);
        Assert.Equal(HttpStatusCode.Forbidden, (await Get(c.A.Client, $"/api/v1/analytics/overview?from={today}&to={today}")).Item1);
        Assert.Equal(HttpStatusCode.Forbidden, (await Get(c.A.Client, $"/api/v1/analytics/insights?from={today}&to={today}")).Item1);
        Assert.Equal(HttpStatusCode.OK, (await Get(c.H.Admin, $"/api/v1/reports/cash?from={today}&to={today}")).Item1);
        var (ls, live) = await Get(c.A.Client, $"/api/v1/analytics/live?doctorId={c.B.DoctorId}");
        Assert.Equal(HttpStatusCode.OK, ls);
        Assert.DoesNotContain("IsoTwo", live); Assert.DoesNotContain("IsoIpB", live);
        using var liveDoc = JsonDocument.Parse(live);
        Assert.True(liveDoc.RootElement.GetProperty("finance").ValueKind is JsonValueKind.Null || !liveDoc.RootElement.TryGetProperty("finance", out _));
        Assert.True(liveDoc.RootElement.GetProperty("activity").ValueKind is JsonValueKind.Null);
    }

    [Fact]
    public async Task Patient_registers_follow_the_assignment_and_equipment_stays_visible()
    {
        var c = await SeedAsync();
        Guid mrd1 = Guid.NewGuid(), mrd2 = Guid.NewGuid(), equip = Guid.NewGuid();
        var tag = Guid.NewGuid().ToString("N")[..6];
        await using (var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_env.ConnectionString).Options, new NoUser()))
        {
            RegisterRecord R(Guid id, string module, Guid? patient, string n) => new() { Id = id, HospitalId = c.H.HospitalId, RecordNumber = "REG-" + tag + n, Module = module, Status = module == "Equipment" ? "Available" : "Pending", PatientId = patient, FieldsJson = patient.HasValue ? $"{{\"patient\":\"{patient}\"}}" : "{}" };
            db.RegisterRecords.AddRange(R(mrd1, "MRD", c.P1, "1"), R(mrd2, "MRD", c.P2, "2"), R(equip, "Equipment", null, "3"));
            await db.SaveChangesAsync();
        }
        foreach (var path in new[] { "/api/v1/registers?module=MRD", "/api/v1/registers?module=MRD&paged=true&pageSize=100" })
        {
            var (s, body) = await Get(c.A.Client, path);
            Assert.Equal(HttpStatusCode.OK, s);
            Assert.Contains(mrd1.ToString(), body); Assert.DoesNotContain(mrd2.ToString(), body);
        }
        Assert.Contains(equip.ToString(), (await Get(c.A.Client, "/api/v1/registers?module=Equipment")).Item2);
        Assert.Contains(mrd2.ToString(), (await Get(c.H.Admin, "/api/v1/registers?module=MRD")).Item2);
        Assert.Equal(HttpStatusCode.NotFound, (await c.A.Client.SendAsync(HttpMethod.Post, $"/api/v1/registers/{mrd2}/status", new { status = "Complete", note = "x" })).Item1);
        // Creating a record for another doctor's patient is refused.
        var (create, _) = await c.A.Client.SendAsync(HttpMethod.Post, "/api/v1/registers", new { module = "MRD", fields = new Dictionary<string, string> { ["patient"] = c.P2.ToString(), ["encounter"] = "e", ["type"] = "t", ["date"] = "2026-12-12", ["reference"] = "r", ["owner"] = Guid.NewGuid().ToString() } });
        Assert.NotEqual(HttpStatusCode.Created, create);
    }

    [Fact]
    public async Task A_doctor_sees_only_their_own_payments_and_cannot_pay_or_settle()
    {
        var c = await SeedAsync();
        var tag = Guid.NewGuid().ToString("N")[..6];
        await using (var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_env.ConnectionString).Options, new NoUser()))
        {
            DoctorEarning E(Guid doctor, string n) => new() { HospitalId = c.H.HospitalId, EarningNumber = "DP-" + tag + n, SourceNumber = "BILL-" + tag + n, SourceType = "OP", DoctorId = doctor, DoctorName = "Dr " + n, EntitledOn = DateOnly.FromDateTime(DateTime.Now), Total = 10, Breakdown = "{}" };
            db.DoctorEarnings.AddRange(E(c.A.DoctorId, "A"), E(c.B.DoctorId, "B"));
            await db.SaveChangesAsync();
        }
        foreach (var path in new[] { "/api/v1/doctor-payments", "/api/v1/doctor-payments?paged=true&pageSize=100" })
        {
            var (s, body) = await Get(c.A.Client, path);
            Assert.Equal(HttpStatusCode.OK, s);
            Assert.Contains("DP-" + tag + "A", body); Assert.DoesNotContain("DP-" + tag + "B", body);
        }
        var (_, all) = await Get(c.H.Admin, "/api/v1/doctor-payments");
        Assert.Contains("DP-" + tag + "B", all);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.A.Client.SendAsync(HttpMethod.Post, "/api/v1/doctor-payments", new { sourceNumber = "x", doctorId = c.B.DoctorId })).Item1);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.A.Client.SendAsync(HttpMethod.Post, $"/api/v1/doctor-payments/{Guid.NewGuid()}/payments", new { paymentDate = "2026-12-12", amount = 5, mode = "Cash" })).Item1);

        // Payout screens: referral payouts and settling are closed to a doctor account (own-share filtering is in PayoutService.Filtered).
        Assert.Equal(HttpStatusCode.Forbidden, (await Get(c.A.Client, "/api/v1/payments/referral/summary")).Item1);
        Assert.Equal(HttpStatusCode.Forbidden, (await Get(c.A.Client, "/api/v1/payments/referral/recipients")).Item1);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.A.Client.SendAsync(HttpMethod.Post, $"/api/v1/payments/doctor/recipients/{c.A.DoctorId}/settle", new { paymentMode = "Cash" })).Item1);
        // The payout tables are still without a migration (other change in progress), so the read paths of the payout screens cannot run here; the checks above fire before any query.
    }

    [Fact]
    public async Task A_doctor_cannot_change_assignments_and_sees_only_their_own()
    {
        var c = await SeedAsync();
        var (s, _) = await c.A.Client.SendAsync(HttpMethod.Post, "/api/v1/doctor-assignments", new { patientId = c.P2, doctorId = c.A.DoctorId, careType = "OP" });
        Assert.Equal(HttpStatusCode.Forbidden, s);
        var (rs, body) = await Get(c.A.Client, $"/api/v1/doctor-assignments?doctorId={c.B.DoctorId}");
        Assert.Equal(HttpStatusCode.OK, rs);
        Assert.Contains(c.P1.ToString(), body);
        Assert.DoesNotContain(c.P2.ToString(), body);
    }
}
