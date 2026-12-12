# UI ↔ API ↔ database map

How each screen of the Galen HMS UI (`D:\hms-ui\Galen-HMS`) reaches the API and which tables it uses. The full endpoint list with the permission each one needs is in [API_ENDPOINTS.md](API_ENDPOINTS.md).

## How the UI talks to the API
- `src/api.ts`: `ApiSession` sends every call to `/api/v1/…` with the sign-in token. The token is kept in memory only, so reloading the tab signs the user out; nothing is written to browser storage. It also handles 401 (signed out), 403 `HOSPITAL_SUBSCRIPTION_EXPIRED` and `PASSWORD_CHANGE_REQUIRED`.
- `src/api-stores.ts`: one API store per module. Each extends the screen's in-memory store and overrides its data and change hooks. The screens are unchanged and still check input first; the server then decides, and its copy replaces the screen's. A refused change shows a message and reloads from the server.
- `src/main.ts`: registers the API stores and creates them at start-up, so they all load after sign-in.
- Menus: `VIEW_PERMISSIONS` in `src/app.ts` hides screens the user's permissions don't cover. This is a display hint only: the API checks every request again against the database.
- Screens use readable ids (UHID, invoice number, employee code); each record also carries the server id (`apiId`) used in API calls.

## Screens

| Screen (menu) | UI store → API store | Endpoints (`/api/v1`) | Tables | Permission to open |
|---|---|---|---|---|
| Sign-in, change password | `ApiSession` | `auth/login`, `auth/change-password`, `auth/me` | Users, UserRoles, RolePermissions, Hospitals, HospitalSubscriptions | — |
| Patients / Register | PatientStore → `ApiPatientStore` | `patients` | Patients | patients.read / patients.create |
| Appointments | AppointmentStore → `ApiAppointmentStore` | `appointments`, `doctors` | Appointments, Doctors, DoctorWeeklySchedules | appointments.read |
| OP billing | InvoiceStore → `ApiInvoiceStore` | `billing/op-invoices` (+ `/{id}/payments`) | OpInvoices, OpInvoiceLines, OpInvoicePayments | billing.read |
| Admissions & beds, IP billing | InpatientStore → `ApiInpatientStore` | `admissions`, `beds`, `beds/wards`, `rooms` | Admissions, AdmissionCharges, AdmissionPayments, Beds, Wards, Rooms | admissions.read, beds.read |
| Doctor workspace | ClinicalStore → `ApiClinicalStore` | `clinical/consultations` (+ `/finalize`), `pharmacy/prescriptions` | ClinicalConsultations, Prescriptions, PrescriptionItems | consultations.read |
| Laboratory, Radiology | DiagnosticsStore → `ApiDiagnosticsStore` | `diagnostics/tests` (catalogue, prices), `diagnostics/orders` (+ `/transition`) | DiagnosticTests, DiagnosticTestPriceSchedules, DiagnosticOrders | lab.orders.read |
| Pharmacy | PharmacyStore → `ApiPharmacyStore` | `medicines`, `pharmacy` (stock, sales, returns, prescriptions) | Medicines, MedicineBatches, PharmacySales, PharmacySaleLines, PharmacyReturns | prescriptions.read, medicines.read |
| Nursing | NursingStore → `ApiNursingStore` | `nursing/entries`, `nursing/tasks`, `nursing/assignments` | NursingEntries, CareTasks, NurseAssignments | nursing.read |
| Indents (inside Nursing, Pharmacy, Laboratory, Radiology) | shared `indentStore` → `connectIndents` | `nursing/indents` (+ `/{id}/transition`) | Indents | nursing.write to raise; pharmacy.dispense or lab.orders.create to act |
| Housekeeping | HousekeepingStore → `ApiHousekeepingStore` | `housekeeping/tasks`, `/staff`, `/photos/{before\|after}`, `/review` | HousekeepingTasks, Beds (release on approval), Employees | housekeeping.read |
| Memberships (and member discounts in billing) | MembershipStore → `ApiMembershipStore` | `memberships`, `memberships/plans` | MembershipPlans, PatientMemberships | memberships.read |
| Employees | EmployeeStore → `ApiEmployeeStore` | `employees` (+ login creation, status) | Employees, Users, UserRoles | employees.read |
| Employee dashboard | reads Employees | `employees` | Employees | employees.read |
| Settings → Doctors & hours | `ApiDoctorSync` | `doctors` | Doctors, DoctorTariffSchedules, DoctorWeeklySchedules, Employees | roles.read (screen); doctors.manage to save |
| Settings → Roles & access | `access.ts` | `access/permissions`, `access/roles`, `access/users` | Roles, RolePermissions, UserRoles, Permissions | roles.read |
| Finance | OperationsStore → `ApiOperationsStore` | `finance/vendors`, `finance/payables` (+ `/payments`) | Vendors, VendorPayables, OperationsPayments | finance.read |
| Doctor payments | OperationsStore → `ApiOperationsStore` | `doctor-payments` (+ `/payments`) | DoctorEarnings, OperationsPayments; reads OpInvoices, Admissions, PharmacySales, DoctorTariffSchedules | doctor_payments.read |
| Tasks | OperationsStore → `ApiOperationsStore` | `work-tasks`, `work-tasks/scope`, `/{id}/status` | WorkTasks, Employees | work_tasks.manage or work_tasks.own |
| MRD, Insurance / TPA, Operation theatre, Equipment | OperationsStore → `ApiOperationsStore` | `registers`, `/{id}/status`, `/{id}/checks` (+ photo) | RegisterRecords, EquipmentChecks | mrd / insurance / theatre / equipment `.read` or `.manage` |
| Dashboard and reports | read the stores above | — | (data of the screens above) | — |
| Super Admin (platform) | — | `superadmin/hospitals`, `superadmin/subscription-plans`, `…/subscription` | Hospitals, SubscriptionPlans, HospitalSubscriptions, HospitalSubscriptionHistories | platform administrator |

## Kept only in the browser (not on the server)
- Settings → Departments, Categories, Referral doctors.
- Reports → daily closing snapshots ("Save closing snapshot").
- Notifications (activity feed) and the voice-dictation helpers.

These reset when the page is reloaded. See [OPEN_ISSUES.md](OPEN_ISSUES.md).
