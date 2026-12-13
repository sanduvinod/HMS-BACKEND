# API endpoints

All 139 endpoints of the Galen HMS API, generated from the controller source on 19 November 2026. "Access" is the permission the endpoint requires; "any of" means one of the listed permissions is enough. Permissions are checked against the database on every request. Only `auth/change-password` and `auth/me` are open to any signed-in user, and only `auth/login` to anyone. Some endpoints check a further permission inside the action, for example discharging with a balance due, releasing a report, or managing a particular register.

| Area | Method | Route | Access |
|---|---|---|---|
| Access | GET | `/api/v1/access/permissions` | roles.read |
| Access | GET | `/api/v1/access/roles` | roles.read |
| Access | GET | `/api/v1/access/roles/{id:guid}` | roles.read |
| Access | POST | `/api/v1/access/roles` | roles.manage |
| Access | PUT | `/api/v1/access/roles/{id:guid}` | roles.manage |
| Access | DELETE | `/api/v1/access/roles/{id:guid}` | roles.manage |
| Access | GET | `/api/v1/access/users` | users.read |
| Access | PUT | `/api/v1/access/users/{userId:guid}/roles` | users.manage |
| Access | GET | `/api/v1/access/audit` | audit.read |
| Access | POST | `/api/v1/access/users/from-employee/{employeeId:guid}` | users.manage |
| Access | POST | `/api/v1/access/users/{userId:guid}/reset-password` | users.manage |
| Admissions | GET | `/api/v1/admissions` | admissions.read |
| Admissions | GET | `/api/v1/admissions/{id}` | admissions.read |
| Admissions | POST | `/api/v1/admissions` | admissions.create |
| Admissions | POST | `/api/v1/admissions/{id}/charges` | admissions.charges.add |
| Admissions | POST | `/api/v1/admissions/{id}/payments` | billing.collect |
| Admissions | POST | `/api/v1/admissions/{id}/calculate-bill` | billing.create |
| Admissions | POST | `/api/v1/admissions/{id}/discharge` | admissions.discharge |
| Admissions | POST | `/api/v1/admissions/{id}/transfer` | admissions.transfer |
| Admissions | PUT | `/api/v1/admissions/{id}/charges/{chargeId}` | admissions.charges.add |
| Admissions | DELETE | `/api/v1/admissions/{id}/charges/{chargeId}` | admissions.charges.add |
| Appointments | GET | `/api/v1/appointments` | appointments.read |
| Appointments | POST | `/api/v1/appointments` | appointments.create |
| Appointments | PUT | `/api/v1/appointments/{id}/status` | appointments.update_status |
| Appointments | PUT | `/api/v1/appointments/{id}/reschedule` | appointments.update_status |
| Auth | POST | `/api/v1/auth/login` | anonymous |
| Auth | POST | `/api/v1/auth/change-password` | signed in |
| Auth | GET | `/api/v1/auth/me` | signed in |
| Beds | GET | `/api/v1/beds/wards` | beds.read |
| Beds | POST | `/api/v1/beds/wards` | beds.manage |
| Beds | GET | `/api/v1/beds` | beds.read |
| Beds | POST | `/api/v1/beds` | beds.manage |
| Beds | PUT | `/api/v1/beds/{id}/status` | beds.update_status |
| Consultations | GET | `/api/v1/clinical/consultations` | consultations.read |
| Consultations | POST | `/api/v1/clinical/consultations` | consultations.write |
| Consultations | PUT | `/api/v1/clinical/consultations/{id}` | consultations.write |
| Consultations | POST | `/api/v1/clinical/consultations/{id}/finalize` | consultations.write |
| Diagnostics | GET | `/api/v1/diagnostics/tests` | diagnostics.catalog.read |
| Diagnostics | POST | `/api/v1/diagnostics/tests` | diagnostics.catalog.manage |
| Diagnostics | POST | `/api/v1/diagnostics/tests/{id}/prices` | diagnostics.catalog.manage |
| Diagnostics | GET | `/api/v1/diagnostics/tests/{id}/prices` | diagnostics.catalog.read |
| Diagnostics | PUT | `/api/v1/diagnostics/tests/{id}` | diagnostics.catalog.manage |
| Doctors | GET | `/api/v1/doctors` | doctors.read |
| Doctors | POST | `/api/v1/doctors` | doctors.manage |
| Doctors | POST | `/api/v1/doctors/{id}/tariffs` | doctors.manage |
| Doctors | GET | `/api/v1/doctors/{id}/tariffs` | doctors.read |
| Doctors | PUT | `/api/v1/doctors/{id}` | doctors.manage |
| Employees | GET | `/api/v1/employees` | employees.read |
| Employees | POST | `/api/v1/employees` | employees.manage |
| Employees | PUT | `/api/v1/employees/{id}` | employees.manage |
| Employees | PUT | `/api/v1/employees/{id}/toggle-status` | employees.manage |
| Housekeeping | GET | `/api/v1/housekeeping/tasks` | housekeeping.read |
| Housekeeping | GET | `/api/v1/housekeeping/staff` | housekeeping.read |
| Housekeeping | POST | `/api/v1/housekeeping/tasks` | housekeeping.write |
| Housekeeping | PUT | `/api/v1/housekeeping/tasks/{id:guid}/assignee` | housekeeping.write |
| Housekeeping | POST | `/api/v1/housekeeping/tasks/{id:guid}/start` | housekeeping.write |
| Housekeeping | PUT | `/api/v1/housekeeping/tasks/{id:guid}/checks` | housekeeping.write |
| Housekeeping | POST | `/api/v1/housekeeping/tasks/{id:guid}/photos/{kind}` | housekeeping.write |
| Housekeeping | DELETE | `/api/v1/housekeeping/tasks/{id:guid}/photos/{kind}` | housekeeping.write |
| Housekeeping | GET | `/api/v1/housekeeping/tasks/{id:guid}/photos/{kind}` | housekeeping.read |
| Housekeeping | POST | `/api/v1/housekeeping/tasks/{id:guid}/submit` | housekeeping.write |
| Housekeeping | POST | `/api/v1/housekeeping/tasks/{id:guid}/review` | housekeeping.review |
| LabOrders | GET | `/api/v1/diagnostics/orders` | lab.orders.read |
| LabOrders | POST | `/api/v1/diagnostics/orders` | lab.orders.create |
| LabOrders | POST | `/api/v1/diagnostics/orders/{id}/transition` | lab.orders.read |
| Medicines | GET | `/api/v1/medicines` | medicines.read |
| Medicines | GET | `/api/v1/medicines/{id}` | medicines.read |
| Medicines | POST | `/api/v1/medicines` | medicines.manage |
| Medicines | PUT | `/api/v1/medicines/{id}` | medicines.manage |
| Medicines | POST | `/api/v1/medicines/{id}/stock-adjust` | medicines.adjust_stock |
| Medicines | DELETE | `/api/v1/medicines/{id}` | medicines.delete |
| Memberships | GET | `/api/v1/memberships/plans` | any of: memberships.read, billing.create, pharmacy.dispense, admissions.charges.add |
| Memberships | POST | `/api/v1/memberships/plans` | memberships.plans.manage |
| Memberships | PUT | `/api/v1/memberships/plans/{id:guid}` | memberships.plans.manage |
| Memberships | GET | `/api/v1/memberships` | any of: memberships.read, billing.create, pharmacy.dispense, admissions.charges.add |
| Memberships | POST | `/api/v1/memberships` | memberships.sell |
| Memberships | POST | `/api/v1/memberships/{id:guid}/cancel` | memberships.sell |
| Nursing | GET | `/api/v1/nursing/entries` | nursing.read |
| Nursing | POST | `/api/v1/nursing/entries` | nursing.write |
| Nursing | GET | `/api/v1/nursing/tasks` | nursing.read |
| Nursing | POST | `/api/v1/nursing/tasks` | nursing.write |
| Nursing | POST | `/api/v1/nursing/tasks/{id:guid}/complete` | nursing.write |
| Nursing | GET | `/api/v1/nursing/assignments` | nursing.read |
| Nursing | PUT | `/api/v1/nursing/assignments/{admissionId:guid}` | nursing.write |
| Nursing | GET | `/api/v1/nursing/indents` | any of: nursing.read, pharmacy.dispense, lab.orders.read |
| Nursing | POST | `/api/v1/nursing/indents` | nursing.write |
| Nursing | POST | `/api/v1/nursing/indents/{id:guid}/transition` | any of: nursing.write, pharmacy.dispense, lab.orders.create |
| OpBilling | GET | `/api/v1/billing/op-invoices` | billing.read |
| OpBilling | GET | `/api/v1/billing/op-invoices/{id}` | billing.read |
| OpBilling | POST | `/api/v1/billing/op-invoices` | billing.create |
| OpBilling | POST | `/api/v1/billing/op-invoices/{id}/payments` | billing.collect |
| Finance | GET | `/api/v1/finance/vendors` | finance.read |
| Finance | POST | `/api/v1/finance/vendors` | finance.manage |
| Finance | PUT | `/api/v1/finance/vendors/{id:guid}` | finance.manage |
| Finance | GET | `/api/v1/finance/payables` | finance.read |
| Finance | POST | `/api/v1/finance/payables` | finance.manage |
| Finance | POST | `/api/v1/finance/payables/{id:guid}/payments` | finance.manage |
| DoctorPayments | GET | `/api/v1/doctor-payments` | doctor_payments.read |
| DoctorPayments | POST | `/api/v1/doctor-payments` | doctor_payments.manage |
| DoctorPayments | POST | `/api/v1/doctor-payments/{id:guid}/payments` | doctor_payments.manage |
| WorkTasks | GET | `/api/v1/work-tasks` | any of: work_tasks.manage, work_tasks.own |
| WorkTasks | GET | `/api/v1/work-tasks/scope` | any of: work_tasks.manage, work_tasks.own |
| WorkTasks | POST | `/api/v1/work-tasks` | work_tasks.manage |
| WorkTasks | POST | `/api/v1/work-tasks/{id:guid}/status` | any of: work_tasks.manage, work_tasks.own |
| Registers | GET | `/api/v1/registers` | any of: mrd.read, insurance.read, theatre.read, equipment.read, mrd.manage, insurance.manage, theatre.manage, equipment.manage |
| Registers | POST | `/api/v1/registers` | any of: mrd.manage, insurance.manage, theatre.manage, equipment.manage |
| Registers | POST | `/api/v1/registers/{id:guid}/status` | any of: mrd.manage, insurance.manage, theatre.manage, equipment.manage |
| Registers | GET | `/api/v1/registers/{id:guid}/checks` | any of: equipment.read, equipment.manage |
| Registers | POST | `/api/v1/registers/{id:guid}/checks` | equipment.manage |
| Registers | GET | `/api/v1/registers/{id:guid}/checks/{checkId:guid}/photo` | any of: equipment.read, equipment.manage |
| Patients | GET | `/api/v1/patients` | patients.read |
| Patients | POST | `/api/v1/patients` | patients.create |
| Patients | GET | `/api/v1/patients/{id}` | patients.read |
| Patients | PUT | `/api/v1/patients/{id}` | patients.update |
| Patients | DELETE | `/api/v1/patients/{id}` | patients.delete |
| Pharmacy | GET | `/api/v1/pharmacy/stock` | medicines.read |
| Pharmacy | POST | `/api/v1/pharmacy/stock/receipts` | medicines.adjust_stock |
| Pharmacy | GET | `/api/v1/pharmacy/sales` | pharmacy.dispense |
| Pharmacy | POST | `/api/v1/pharmacy/sales` | pharmacy.dispense |
| Pharmacy | POST | `/api/v1/pharmacy/sales/{id:guid}/returns` | pharmacy.dispense |
| Prescriptions | GET | `/api/v1/pharmacy/prescriptions` | prescriptions.read |
| Prescriptions | POST | `/api/v1/pharmacy/prescriptions` | prescriptions.create |
| Prescriptions | PUT | `/api/v1/pharmacy/prescriptions/{id}/dispense` | pharmacy.dispense |
| Bulk invoice | POST | `/api/v1/invoices/issue/op-invoices` | billing.read |
| Bulk invoice | POST | `/api/v1/invoices/issue/pharmacy-sales` | pharmacy.dispense |
| Bulk invoice | POST | `/api/v1/invoices/issue/admissions` | admissions.read |
| Bulk invoice | POST | `/api/v1/invoices/issue/diagnostic-reports` | lab.read or radiology.read |
| Rooms | GET | `/api/v1/rooms/tiers` | rooms.read |
| Rooms | GET | `/api/v1/rooms` | rooms.read |
| Rooms | POST | `/api/v1/rooms` | rooms.manage |
| Rooms | POST | `/api/v1/rooms/bulk` | rooms.manage |
| Rooms | PUT | `/api/v1/rooms/{id}` | rooms.manage |
| Storage | POST | `/api/v1/storage/upload` | storage.upload |
| Storage | DELETE | `/api/v1/storage/{*fileKey}` | storage.delete |
| SuperAdmin | GET | `/api/v1/superadmin/hospitals` | platform admin |
| SuperAdmin | POST | `/api/v1/superadmin/hospitals` | platform admin |
| SuperAdmin | PUT | `/api/v1/superadmin/hospitals/{id}/toggle-status` | platform admin |
| SuperAdmin | GET | `/api/v1/superadmin/subscription-plans` | platform admin |
| SuperAdmin | POST | `/api/v1/superadmin/subscription-plans` | platform admin |
| SuperAdmin | GET | `/api/v1/superadmin/hospitals/{hospitalId}/subscription` | platform admin |
| SuperAdmin | POST | `/api/v1/superadmin/hospitals/{hospitalId}/subscription` | platform admin |
| SuperAdmin | PUT | `/api/v1/superadmin/hospitals/{hospitalId}/subscription/extend` | platform admin |
| SuperAdmin | GET | `/api/v1/superadmin/subscriptions/history` | platform admin |
