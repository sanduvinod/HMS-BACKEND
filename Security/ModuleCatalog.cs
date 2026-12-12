using System;
using System.Collections.Generic;
using System.Linq;

namespace HMS.Application.Security;

public sealed record ModuleDefinition(string Key, string Name, string Section, string Description, string[] NavKeys, string[] PermissionGroups);

public static class ModuleCatalog
{
    public static readonly IReadOnlyList<ModuleDefinition> All = new List<ModuleDefinition>
    {
        new("patients", "Patients", "Front office", "Patient directory and new registration.", new[] { "directory", "register" }, new[] { "Patients" }),
        new("appointments", "Appointments", "Front office", "Appointment list, booking and tokens.", new[] { "appointments", "appointment-book" }, new[] { "Appointments" }),
        new("op-billing", "OP billing", "Front office", "Outpatient invoices, services and payments.", new[] { "billing" }, new[] { "Billing", "Reports" }),
        new("ip-billing", "IP billing", "Front office", "Inpatient bills and charges.", new[] { "inpatient-billing" }, new[] { "Inpatient" }),
        new("admissions", "Admissions & beds", "Hospital operations", "Admissions, wards, rooms and beds.", new[] { "inpatient" }, new[] { "Inpatient", "Wards" }),
        new("laboratory", "Laboratory", "Hospital operations", "Laboratory worklist, results and reports.", new[] { "laboratory" }, new[] { "Laboratory" }),
        new("radiology", "Radiology", "Hospital operations", "Radiology worklist, findings and reports.", new[] { "radiology" }, new[] { "Radiology" }),
        new("pharmacy", "Pharmacy", "Hospital operations", "Medicines, stock, dispensing and returns.", new[] { "pharmacy" }, new[] { "Pharmacy" }),
        new("memberships", "Memberships", "Hospital operations", "Membership plans and members.", new[] { "membership" }, new[] { "Memberships" }),
        new("nursing", "Nursing", "Hospital operations", "Nursing tasks and duty.", new[] { "nursing" }, new[] { "Nursing" }),
        new("housekeeping", "Housekeeping", "Administration", "Housekeeping tasks and bed cleaning.", new[] { "housekeeping" }, new[] { "Housekeeping" }),
        new("doctors", "Doctors", "Administration", "Doctor directory, schedules and tariffs.", new[] { "doctors", "doctor-new" }, new[] { "Doctors" }),
        new("employees", "Employees", "Administration", "Staff directory.", new[] { "employees", "employee-new" }, new[] { "Staff" }),
        new("referral-doctors", "Referral doctor", "Administration", "Referral doctors and their payout terms.", new[] { "referral-doctors" }, new[] { "Referral doctors" }),
        new("doctor-workspace", "Doctor workspace", "Hospital operations", "Consultation notes and discharge summaries.", new[] { "doctor-workspace", "doctor-assignments" }, new[] { "Doctor workspace" }),
        new("doctor-payments", "Payments", "Administration", "Doctor and referral doctor payments, calculated from bills and settled with history.", new[] { "doctorpayments" }, new[] { "Finance:doctor-payments" }),
        new("tasks", "Tasks", "Administration", "Employee task assignment.", new[] { "tasks" }, new[] { "Tasks" }),
        new("mrd", "MRD", "Hospital operations", "Medical record files register.", new[] { "mrd" }, new[] { "Registers:mrd" }),
        new("insurance", "Insurance / TPA", "Front office", "Preauthorisations and claims.", new[] { "insurance" }, new[] { "Registers:insurance" }),
        new("theatre", "Operation theatre", "Hospital operations", "Theatre bookings.", new[] { "theatre" }, new[] { "Registers:theatre" }),
        new("equipment", "Equipment", "Administration", "Equipment register and daily checks.", new[] { "equipment" }, new[] { "Registers:equipment" }),
    };

    private static readonly IReadOnlyDictionary<string, ModuleDefinition> ByKey = All.ToDictionary(m => m.Key, StringComparer.Ordinal);
    private static readonly HashSet<string> ClaimedNavKeys = All.SelectMany(m => m.NavKeys).ToHashSet(StringComparer.Ordinal);

    public static bool Exists(string key) => ByKey.ContainsKey(key);
    public static ModuleDefinition? Find(string key) => ByKey.GetValueOrDefault(key);
    public static IEnumerable<string> Keys => All.Select(m => m.Key);

    private static readonly IReadOnlyDictionary<string, string> RegisterCodes = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [Permissions.MrdRead] = "Registers:mrd", [Permissions.MrdManage] = "Registers:mrd",
        [Permissions.InsuranceRead] = "Registers:insurance", [Permissions.InsuranceManage] = "Registers:insurance",
        [Permissions.TheatreRead] = "Registers:theatre", [Permissions.TheatreManage] = "Registers:theatre",
        [Permissions.EquipmentRead] = "Registers:equipment", [Permissions.EquipmentManage] = "Registers:equipment",
        [Permissions.DoctorPaymentsRead] = "Finance:doctor-payments", [Permissions.DoctorPaymentsManage] = "Finance:doctor-payments",
    };

    private static readonly HashSet<string> ClaimedGroups = All.SelectMany(m => m.PermissionGroups).ToHashSet(StringComparer.Ordinal);

    public static string? GroupOf(string code, string catalogGroup)
    {
        if (RegisterCodes.TryGetValue(code, out var register)) return register;
        return ClaimedGroups.Contains(catalogGroup) ? catalogGroup : null;
    }

    public static ISet<string> ActiveGroups(IEnumerable<string> releasedModuleKeys) =>
        releasedModuleKeys.Select(Find).Where(m => m != null).SelectMany(m => m!.PermissionGroups).ToHashSet(StringComparer.Ordinal);

    public static bool PermissionAllowed(string code, string catalogGroup, ISet<string> active)
    {
        var group = GroupOf(code, catalogGroup);
        return group == null || active.Contains(group);
    }

    public static bool NavAllowed(string navKey, ISet<string> releasedModuleKeys) =>
        !ClaimedNavKeys.Contains(navKey) || All.Any(m => releasedModuleKeys.Contains(m.Key) && m.NavKeys.Contains(navKey));
}
