using System;
using System.Collections.Generic;
using System.Linq;

namespace HMS.Application.Security;

public sealed record NavigationMenuDefinition(
    string Key,
    string Path,
    string Label,
    string Section,
    string Icon,
    int SortOrder,
    bool IsPlatformAdmin,
    bool ShowInSidebar,
    string[] RequiredPermissions);

public static class NavigationCatalog
{
    public static readonly IReadOnlyList<NavigationMenuDefinition> All = new List<NavigationMenuDefinition>
    {
        new("dashboard", "", "Dashboard", "Overview", "dashboard", 10, false, true, new[] { Permissions.DashboardView }),

        new("directory", "patients", "Patients", "Front office", "group", 20, false, true, new[] { Permissions.PatientsRead }),
        new("register", "patients/register", "New registration", "Front office", "person_add", 25, false, false, new[] { Permissions.PatientsCreate, Permissions.PatientsUpdate }),
        new("appointments", "appointments", "Appointments", "Front office", "calendar_month", 30, false, true, new[] { Permissions.AppointmentsRead }),
        new("appointment-book", "appointments/book", "Book appointment", "Front office", "event", 35, false, false, new[] { Permissions.AppointmentsRead }),
        new("billing", "op-billing", "OP billing", "Front office", "receipt_long", 40, false, true, new[] { Permissions.BillingRead }),
        new("inpatient-billing", "ip-billing", "IP billing", "Front office", "currency_rupee", 50, false, true, new[] { Permissions.AdmissionsRead }),

        new("inpatient", "admissions", "Admissions & beds", "Hospital operations", "bed", 70, false, true, new[] { Permissions.AdmissionsRead, Permissions.BedsRead }),
        new("doctor-workspace", "doctor-workspace", "Doctor workspace", "Hospital operations", "stethoscope", 75, false, true, new[] { Permissions.ConsultationsRead }),
        new("doctor-assignments", "doctor-assignments", "Doctor assignments", "Hospital operations", "assignment_ind", 76, false, true, new[] { Permissions.DoctorAssignmentsRead }),
        new("referral-doctors", "referral-doctors", "Referral doctors", "Administration", "supervisor_account", 200, false, true, new[] { Permissions.ReferralDoctorsRead, Permissions.ReferralDoctorsManage }),
        new("laboratory", "laboratory", "Laboratory", "Hospital operations", "biotech", 80, false, true, new[] { Permissions.LabRead }),
        new("radiology", "radiology", "Radiology", "Hospital operations", "radiology", 90, false, true, new[] { Permissions.RadiologyRead }),
        new("pharmacy", "pharmacy", "Pharmacy", "Hospital operations", "medication", 100, false, true, new[] { Permissions.PrescriptionsRead, Permissions.MedicinesRead }),
        new("membership", "memberships", "Memberships", "Hospital operations", "card_membership", 110, false, true, new[] { Permissions.MembershipsRead }),
        new("nursing", "nursing", "Nursing", "Hospital operations", "medical_services", 120, false, true, new[] { Permissions.NursingRead }),

        new("housekeeping", "housekeeping", "Housekeeping", "Administration", "cleaning_services", 150, false, true, new[] { Permissions.HousekeepingRead }),
        new("employees", "employees", "Employees", "Administration", "badge", 140, false, true, new[] { Permissions.EmployeesRead }),
        new("doctors", "doctors", "Doctors", "Administration", "stethoscope", 130, false, true, new[] { Permissions.DoctorsRead }),
        new("doctor-new", "doctors/new", "Add doctor", "Administration", "person_add", 131, false, false, new[] { Permissions.DoctorsManage }),
        new("employee-new", "employees/new", "New employee", "Administration", "person_add", 141, false, false, new[] { Permissions.EmployeesRead }),
        new("settings", "settings", "Settings", "Administration", "settings", 160, false, true, new[] { Permissions.RolesRead }),

        new("doctorpayments", "doctor-payments", "Payments", "Administration", "payments", 170, false, true, new[] { Permissions.DoctorPaymentsRead }),
        new("tasks", "tasks", "Tasks", "Administration", "assignment", 180, false, true, new[] { Permissions.WorkTasksManage, Permissions.WorkTasksOwn }),
        new("mrd", "mrd", "MRD", "Hospital operations", "folder_shared", 124, false, true, new[] { Permissions.MrdRead, Permissions.MrdManage }),
        new("insurance", "insurance", "Insurance / TPA", "Front office", "verified_user", 55, false, true, new[] { Permissions.InsuranceRead, Permissions.InsuranceManage }),
        new("theatre", "operation-theatre", "Operation theatre", "Hospital operations", "local_hospital", 122, false, true, new[] { Permissions.TheatreRead, Permissions.TheatreManage }),
        new("equipment", "equipment", "Equipment", "Administration", "precision_manufacturing", 190, false, true, new[] { Permissions.EquipmentRead, Permissions.EquipmentManage }),

        new("superadmin", "superadmin", "Dashboard", "Platform Admin", "dashboard", 10, true, true, new[] { "platform.dashboard.view" }),
        new("superadmin-hospitals", "superadmin/hospitals", "Hospitals", "Platform Admin", "domain", 20, true, true, new[] { "platform.hospitals.view" }),
        new("superadmin-modules", "superadmin/modules", "Module release", "Platform Admin", "rocket_launch", 25, true, true, new[] { "platform.hospitals.view" }),
        new("superadmin-creations", "superadmin/creations", "Creations", "Platform Admin", "construction", 26, true, true, new[] { "platform.admins.manage" }),
        new("superadmin-values", "superadmin/reference-values", "Reference values", "Platform Admin", "biotech", 27, true, true, new[] { "platform.hospitals.view" }),
        new("superadmin-plans", "superadmin/plans", "Subscription Plans", "Platform Admin", "workspace_premium", 30, true, true, new[] { "platform.plans.view" }),
        new("superadmin-subscriptions", "superadmin/subscriptions", "Subscriptions & History", "Platform Admin", "history", 40, true, true, new[] { "platform.subscriptions.view", "platform.finance.view" }),
        new("superadmin-users", "superadmin/users", "Users & Roles", "Platform Admin", "group", 50, true, true, new[] { "platform.admins.manage" }),
        new("superadmin-audits", "superadmin/audits", "Audit & Activity Logs", "Platform Admin", "receipt_long", 70, true, true, new[] { "platform.audits.view" }),
        new("superadmin-settings", "superadmin/settings", "Settings", "Platform Admin", "settings", 80, true, true, new[] { "platform.dashboard.view" }),
    };

    private static readonly HashSet<string> Keys = All.Select(m => m.Key).ToHashSet(StringComparer.Ordinal);
    public static bool Contains(string key) => Keys.Contains(key);
}
