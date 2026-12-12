-- One large hospital's nursing history: 500,000 record lines over 3 years and 100,000 care tasks (admissions are not needed to read them).
SET session_replication_role = replica;
CREATE TEMP TABLE h AS SELECT gen_random_uuid() AS id;
CREATE TEMP TABLE adm AS SELECT gen_random_uuid() AS id FROM generate_series(1, 5000);
INSERT INTO "NursingEntries" ("Id","HospitalId","AdmissionId","NurseEmployeeId","NurseName","Kind","Text","RecordedAtUtc","CreatedAtUtc","UpdatedAtUtc","IsDeleted")
SELECT gen_random_uuid(), (SELECT id FROM h), (SELECT id FROM adm OFFSET (g % 5000) LIMIT 1), gen_random_uuid(), 'Nurse ' || (g % 40),
  (ARRAY['Vitals','Note','Handover','Intake/Output','Medication'])[1 + g % 5], 'BP 120/80, pulse 78, temperature 98.6 F, patient comfortable, ' || g,
  now() - make_interval(mins => g * 2), now(), now(), false
FROM generate_series(1, 500000) g;
INSERT INTO "CareTasks" ("Id","HospitalId","AdmissionId","Name","AssigneeEmployeeId","AssigneeName","Priority","DueAtUtc","Done","CreatedAtUtc","UpdatedAtUtc","IsDeleted")
SELECT gen_random_uuid(), (SELECT id FROM h), (SELECT id FROM adm OFFSET (g % 5000) LIMIT 1), 'Task ' || g, gen_random_uuid(), 'Nurse ' || (g % 40), 'Routine',
  now() - make_interval(mins => g * 10), g % 100 >= 3, now(), now(), false
FROM generate_series(1, 100000) g;
