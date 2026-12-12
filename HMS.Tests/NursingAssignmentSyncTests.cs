using System.Text.Json;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace HMS.Tests;

public sealed partial class NursingCareTests
{
    [Fact]
    public async Task Ending_the_doctors_assignment_clears_the_doctor_on_the_open_encounter_and_assigning_again_restores_it()
    {
        var c = await SeedAsync();
        var doctor = await DoctorOfAsync(c.H.HospitalId);
        await Ok(c.Nurse.Client, HttpMethod.Put, "/api/v1/nursing/assignments/patients", new { patientType = "IP", admissionId = c.AdmissionId, doctorId = doctor, nurseEmployeeId = c.Nurse.EmployeeId });

        var list = await Ok(c.H.Admin, HttpMethod.Get, $"/api/v1/doctor-assignments?patientId={c.PatientId}");
        var id = list.GetProperty("items").EnumerateArray().Single().GetProperty("id").GetGuid();
        await Ok(c.H.Admin, HttpMethod.Post, $"/api/v1/doctor-assignments/{id}/end", new { reason = "Doctor on leave" });

        await using (var db = Db())
        {
            var row = await db.PatientAssignments.IgnoreQueryFilters().SingleAsync(a => a.AdmissionId == c.AdmissionId);
            Assert.Null(row.DoctorId);
            Assert.Null(row.DoctorName);
            Assert.Equal(c.Nurse.EmployeeId, row.NurseEmployeeId); // the nurse is untouched
        }

        await Ok(c.H.Admin, HttpMethod.Post, "/api/v1/doctor-assignments", new { patientId = c.PatientId, doctorId = doctor, careType = "IP" });
        await using (var db = Db())
        {
            var row = await db.PatientAssignments.IgnoreQueryFilters().SingleAsync(a => a.AdmissionId == c.AdmissionId);
            Assert.Equal(doctor, row.DoctorId);
            Assert.StartsWith("Dr.", row.DoctorName);
        }
    }
}
