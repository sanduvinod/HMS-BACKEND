-- One large hospital's management lists: 100,000 vendor payables, 300,000 doctor earnings (about one payment each) and 100,000 work tasks
-- over 3 years. Reads only, so related masters (doctors, employees) are not needed.
SET session_replication_role = replica;
CREATE TEMP TABLE h AS SELECT gen_random_uuid() AS id;
CREATE TEMP TABLE v AS SELECT gen_random_uuid() AS id FROM generate_series(1, 300);
INSERT INTO "Vendors" ("Id","HospitalId","Name","Phone","Category","Address","CreatedAtUtc","UpdatedAtUtc","IsDeleted")
SELECT id, (SELECT id FROM h), 'Vendor ' || row_number() OVER (), '9999999999', 'Pharma', 'Address', now(), now(), false FROM v;
INSERT INTO "VendorPayables" ("Id","HospitalId","PayableNumber","VendorId","Reference","BillDate","DueDate","ReminderDate","Priority","Total","PaidTotal","Note","CreatedAtUtc","UpdatedAtUtc","IsDeleted")
SELECT gen_random_uuid(), (SELECT id FROM h), 'FIN-' || g, (SELECT id FROM v OFFSET (g % 300) LIMIT 1), 'INV-' || g, current_date - (g / 90), current_date - (g / 90) + 30, current_date - (g / 90) + 25,
  'Normal', 5000, 2500, 'note', now() - make_interval(mins => g * 15), now(), false
FROM generate_series(1, 100000) g;
INSERT INTO "OperationsPayments" ("Id","HospitalId","VendorPayableId","Amount","Mode","PaymentDate","Reference","CreatedAtUtc","UpdatedAtUtc","IsDeleted")
SELECT gen_random_uuid(), "HospitalId", "Id", 2500, 'Bank', current_date, 'REF', now(), now(), false FROM "VendorPayables";
INSERT INTO "DoctorEarnings" ("Id","HospitalId","EarningNumber","SourceNumber","SourceType","DoctorId","DoctorName","Breakdown","EntitledOn","Total","CreatedAtUtc","UpdatedAtUtc","IsDeleted")
SELECT gen_random_uuid(), (SELECT id FROM h), 'DOC-' || g, 'BILL-' || g, 'OP', gen_random_uuid(), 'Dr ' || (g % 40), 'Consultation 70%', current_date - (g / 270), 700, now() - make_interval(mins => g * 5), now(), false
FROM generate_series(1, 300000) g;
INSERT INTO "OperationsPayments" ("Id","HospitalId","DoctorEarningId","Amount","Mode","PaymentDate","Reference","CreatedAtUtc","UpdatedAtUtc","IsDeleted")
SELECT gen_random_uuid(), "HospitalId", "Id", 700, 'Cash', current_date, 'REF', now(), now(), false FROM "DoctorEarnings";
INSERT INTO "WorkTasks" ("Id","HospitalId","TaskNumber","Title","EmployeeId","EmployeeName","Floor","DueDate","Priority","Note","Status","CreatedAtUtc","UpdatedAtUtc","IsDeleted")
SELECT gen_random_uuid(), (SELECT id FROM h), 'WORK-' || g, 'Task ' || g, gen_random_uuid(), 'Employee ' || (g % 200), 'Floor 1', current_date, 'Normal', 'note',
  (ARRAY['Completed','Completed','Assigned','In progress','Cancelled'])[1 + g % 5], now() - make_interval(mins => g * 15), now(), false
FROM generate_series(1, 100000) g;
ANALYZE;
