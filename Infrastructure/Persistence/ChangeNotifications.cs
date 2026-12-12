using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using HMS.Application.Services;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace HMS.Infrastructure.Persistence;

internal static class ChangeNotifications
{
    private static readonly CultureInfo India = CultureInfo.GetCultureInfo("en-IN");

    private static string Money(decimal v) => "₹" + v.ToString("N2", India);

    private static readonly Dictionary<string, string> PatientFields = new()
    {
        ["FullName"] = "Patient Name", ["Dob"] = "Date of Birth", ["AgeYears"] = "Age", ["Gender"] = "Gender", ["BloodGroup"] = "Blood Group",
        ["Phone"] = "Mobile Number", ["AlternatePhone"] = "Alternate Mobile Number", ["Email"] = "Email Address",
        ["NationalId"] = "Aadhaar Number", ["Occupation"] = "Occupation", ["ReferredBy"] = "Referral Doctor", ["RegistrationName"] = "Registration Name", ["RegistrationPhone"] = "Registration Phone",
        ["AddressLine1"] = "House Number, Street and Locality", ["City"] = "City/Town", ["PostalCode"] = "Postal Code",
        ["EmergencyContactName"] = "Emergency Contact Name", ["EmergencyContactPhone"] = "Emergency Mobile Number", ["IsActive"] = "Active",
    };

    private static string Show(object? v, string field)
    {
        if (v == null) return "—";
        var s = v switch
        {
            DateOnly d => d.ToString("dd MMM yyyy", India),
            DateTime t => t.ToString("dd MMM yyyy", India),
            bool b => b ? "Yes" : "No",
            _ => Convert.ToString(v, India) ?? "",
        };
        s = s.Trim();
        if (s.Length == 0) return "—";
        if (field == "NationalId" && s.Length > 4) return "XXXX XXXX " + s[^4..];
        return s.Length > 120 ? s[..120] + "…" : s;
    }

    private static bool Changed(PropertyEntry p) => p.IsModified && !Equals(p.OriginalValue, p.CurrentValue);

    public sealed record Context(Guid? ActorUserId, string? ActorName, Func<Guid, string?> HospitalName);

    public static (List<Notification> Notifications, List<AuditEvent> History) Collect(IEnumerable<EntityEntry> entries, Context ctx)
    {
        var notes = new List<Notification>();
        var history = new List<AuditEvent>();
        var now = DateTime.UtcNow;

        void Add(Guid? hospitalId, string menuKey, string module, string title, string message, string entityType, Guid entityId, string link)
        {
            notes.Add(new Notification
            {
                HospitalId = hospitalId, MenuKey = menuKey, Module = module, Title = title,
                Message = message.Length > 1000 ? message[..1000] : message,
                EntityType = entityType, EntityId = entityId.ToString(), Link = link,
                ActorUserId = ctx.ActorUserId, ActorName = ctx.ActorName, CreatedAtUtc = now,
            });
        }

        foreach (var e in entries.ToList())
        {
            var added = e.State == EntityState.Added;
            var modified = e.State == EntityState.Modified;
            if (!added && !modified) continue;
            bool Prop(string name) => modified && e.Metadata.FindProperty(name) != null && Changed(e.Property(name));

            switch (e.Entity)
            {
                case Patient p:
                    if (added)
                    {
                        Add(p.HospitalId, "directory", "Patients", "New patient registered", $"{p.FullName} ({p.Uhid})", "Patient", p.Id, "/patients");
                        history.Add(new AuditEvent { HospitalId = p.HospitalId, ActorUserId = ctx.ActorUserId, Action = "patient.created", EntityType = "Patient", EntityId = p.Id.ToString(), OccurredAtUtc = now,
                            DetailsJson = JsonSerializer.Serialize(new { by = ctx.ActorName }) });
                    }
                    else
                    {
                        var changes = PatientFields.Keys
                            .Where(f => e.Metadata.FindProperty(f) != null && Changed(e.Property(f)))
                            .Select(f => new { field = PatientFields[f], from = Show(e.Property(f).OriginalValue, f), to = Show(e.Property(f).CurrentValue, f) })
                            .ToList();
                        if (changes.Count == 0) break;
                        Add(p.HospitalId, "directory", "Patients", "Patient details updated",
                            $"{p.FullName} ({p.Uhid}): {string.Join(", ", changes.Select(c => c.field))}", "Patient", p.Id, "/patients");
                        history.Add(new AuditEvent { HospitalId = p.HospitalId, ActorUserId = ctx.ActorUserId, Action = "patient.updated", EntityType = "Patient", EntityId = p.Id.ToString(), OccurredAtUtc = now,
                            DetailsJson = JsonSerializer.Serialize(new { by = ctx.ActorName, changes }) });
                    }
                    break;

                case Appointment a:
                {
                    var when = $"{a.AppointmentDate.ToString("dd MMM", India)} {a.AppointmentTime}";
                    if (added) Add(a.HospitalId, "appointments", "Appointments", "Appointment booked", $"{a.PatientName} with {a.DoctorName} · {when}", "Appointment", a.Id, "/appointments");
                    else if (Prop("Status")) Add(a.HospitalId, "appointments", "Appointments", "Appointment " + (a.Status ?? "updated").ToLowerInvariant(), $"{a.PatientName} with {a.DoctorName} · {when}", "Appointment", a.Id, "/appointments");
                    else if (Prop("AppointmentDate") || Prop("AppointmentTime")) Add(a.HospitalId, "appointments", "Appointments", "Appointment rescheduled", $"{a.PatientName} with {a.DoctorName} · {when}", "Appointment", a.Id, "/appointments");
                    break;
                }

                case DiagnosticOrder d:
                {
                    var radiology = d.Department == "Radiology";
                    var (key, module, link) = radiology ? ("radiology", "Radiology", "/radiology") : ("laboratory", "Laboratory", "/laboratory");
                    // An OP order held until the invoice is paid is not the department's work yet: it is announced when it is released.
                    if (added) { if (d.Status != DiagnosticOrdering.AwaitingPayment) Add(d.HospitalId, key, module, module + " order", $"{d.TestName} for {d.PatientName} ({d.OrderNumber})", "DiagnosticOrder", d.Id, link); }
                    else if (Prop("Status") && Equals(e.Property("Status").OriginalValue, DiagnosticOrdering.AwaitingPayment) && d.Status == "Ordered")
                        Add(d.HospitalId, key, module, module + " order", $"{d.TestName} for {d.PatientName} ({d.OrderNumber}) · released after payment", "DiagnosticOrder", d.Id, link);
                    else if (Prop("Status")) Add(d.HospitalId, key, module, $"{module}: {d.Status}", $"{d.TestName} for {d.PatientName} ({d.OrderNumber})", "DiagnosticOrder", d.Id, link);
                    break;
                }

                case OpInvoice i when added:
                    Add(i.HospitalId, "billing", "OP billing", "OP bill created", $"{i.InvoiceNumber} · {i.PatientName} · {Money(i.NetTotal)}", "OpInvoice", i.Id, "/op-billing");
                    break;
                case OpInvoicePayment pay when added:
                    Add(pay.HospitalId, "billing", "OP billing", "OP payment received", $"{Money(pay.Amount)} · {pay.PaymentMode} · receipt {pay.ReceiptNumber}", "OpInvoicePayment", pay.Id, "/op-billing");
                    break;

                case Admission ad:
                    if (added) Add(ad.HospitalId, "inpatient", "Admissions & beds", "Patient admitted", $"{ad.Patient?.FullName ?? "Patient"} · {ad.AdmissionNumber}", "Admission", ad.Id, "/admissions");
                    else if (Prop("Status")) Add(ad.HospitalId, "inpatient", "Admissions & beds", "Admission " + (ad.Status ?? "updated").ToLowerInvariant(), $"{ad.Patient?.FullName ?? "Patient"} · {ad.AdmissionNumber}", "Admission", ad.Id, "/admissions");
                    break;
                case AdmissionPayment ap when added:
                    Add(ap.HospitalId, "inpatient-billing", "IP billing", "IP payment received", $"{Money(ap.Amount)} · {ap.PaymentMode} · receipt {ap.ReceiptNumber}", "AdmissionPayment", ap.Id, "/ip-billing");
                    break;

                case PharmacySale s when added:
                    Add(s.HospitalId, "pharmacy", "Pharmacy", "Pharmacy sale", $"{s.SaleNumber} · {s.PatientName} · {Money(s.Total)}", "PharmacySale", s.Id, "/pharmacy");
                    break;
                case Employee emp when added:
                    Add(emp.HospitalId, "employees", "Employees", "New employee", $"{emp.FirstName} {emp.LastName}".Trim() + $" · {emp.Designation}", "Employee", emp.Id, "/employees");
                    break;
                case PatientMembership m when added:
                    Add(m.HospitalId, "membership", "Memberships", "Membership sold", $"{m.PlanName} · {m.MembershipNumber}", "PatientMembership", m.Id, "/memberships");
                    break;
                case VitalsRequest vr when added:
                    Add(vr.HospitalId, "nursing", "Nursing", "Vitals assigned", $"{vr.PatientName} → {vr.AssignedNurseName}", "VitalsRequest", vr.Id, "/nursing");
                    break;
                case PatientAssignment pa when pa.DoctorId.HasValue && (added || Prop("DoctorId")):
                    Add(pa.HospitalId, "doctor-workspace", "Doctor workspace", added ? "Patient assigned" : "Patient reassigned",
                        $"{pa.PatientName} ({pa.PatientType}) → {pa.DoctorName}" + (string.IsNullOrWhiteSpace(pa.NurseName) ? "" : $" · by nurse {pa.NurseName}"), "PatientAssignment", pa.Id, "/doctor-workspace");
                    break;
                case Indent ind when added:
                    Add(ind.HospitalId, "nursing", "Nursing", "New indent", $"{ind.Department}: {ind.Item} × {ind.Quantity} ({ind.IndentNumber})", "Indent", ind.Id, "/nursing");
                    break;
                case HousekeepingTask h when added:
                    Add(h.HospitalId, "housekeeping", "Housekeeping", "Housekeeping task", $"{h.Area} · {h.Kind}" + (string.IsNullOrWhiteSpace(h.AssigneeName) ? "" : $" → {h.AssigneeName}"), "HousekeepingTask", h.Id, "/housekeeping");
                    break;
                case WorkTask w when added:
                    Add(w.HospitalId, "tasks", "Tasks", "New task", $"{w.Title} → {w.EmployeeName}", "WorkTask", w.Id, "/tasks");
                    break;
                case FloorDuty fd:
                    if (added) Add(fd.HospitalId, "nursing", "Nursing", "Floor duty started", $"{fd.NurseName} is now on {fd.FloorName}", "FloorDuty", fd.Id, "/nursing");
                    else if (Prop("EndedAtUtc") && fd.EndedAtUtc != null)
                        Add(fd.HospitalId, "nursing", "Nursing", "Floor handed over", fd.HandedOverToName != null
                            ? $"{fd.FloorName}: {fd.NurseName} → {fd.HandedOverToName}"
                            : $"{fd.FloorName}: {fd.NurseName} ended duty", "FloorDuty", fd.Id, "/nursing");
                    break;

                case Hospital hos when added:
                    Add(null, "superadmin-hospitals", "Hospitals", "Hospital onboarded", $"{hos.Name} ({hos.Code})", "Hospital", hos.Id, "/superadmin/hospitals");
                    break;
                case HospitalSubscriptionHistory sh when added:
                    Add(null, "superadmin-subscriptions", "Subscriptions", "Subscription " + Humanise(sh.ActionType),
                        $"{ctx.HospitalName(sh.HospitalId) ?? "Hospital"} · {sh.PlanName} · until {sh.ToDate.ToString("dd MMM yyyy", India)}" + (sh.AmountPaid > 0 ? $" · {Money(sh.AmountPaid)} paid" : ""),
                        "HospitalSubscriptionHistory", sh.Id, "/superadmin/subscriptions");
                    break;
            }
        }
        return (notes, history);
    }

    private static string Humanise(string? action) => string.IsNullOrWhiteSpace(action)
        ? "updated"
        : System.Text.RegularExpressions.Regex.Replace(action, "(?<=[a-z])(?=[A-Z])", " ").ToLowerInvariant();
}
