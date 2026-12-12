# Test results — 19 November 2026

Run on the code at API commit `81ad9b3` and UI commit `37804c7`. Everything below was actually run; nothing is assumed.

## API: 70 of 70 passed

`dotnet test HMS.sln` against PostgreSQL 16.13 (local, port 55432), .NET SDK 10.0.401 (net8.0 build, `DOTNET_ROLL_FORWARD=Major`). The integration tests start the real API in-process and run it against a fresh `hms_test_*` database that every migration has been applied to.

- 70 passed, 0 failed.
- Also full-suite green in two earlier runs the same day.
- Known flake: in one earlier full run that day, `AccessControlTests.Revoking_a_permission_blocks_the_live_session_on_its_next_request` failed once. It passed alone and in all three full runs since. The cause was not identified; see OPEN_ISSUES.md.

What the tests cover:

**ArchitectureTests**
- Catalogue has no platform capability and unique codes
- Controllers never touch the database
- Every endpoint states its access rule
- Every permission used by an endpoint is in the catalogue and none is unused
- Layers reference only inward
- No endpoint authorizes by role name
- Unknown permission code fails at start up

**Integration.AccessControlTests**
- Anonymous requests are rejected everywhere but login
- Custom role name grants exactly its permissions
- Deactivated staff session is rejected
- Last access administrator is protected
- Login returns capabilities but token carries identity only
- Platform and hospital scopes never overlap
- Revoking a permission blocks the live session on its next request
- Role and access changes are audited
- Role named like an administrator grants nothing by its name
- Temporary password blocks work and change revokes old token
- Two admins removing each other at once leave exactly one
- Unknown permission codes are rejected

**Integration.AppointmentAndDoctorTests**
- Doctor update keeps tariff history and hides bank details from readers
- Reschedule cancel and transitions follow the rules
- Slots cannot be double booked and names come from records

**Integration.ClinicalTests**
- Discharge summary needs a discharged admission once
- Draft is editable finalize validates and then locks

**Integration.DiagnosticsTests**
- Lab workflow rejection permissions and amendment versions
- Radiology needs a slot and a narrative report

**Integration.HousekeepingTests**
- Discharge queues cleaning and approval releases the bed
- Manual tasks without a bed
- Review needs its own permission and a bed still waiting for that cycle

**Integration.InpatientTests**
- Bed status changes are saved and occupied only through admission
- Ward bed admission charges payments transfer and discharge

**Integration.MembershipTests**
- Billing staff can read but not sell and hospitals stay apart
- Server sets fee end date and refuses overlaps

**Integration.ModuleWorkflowTests**
- Outpatient and inpatient flow runs through every module

**Integration.NursingTests**
- Administrator role receives permissions added later
- Entries tasks and assignment only while admitted
- Indents follow their workflow and department permissions

**Integration.OpBillingTests**
- Invoice keeps receipts discount reason and payment rules

**Integration.OperationsTests**
- Doctor share is calculated from the stored bill
- Employees see and move only their own tasks
- Registers check fields clashes and their own permissions
- Vendor payables take payments up to the balance

**Integration.PharmacyTests**
- Concurrent sales never oversell a batch
- Prescription dispensing uses earliest expiry and refuses shortage
- Receipt sale return and stock rules

**Integration.SchemaAndRealtimeTests**
- Api refuses to start on a database with pending migrations
- Clients cannot publish events and platform admin has no queue
- Fresh database receives every migration and the permission catalogue
- Live connection is closed when the user is deactivated

**Integration.StaffLoginTests**
- Login for existing staff and password reset

**Integration.SubscriptionAndNumberingTests**
- Expired subscription blocks work with the exact response and renewal restores it
- Hospital users cannot renew their own subscription
- Number sequence is atomic under concurrency
- Parallel registrations get distinct numbers per hospital
- Subscription rules(status: "Active", endInDays: -1, graceInDays: 5, expired: False)
- Subscription rules(status: "Active", endInDays: -1, graceInDays: null, expired: True)
- Subscription rules(status: "Active", endInDays: 10, graceInDays: null, expired: False)
- Subscription rules(status: "Expired", endInDays: 100, graceInDays: null, expired: True)
- Subscription rules(status: "GracePeriod", endInDays: -10, graceInDays: -1, expired: True)
- Subscription rules(status: "Suspended", endInDays: 100, graceInDays: null, expired: True)

**Integration.TenantIsolationTests**
- Database rejects cross hospital references without the application
- Deleting a patient through the api is a soft delete
- Every tenant reference has a composite key in the database
- Hospital B cannot book hospital A patient
- Hospital B cannot read change or delete hospital A patients
- Hospital chosen by the browser is ignored
- Nothing cascades and a hospital with data cannot be hard deleted

**ProductionAuthRegressionTests**
- RealJwtService IncludesCurrentSecurityStamp
- RealJwtService RejectsMissingSecret
- RealPasswordService RejectsWrongPasswordAndMalformedHash

## UI: build passes; 17 of 18 test files pass

- `npx ng build` (Angular CLI 22.2.4, Node 24.21.0): succeeds; initial bundle 1.34 MB (261 kB compressed). Template warnings only (optional-chain hints), no errors.
- Node logic tests (`node tests/*.test.cjs`): 17 of 18 files pass, 229 checks in total.

| File | Result |
|---|---|
| activity-indents.test.cjs | Pass (13 checks) |
| appointments-settings.test.cjs | **Fails**: TypeError: Cannot set properties of undefined (setting 'name') |
| billing.test.cjs | Pass (13 checks) |
| catalogue-editing.test.cjs | Pass (12 checks) |
| clinical.test.cjs | Pass (11 checks) |
| connected-workflows.test.cjs | Pass (10 checks) |
| diagnostics.test.cjs | Pass (17 checks) |
| employees.test.cjs | Pass (16 checks) |
| galen-enhancements.test.cjs | Pass (10 checks) |
| housekeeping.test.cjs | Pass (12 checks) |
| inpatient.test.cjs | Pass (20 checks) |
| management-workflows.test.cjs | Pass (15 checks) |
| membership-nursing-voice.test.cjs | Pass (24 checks) |
| op-collections.test.cjs | Pass (9 checks) |
| pharmacy.test.cjs | Pass (17 checks) |
| registration-voice.test.cjs | Pass (21 checks) |
| requested-settings.test.cjs | Pass (3 checks) |
| searchable-select.test.cjs | Pass (7 checks) |

`appointments-settings` fails at its fourth test. That test calls a hospital-details form (`saveHospital`) that is not in the Settings screen of the UI as received on 18 November 2026 (commit `5d3bb33`). The hospital name now comes from the signed-in hospital, so the test is outdated, and it was already failing before this work. Its first three tests pass.

## Checked by hand in the browser

Against the local API and database, every connected screen was checked by saving data through the screen and confirming it on the server. That includes sign-in, patients, appointments, OP billing, admissions and IP billing, laboratory and radiology, pharmacy, doctor workspace, roles and access, staff logins, nursing and indents, housekeeping, memberships, finance, doctor payments, tasks and the equipment register.

Photos (housekeeping, equipment checks) were uploaded by handing a generated image to the file input, because the browser's file picker cannot be driven by the test tools. The MRD, Insurance / TPA and Operation theatre registers were checked by the API tests only, not on screen.
