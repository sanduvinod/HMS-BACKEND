# IgnoreQueryFilters audit (6 Dec 2026)

`IgnoreQueryFilters()` switches off the automatic `HospitalId == current hospital` filter. There are **61 call sites in 16 files**
(migrations excluded). Every site was read. `HMS.Tests/ArchitectureTests.cs` now fails if a site is added or removed without review.

**Result: no cross-hospital leak found.** Every site is either bound by an explicit hospital or user id, runs in platform scope, or
returns only a name or a yes/no. Two low-severity disclosures and one performance note are listed under "Findings".

| Class | Where | Why the filter is off | Bound by | Verdict |
|---|---|---|---|---|
| **A. Identity before tenant is known** (14) | `AccessSnapshotLoader` ×5, `AuthService` ×8 (user-id-keyed lockout updates), `AccessAdministratorGuard` ×1 | The caller's hospital is only known after the user row is read | User id from the signed token plus security-stamp and hospital-binding check; the guard filters `HospitalId == hospitalId` | Keep |
| **B. Platform scope** (39) | `SuperAdminService` ×23, `SubscriptionExpiryNotifier` ×1, `DbInitializer` ×10, `AppDbContext:1184` ×1, `DiagnosticDepartmentProvisioning` ×4 | Cross-hospital by design | `SuperAdminService` is used only by `SuperAdminController`, which has class-level `[RequirePlatformAdmin]` (verified: no other consumer). The notifier and initializer run at start-up or in the background. `DiagnosticDepartmentProvisioning` filters `HospitalId == hospitalId` on every query and its callers pass the caller's own hospital (or the order's, read through the filter) | Keep |
| **C. Display-name lookups** (6) | `BedsService:99`, `DoctorHistoryService:38`, `EmployeeHistoryService:40`, `OpInvoiceHistoryService:43`, `PatientHistoryService:63`, `SettingsService:309` | Show who made a change. Platform administrators have no hospital, so the filter would hide them | The ids come from audit rows already filtered to the caller's hospital | Keep, see finding 1 |
| **D. Cross-hospital uniqueness and names** (5) | `EmployeesService:207,240`, `AccessAdministrationService:240,267,297` | Usernames are globally unique, so the check must see all hospitals | Yes/no result only; hospital-name lookups use the caller's own hospital id; `:240` is the audit actor name (same as class C) | Keep, see finding 2 |

## Findings
1. **Low: platform staff identity shown to hospital users.** Class C lookups (and `AccessAdministrationService:240`) resolve audit
   actors with the filter off, so when a platform administrator changed a record the hospital's history shows that person's full
   name and username. No other hospital's data is involved. Option: show "Platform support" instead. This changes what screens
   display, so it needs a product decision and is **not** applied.
2. **Low: case-sensitive username checks.** `EmployeesService:207` and `AccessAdministrationService:267` compare `Username ==`,
   while sign-in and `SuperAdminService` compare case-insensitively, so `Nurse1` and `nurse1` can both be created. Fixed together
   with the username index (Phase 0 item 3).
3. **Performance note (not a leak).** `DiagnosticDepartmentProvisioning.EnsureDefaultsAsync` runs from ordinary hospital requests
   (`DiagnosticsService:42,173,259`, `LabOrdersService:176,370`) and issues about four queries each time. To be measured and
   reduced in the query-optimization stage.
4. **Related, outside this audit.** `SuperAdminController.UploadOnboardingDocument` stores the client-declared content type and does
   not check the file's header, unlike `StorageController`. Platform administrators only, but it should use `UploadFileTypes`.

## Also guarded by tests
- Every table with `HospitalId` has a tenant filter, except the reviewed `HospitalSubscription`, `HospitalSubscriptionHistory` and
  `Notification` (scoped by hand in their services). Tables without `HospitalId` are only the listed platform or child tables.
- 98 GET routes were called as hospital A with hospital B's ids in every route parameter. No response contained B's data.
