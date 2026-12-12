# Database tables

PostgreSQL 16, created only by EF Core migrations (`HMS.API/Infrastructure/Migrations`, applied by `scripts/setup-database.ps1`). 52 tables including `__EFMigrationsHistory`, as found in the local database on 19 November 2026.

**Rules that apply to every hospital table**
- It has a `HospitalId` column, and the application filters every query by the signed-in user's hospital. The database also enforces this: a link to another row is a composite foreign key `(HospitalId, XId)`, so a row can never point at another hospital's record.
- `IsDeleted` / `DeletedAtUtc` give soft deletes; nothing clinical or financial is removed.
- `CreatedAtUtc` / `ModifiedAtUtc` and the user columns record who changed what.
- Display numbers such as UHID, invoice or admission numbers come from `NumberSequences` and are unique per hospital.

## Platform and access

| Table | Holds | Notes |
|---|---|---|
| Hospitals | Each hospital (tenant) | Not hospital-scoped itself |
| SubscriptionPlans | Plans a hospital can be on | Platform data |
| HospitalSubscriptions | A hospital's current plan, dates and grace period | Expiry blocks the hospital with HTTP 403 `HOSPITAL_SUBSCRIPTION_EXPIRED` |
| HospitalSubscriptionHistories | Every subscription change | Append-only |
| Users | Sign-in accounts (hospital staff and the platform administrator) | Password hash, security stamp, must-change-password flag |
| Permissions | The fixed permission catalogue | Synced from code at start-up; unknown codes cannot be stored |
| Roles | A hospital's own roles | Hospital Administrator is created with every hospital |
| RolePermissions | Which permissions each role grants | Only cascade in the schema (role → its permissions) |
| UserRoles | Which roles each user holds | Last access administrator cannot be removed |
| AuditEvents | Security and data audit log | Read with `audit.read` |
| NumberSequences | One counter per hospital and number series | Atomic `INSERT … ON CONFLICT DO UPDATE` |

## People

| Table | Holds | Notes |
|---|---|---|
| Patients | Registered patients (UHID) | Soft delete only |
| Employees | Staff directory; optional link to a login (`UserId`) | Department alone grants nothing |
| Doctors | Doctor profile on an employee | |
| DoctorTariffSchedules | Fees and hospital share percentages, dated | Doctor share = 100 − hospital share |
| DoctorWeeklySchedules | Working hours per weekday | |

## Outpatient

| Table | Holds |
|---|---|
| Appointments | Bookings and tokens |
| ClinicalConsultations | Doctor workspace records (notes, medicines, orders) |
| Prescriptions, PrescriptionItems | Prescriptions and their medicines |
| OpInvoices, OpInvoiceLines | OP bills and their lines |
| OpInvoicePayments | OP receipts (OPR numbers) |

## Inpatient

| Table | Holds |
|---|---|
| Wards, Rooms, Beds | Ward structure, bed status and cleaning cycle |
| Admissions | Admissions on a bed, totals, history |
| AdmissionCharges, AdmissionPayments | IP charges and payments |
| NursingEntries | Append-only nursing record (vitals, notes, handover, intake/output, medication) |
| CareTasks | Nursing care tasks |
| NurseAssignments | Nurse responsible for each admission |
| Indents | Ward requests to Pharmacy, Laboratory, Radiology |

## Diagnostics and pharmacy

| Table | Holds |
|---|---|
| DiagnosticTests, DiagnosticTestPriceSchedules | Test catalogue and dated prices |
| DiagnosticOrders | Lab and radiology orders, samples, results, report versions |
| Medicines | Medicine catalogue |
| MedicineBatches | Stock by batch and expiry; stock never goes below zero |
| PharmacySales, PharmacySaleLines | Sales and the batches they used |
| PharmacyReturns | Returns against sale lines |

## Housekeeping and memberships

| Table | Holds | Notes |
|---|---|---|
| HousekeepingTasks | Cleaning tasks with checklist and photo keys | One task per bed per cleaning cycle; approval releases the bed |
| MembershipPlans | Plans with discount, fees and eligible departments | |
| PatientMemberships | Memberships sold, with the plan's benefits copied at sale | Cancel keeps the row |

## Operations

| Table | Holds | Notes |
|---|---|---|
| Vendors | Suppliers | Unique name per hospital |
| VendorPayables | Vendor invoices owed | Unique invoice reference per vendor |
| DoctorEarnings | Doctor share per bill, with the rates used | Each bill allocated once |
| OperationsPayments | Payments against a payable or a doctor earning | Exactly one of the two |
| WorkTasks | Tasks given to employees | |
| RegisterRecords | MRD, Insurance / TPA, Operation theatre and Equipment records | Fields as JSON, checked by the server |
| EquipmentChecks | Daily equipment photo check | One per record per day |

## Files

Photos and documents are not stored in tables. The tables keep a storage key (for example `HousekeepingTasks.BeforePhotoKey`). Files go to private S3 when it is enabled, otherwise to `wwwroot/uploads` on the API machine. Production S3 access uses the EC2 instance role without static credentials. The local upload folder is not directly served by the API and is git-ignored. Hospital files are only readable through authenticated API endpoints by signed-in users of the same hospital; platform onboarding documents require a platform administrator.
