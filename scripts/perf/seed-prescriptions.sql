-- One large hospital's prescription history: 200,000 prescriptions (3 medicine lines each) over 3 years (reads only, so no patients are needed).
SET session_replication_role = replica;
CREATE TEMP TABLE h AS SELECT gen_random_uuid() AS id;
CREATE TEMP TABLE pt AS SELECT gen_random_uuid() AS id FROM generate_series(1, 20000);
INSERT INTO "Prescriptions" ("Id","HospitalId","PrescriptionNumber","PatientId","PatientName","DoctorName","PrescriptionDate","TotalAmount","AmountReceived","IsExternalPharmacy","Status","CreatedAtUtc","UpdatedAtUtc","IsDeleted")
SELECT gen_random_uuid(), (SELECT id FROM h), 'RX-' || lpad(g::text, 6, '0'), (SELECT id FROM pt OFFSET (g % 20000) LIMIT 1), 'Patient ' || (g % 20000), 'Dr ' || (g % 30),
  (now() - make_interval(mins => g * 8))::date, 150, true, false, (ARRAY['Dispensed','Dispensed','Dispensed','Prescribed','Cancelled'])[1 + g % 5],
  now() - make_interval(mins => g * 8), now(), false
FROM generate_series(1, 200000) g;
INSERT INTO "PrescriptionItems" ("Id","PrescriptionId","MedicineName","Dose","Form","Route","Frequency","Duration","Quantity","DispensedQuantity","UnitPrice","LineTotal")
SELECT gen_random_uuid(), p."Id", 'Medicine ' || k, '500 mg', 'Tablet', 'Oral', 'TDS', '5 days', 15, 15, 2, 30
FROM "Prescriptions" p CROSS JOIN generate_series(1, 3) k;
ANALYZE "Prescriptions"; ANALYZE "PrescriptionItems";
