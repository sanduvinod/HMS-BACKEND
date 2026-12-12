using System;
using System.Collections.Generic;
using System.Linq;

namespace HMS.Application.Security;

public static class Permissions
{
    public const string DashboardView = "dashboard.view";

    public const string ReferralDoctorsRead = "referraldoctors.read";
    public const string ReferralDoctorsManage = "referraldoctors.manage";

    public const string ConsultationsRead = "consultations.read";
    public const string ConsultationsWrite = "consultations.write";
    public const string DoctorAssignmentsRead = "doctorassignments.read";
    public const string DoctorAssignmentsManage = "doctorassignments.manage";
    public const string DoctorWorkspaceAllPatients = "doctorworkspace.allpatients";

    public const string PatientsRead = "patients.read";
    public const string PatientsCreate = "patients.create";
    public const string PatientsUpdate = "patients.update";
    public const string PatientsDelete = "patients.delete";

    public const string AppointmentsRead = "appointments.read";
    public const string AppointmentsCreate = "appointments.create";
    public const string AppointmentsUpdateStatus = "appointments.update_status";

    public const string PrescriptionsRead = "prescriptions.read";
    public const string PrescriptionsCreate = "prescriptions.create";
    public const string PharmacyDispense = "pharmacy.dispense";

    public const string MedicinesRead = "medicines.read";
    public const string MedicinesManage = "medicines.manage";
    public const string MedicinesAdjustStock = "medicines.adjust_stock";
    public const string MedicinesDelete = "medicines.delete";

    public const string LabRead = "lab.read";
    public const string LabCollect = "lab.collect";
    public const string LabResults = "lab.results";
    public const string RadiologyRead = "radiology.read";
    public const string RadiologyReport = "radiology.report";

    public const string DoctorsRead = "doctors.read";
    public const string DoctorsManage = "doctors.manage";

    public const string EmployeesRead = "employees.read";
    public const string EmployeesManage = "employees.manage";

    public const string BedsRead = "beds.read";
    public const string BedsManage = "beds.manage";
    public const string BedsUpdateStatus = "beds.update_status";
    public const string RoomsRead = "rooms.read";
    public const string RoomsManage = "rooms.manage";

    public const string AdmissionsRead = "admissions.read";
    public const string AdmissionsCreate = "admissions.create";
    public const string AdmissionsAddCharge = "admissions.charges.add";
    public const string AdmissionsTransfer = "admissions.transfer";
    public const string AdmissionsDischarge = "admissions.discharge";
    public const string AdmissionsDischargeUnpaid = "admissions.discharge_unpaid";

    public const string BillingRead = "billing.read";
    public const string BillingCreate = "billing.create";
    public const string BillingCollect = "billing.collect";
    public const string BillingDiscountOverride = "billing.discount_override";
    public const string BillingServicesManage = "billing.services.manage";

    public const string StorageUpload = "storage.upload";
    public const string StorageDelete = "storage.delete";

    public const string NursingRead = "nursing.read";
    public const string NursingWrite = "nursing.write";
    public const string NursingManage = "nursing.manage";

    public const string HousekeepingRead = "housekeeping.read";
    public const string HousekeepingWrite = "housekeeping.write";
    public const string HousekeepingReview = "housekeeping.review";

    public const string MembershipsRead = "memberships.read";
    public const string MembershipsSell = "memberships.sell";
    public const string MembershipPlansManage = "memberships.plans.manage";

    public const string DoctorPaymentsRead = "doctor_payments.read";
    public const string DoctorPaymentsManage = "doctor_payments.manage";
    public const string WorkTasksManage = "work_tasks.manage";
    public const string WorkTasksOwn = "work_tasks.own";
    public const string MrdRead = "mrd.read";
    public const string MrdManage = "mrd.manage";
    public const string InsuranceRead = "insurance.read";
    public const string InsuranceManage = "insurance.manage";
    public const string TheatreRead = "theatre.read";
    public const string TheatreManage = "theatre.manage";
    public const string EquipmentRead = "equipment.read";
    public const string EquipmentManage = "equipment.manage";

    public const string SettingsManage = "settings.manage";
    public const string ReportsCashRead = "reports.cash.read";

    public const string RolesRead = "roles.read";
    public const string RolesManage = "roles.manage";
    public const string UsersRead = "users.read";
    public const string UsersManage = "users.manage";
    public const string AuditRead = "audit.read";
    public const string NotificationsAll = "notifications.all";
    public const string FloorsManage = "floors.manage";
}

public sealed record PermissionDefinition(string Code, string Module, string Name, string Description);

public static class PermissionCatalog
{
    public static readonly IReadOnlyList<PermissionDefinition> All = new List<PermissionDefinition>
    {
        new(Permissions.DashboardView, "Dashboard", "View dashboard", "Show the hospital Dashboard in the sidebar."),

        new(Permissions.ReferralDoctorsRead, "Referral doctors", "View referral doctors", "View referral doctors and their payout terms."),
        new(Permissions.ReferralDoctorsManage, "Referral doctors", "Manage referral doctors", "Add and edit referral doctors, payout type and status."),

        new(Permissions.ConsultationsRead, "Doctor workspace", "View consultations", "View consultation notes and discharge summaries."),
        new(Permissions.ConsultationsWrite, "Doctor workspace", "Write consultations", "Create, edit and finalize consultation notes and discharge summaries."),
        new(Permissions.DoctorAssignmentsRead, "Doctor workspace", "View patient assignments", "View which doctor each patient is assigned to, and the assignment history."),
        new(Permissions.DoctorAssignmentsManage, "Doctor workspace", "Assign patients to doctors", "Assign, reassign and end the assignment of patients to doctors."),
        new(Permissions.DoctorWorkspaceAllPatients, "Doctor workspace", "See all doctors' patients", "Lifts the doctor-only restriction for a user who is also a doctor. Without it a doctor sees only the patients assigned to them."),

        new(Permissions.PatientsRead, "Patients", "View patients", "Search and open patient records."),
        new(Permissions.PatientsCreate, "Patients", "Register patients", "Register new patients."),
        new(Permissions.PatientsUpdate, "Patients", "Edit patients", "Edit patient demographics."),
        new(Permissions.PatientsDelete, "Patients", "Remove patients", "Archive a patient record."),

        new(Permissions.AppointmentsRead, "Appointments", "View appointments", "View appointment lists and tokens."),
        new(Permissions.AppointmentsCreate, "Appointments", "Book appointments", "Book appointments and issue tokens."),
        new(Permissions.AppointmentsUpdateStatus, "Appointments", "Update appointment status", "Check in, complete or cancel appointments."),

        new(Permissions.PrescriptionsRead, "Pharmacy", "View prescriptions", "View prescriptions."),
        new(Permissions.PrescriptionsCreate, "Pharmacy", "Prescribe", "Create prescriptions."),
        new(Permissions.PharmacyDispense, "Pharmacy", "Dispense", "Dispense prescriptions and deduct stock."),
        new(Permissions.MedicinesRead, "Pharmacy", "View medicines", "View the medicine catalogue and stock."),
        new(Permissions.MedicinesManage, "Pharmacy", "Manage medicines", "Add and edit medicines."),
        new(Permissions.MedicinesAdjustStock, "Pharmacy", "Adjust stock", "Record stock adjustments."),
        new(Permissions.MedicinesDelete, "Pharmacy", "Remove medicines", "Archive a medicine."),

        new(Permissions.LabRead, "Laboratory", "View laboratory orders", "See the laboratory worklist and reports."),
        new(Permissions.LabCollect, "Laboratory", "Handle samples", "Mark samples collected and start processing."),
        new(Permissions.LabResults, "Laboratory", "Enter results", "Enter and save test results."),
        new(Permissions.RadiologyRead, "Radiology", "View radiology orders", "See the radiology worklist and reports."),
        new(Permissions.RadiologyReport, "Radiology", "Write reports", "Enter findings and impression."),

        new(Permissions.DoctorsRead, "Doctors", "View doctors", "View doctors, schedules and tariffs."),
        new(Permissions.DoctorsManage, "Doctors", "Manage doctors", "Add doctors and change tariffs."),

        new(Permissions.EmployeesRead, "Staff", "View staff", "View the staff directory."),
        new(Permissions.EmployeesManage, "Staff", "Manage staff", "Add, edit, activate and deactivate staff."),

        new(Permissions.BedsRead, "Wards", "View wards and beds", "View wards, beds and occupancy."),
        new(Permissions.BedsManage, "Wards", "Manage wards and beds", "Create wards and beds."),
        new(Permissions.BedsUpdateStatus, "Wards", "Update bed status", "Mark beds cleaning, available or blocked."),
        new(Permissions.RoomsRead, "Wards", "View rooms", "View rooms."),
        new(Permissions.RoomsManage, "Wards", "Manage rooms", "Create and edit rooms."),

        new(Permissions.AdmissionsRead, "Inpatient", "View admissions", "View admissions and IP bills."),
        new(Permissions.AdmissionsCreate, "Inpatient", "Admit patients", "Admit patients to beds."),
        new(Permissions.AdmissionsAddCharge, "Inpatient", "Add IP charges", "Post charges to an admission."),
        new(Permissions.AdmissionsTransfer, "Inpatient", "Transfer patients", "Move admitted patients between beds."),
        new(Permissions.AdmissionsDischarge, "Inpatient", "Discharge patients", "Discharge patients with no balance due."),
        new(Permissions.AdmissionsDischargeUnpaid, "Inpatient", "Discharge with balance due", "Authorise discharge while a balance is outstanding."),

        new(Permissions.BillingRead, "Billing", "View bills", "View OP invoices and IP bills."),
        new(Permissions.BillingCreate, "Billing", "Create bills", "Create OP invoices and calculate IP bills."),
        new(Permissions.BillingServicesManage, "Billing", "Manage OP service list", "Add OP services and change their category, price or active state."),
        new(Permissions.BillingDiscountOverride, "Billing", "Override discounts", "Give an OP or pharmacy discount above the patient's membership discount (a reason is required)."),
        new(Permissions.BillingCollect, "Billing", "Collect payments", "Record payments against bills."),

        new(Permissions.StorageUpload, "Files", "Upload files", "Upload hospital documents."),
        new(Permissions.StorageDelete, "Files", "Delete files", "Delete hospital documents."),

        new(Permissions.NursingRead, "Nursing", "View nursing records", "View nursing entries, care tasks and indents."),
        new(Permissions.NursingManage, "Nursing", "Manage nursing on all floors", "See and care for patients on every floor, and record on behalf of any nurse. Without it, nurses work only their own floor."),
        new(Permissions.NursingWrite, "Nursing", "Record nursing care", "Record vitals, notes, handovers, intake/output, medication, care tasks and indents."),

        new(Permissions.HousekeepingRead, "Housekeeping", "View cleaning tasks", "View cleaning tasks, their checklist and photos."),
        new(Permissions.HousekeepingWrite, "Housekeeping", "Carry out cleaning tasks", "Create, assign and start cleaning tasks, tick the checklist, attach photos and submit for review."),
        new(Permissions.HousekeepingReview, "Housekeeping", "Review cleaning", "Approve or return submitted cleaning tasks. Approving a bed cleaning makes the bed available."),

        new(Permissions.MembershipsRead, "Memberships", "View memberships", "View membership plans and patient memberships."),
        new(Permissions.MembershipsSell, "Memberships", "Sell memberships", "Sell, renew and cancel patient memberships."),
        new(Permissions.MembershipPlansManage, "Memberships", "Manage membership plans", "Create and edit membership plans, fees and discounts."),

        new(Permissions.DoctorPaymentsRead, "Payments", "View payments", "View doctor and referral doctor payments, breakdowns and settlement history."),
        new(Permissions.DoctorPaymentsManage, "Payments", "Settle payments", "Settle doctor and referral doctor payments."),
        new(Permissions.WorkTasksManage, "Tasks", "Manage employee tasks", "Assign tasks to employees and update any task."),
        new(Permissions.WorkTasksOwn, "Tasks", "Own tasks", "See and update the tasks assigned to the signed-in employee."),
        new(Permissions.MrdRead, "Registers", "View MRD register", "View medical record files."),
        new(Permissions.MrdManage, "Registers", "Manage MRD register", "Add medical record files and change their status."),
        new(Permissions.InsuranceRead, "Registers", "View insurance / TPA", "View preauthorizations and claims."),
        new(Permissions.InsuranceManage, "Registers", "Manage insurance / TPA", "Add preauthorizations and claims and change their status."),
        new(Permissions.TheatreRead, "Registers", "View theatre schedule", "View operation theatre bookings."),
        new(Permissions.TheatreManage, "Registers", "Manage theatre schedule", "Book operation theatre slots and change their status."),
        new(Permissions.EquipmentRead, "Registers", "View equipment register", "View equipment and daily checks."),
        new(Permissions.EquipmentManage, "Registers", "Manage equipment register", "Add equipment, change status and record daily photo checks."),

        new(Permissions.ReportsCashRead, "Reports", "View cash ledger", "View money received and paid out."),
        new(Permissions.SettingsManage, "Administration", "Manage hospital settings", "Edit hospital details (name, address, GSTIN) and the department, job role, category and referral doctor lists."),
        new(Permissions.RolesRead, "Administration", "View roles", "View roles and their permissions."),
        new(Permissions.RolesManage, "Administration", "Manage roles", "Create, edit and retire roles and their permissions."),
        new(Permissions.UsersRead, "Administration", "View user access", "View which roles each user holds."),
        new(Permissions.UsersManage, "Administration", "Manage user access", "Assign and remove user roles."),
        new(Permissions.AuditRead, "Administration", "View audit log", "Read the hospital audit log."),
        new(Permissions.NotificationsAll, "Notifications", "Notifications from all modules", "See every module's notifications (administrators, HR), not only the screens this role opens."),
        new(Permissions.FloorsManage, "Nursing", "Manage floors", "Create and edit hospital floors for nurse duty."),
    };

    private static readonly HashSet<string> Codes = new(All.Select(p => p.Code), StringComparer.Ordinal);

    public static bool Contains(string code) => Codes.Contains(code);

    private static readonly IReadOnlyDictionary<string, string> GroupByCode = All.ToDictionary(p => p.Code, p => p.Module, StringComparer.Ordinal);
    public static string GroupOfCode(string code) => GroupByCode.GetValueOrDefault(code, string.Empty);

    public static readonly IReadOnlyList<string> AccessAdministration = new[] { Permissions.RolesManage, Permissions.UsersManage };

    public const string HospitalAdministratorRoleName = "Hospital Administrator";
}
