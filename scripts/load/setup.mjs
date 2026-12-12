// Creates the load-test tenants through the real API, then bulk-seeds volume with SQL on the scratch database.
//   node setup.mjs [--hospitals 10] [--staff 20] [--patients 20000] [--appointments 30000] [--api http://127.0.0.1:5101]
import { Api, PG, saveFixture, sql } from './lib.mjs';

const arg = (n, d) => { const i = process.argv.indexOf('--' + n); return i > 0 ? process.argv[i + 1] : d; };
const H = +arg('hospitals', 10), STAFF = +arg('staff', 20), PATIENTS = +arg('patients', 20000), APPTS = +arg('appointments', 30000);
const BASE = arg('api', 'http://127.0.0.1:5101') + '/api/v1';
const PASSWORD = 'Load-Test-Passw0rd!', NEWPASS = 'Load-Test-Strong-Passw0rd!';
const api = new Api(BASE);
const must = (r, what) => { if (r.status < 200 || r.status >= 300) throw new Error(`${what} failed: ${r.status} ${r.errored} ${r.text.slice(0, 300)}`); return r.json; };
const rnd = n => Math.floor(Math.random() * n);

// The bootstrap platform administrator must replace its first password; later runs sign in with the new one.
let saLogin = await api.call('POST', '/auth/superadmin/login', { body: { username: 'superadmin', password: NEWPASS } });
if (saLogin.status !== 200) {
  saLogin = must(await api.call('POST', '/auth/superadmin/login', { body: { username: 'superadmin', password: PASSWORD } }), 'superadmin login');
  saLogin = must(await api.call('POST', '/auth/change-password', { token: saLogin.token, body: { currentPassword: PASSWORD, newPassword: NEWPASS } }), 'superadmin password');
} else saLogin = saLogin.json;
const sa = saLogin.token;
const fixture = { base: BASE, hospitals: [], createdAt: new Date().toISOString(), db: PG.db };

for (let n = 1; n <= H; n++) {
  const suffix = Math.random().toString(36).slice(2, 8).toUpperCase();
  const letters = Array.from({ length: 5 }, (_, i) => String.fromCharCode(65 + (n * 3 + i * 7 + rnd(5)) % 26)).join('');
  const created = must(await api.call('POST', '/superadmin/hospitals', {
    token: sa, body: {
      code: `L${n}${suffix}`, name: `Load Hospital ${n} ${suffix}`, gstin: `27${letters}1234F1Z5`, panNumber: `${letters}1234F`,
      incorporationNumber: `U${n}0000MH2020PTC${String(n + rnd(900)).padStart(6, '0')}`,
      dmHoDocumentUrl: 'platform/hospital-onboarding/dm-ho/test.pdf', gstDocumentUrl: 'platform/hospital-onboarding/gst/test.pdf',
      panDocumentUrl: 'platform/hospital-onboarding/pan/test.pdf', incorporationDocumentUrl: 'platform/hospital-onboarding/incorporation/test.pdf',
      contactEmail: `contact${n}.${suffix.toLowerCase()}@hospital.test`, contactPhone: '9876543210', addressLine1: '1 Load Road', city: 'Mumbai', state: 'Maharashtra', postalCode: '400001',
    },
  }), `hospital ${n}`);
  const temp = created.generatedTemporaryPassword;
  let login = must(await api.call('POST', '/auth/login', { body: { username: created.adminUsername, password: temp } }), 'admin login');
  login = must(await api.call('POST', '/auth/change-password', { token: login.token, body: { currentPassword: temp, newPassword: NEWPASS } }), 'admin password');
  const token = login.token;

  const spec = ['Cardiology', 'Orthopaedics', 'General Medicine', 'Paediatrics', 'Gynaecology'];
  const doctors = [];
  for (let d = 0; d < 5; d++) {
    const doc = must(await api.call('POST', '/doctors', {
      token, body: {
        firstName: 'Asha', lastName: `Rao${d}${suffix}`, gender: 'Female', phone: '9' + String(100000000 + rnd(899999999)), email: `d${d}.${suffix}.${n}@h.test`,
        department: spec[d], specialization: spec[d], qualification: 'MBBS', medicalCouncilRegNo: `REG${n}${d}${rnd(99999)}`, slotDurationMinutes: 10,
        opConsultationFee: 500, ipVisitFee: 800, emergencyFee: 1000, hospitalOpSharePercentage: 30, hospitalIpSharePercentage: 30, hospitalDiagnosticSharePercentage: 30, hospitalPharmacySharePercentage: 30,
        nationalId: String(100000000000 + rnd(899999999999)), panNumber: Array.from({ length: 5 }, () => String.fromCharCode(65 + rnd(26))).join('') + String(1000 + rnd(8999)) + 'F',
        bankName: 'Test Bank', bankAccountNumber: String(100000000 + rnd(899999999)), bankIfsc: 'ABCD0123456', licenceFileKeys: [`h_${created.id}/licence.pdf`],
        schedules: [0, 1, 2, 3, 4, 5, 6].map(day => ({ dayOfWeek: day, startTime: '00:00:00', endTime: '23:50:00', maxTokens: 500 })),
      },
    }), `doctor ${d}`);
    doctors.push({ id: doc.id, name: doc.name || doc.fullName });
  }
  fixture.hospitals.push({ index: n, id: created.id, admin: created.adminUsername, password: NEWPASS, doctors, code: `L${n}${suffix}` });
  console.log(`hospital ${n}/${H} ready (${created.id})`);
}

const tStart = Date.now();
// ---- Volume: clone one real patient / appointment row per hospital with generate_series (valid by construction). ----
for (const h of fixture.hospitals) {
  const token = must(await api.call('POST', '/auth/login', { body: { username: h.admin, password: h.password } }), 'login').token;
  const seed = must(await api.call('POST', '/patients', { token, body: { fullName: 'Seed Patient', gender: 'Female', age: 40, phone: '9000000001', city: 'Pune' } }), 'seed patient');
  h.seedPatientId = seed.id;
  const today = new Date().toISOString().slice(0, 10);
  must(await api.call('POST', '/appointments', { token, body: { patientId: seed.id, patientName: 'Seed Patient', patientPhone: '9000000001', doctorId: h.doctors[0].id, doctorName: h.doctors[0].name, appointmentDate: today, appointmentTime: '10:00', consultationFee: 500, paymentReceived: true, paymentMode: 'Cash' } }), 'seed appointment');
  sql(`
    INSERT INTO "Patients"
    SELECT (jsonb_populate_record(NULL::"Patients", to_jsonb(t) || jsonb_build_object(
      'Id', gen_random_uuid(), 'Uhid', 'LD${h.index}-' || lpad(g::text, 7, '0'),
      'FullName', (ARRAY['Anita','Ravi','Sunita','Amit','Meera','Rahul','Priya','Vikram'])[1 + g % 8] || ' ' || (ARRAY['Sharma','Patel','Rao','Verma','Nair','Singh','Iyer','Khan'])[1 + (g / 8) % 8] || ' ' || g,
      'Phone', '9' || lpad((100000000 + g)::text, 9, '0'), 'Gender', (ARRAY['Male','Female','Other'])[1 + g % 3], 'AgeYears', 1 + g % 90,
      'RegisteredDate', (current_date - (g % 365))::text, 'IsActive', true))).*
    FROM "Patients" t, generate_series(1, ${PATIENTS}) g WHERE t."Id" = '${seed.id}';`);
  // Temp tables with an index on the row number turn the pairing into hash joins (joins on computed row numbers over large arrays were minutes slower).
  sql(`
    CREATE TEMP TABLE pp AS SELECT (row_number() OVER (ORDER BY "Id"))::int rn, "Id", "FullName", "Phone" FROM "Patients" WHERE "HospitalId" = '${h.id}';
    CREATE UNIQUE INDEX ON pp(rn);
    CREATE TEMP TABLE dd AS SELECT (row_number() OVER (ORDER BY "Id"))::int rn, "Id" FROM "Doctors" WHERE "HospitalId" = '${h.id}';
    ANALYZE pp; ANALYZE dd;
    WITH tpl AS (SELECT * FROM "Appointments" WHERE "HospitalId" = '${h.id}' LIMIT 1), cnt AS (SELECT (SELECT count(*) FROM pp)::int pn, (SELECT count(*) FROM dd)::int dn)
    INSERT INTO "Appointments"
    SELECT (jsonb_populate_record(NULL::"Appointments", to_jsonb(tpl) || jsonb_build_object(
      'Id', gen_random_uuid(), 'TokenNumber', 'LT' || g, 'PatientId', pp."Id", 'PatientName', pp."FullName", 'PatientPhone', pp."Phone",
      'AppointmentDate', (current_date - (g % 120))::text, 'AppointmentTime', lpad((8 + g % 10)::text, 2, '0') || ':' || lpad(((g % 6) * 10)::text, 2, '0'),
      'Status', (ARRAY['Completed','Completed','Completed','Booked','Cancelled','No Show','Checked in'])[1 + g % 7], 'DoctorId', dd."Id", 'DoctorName', 'Dr Load'))).*
    FROM generate_series(1, ${APPTS}) g CROSS JOIN cnt CROSS JOIN tpl
    JOIN pp ON pp.rn = 1 + (g * 7) % cnt.pn JOIN dd ON dd.rn = 1 + g % cnt.dn;`);
  saveFixture(fixture);
  console.log(`hospital ${h.index}: seeded (${((Date.now() - tStart) / 1000).toFixed(0)}s elapsed)`);
}
saveFixture(fixture);
sql('ANALYZE');
console.log(sql(`SELECT 'patients', count(*) FROM "Patients" UNION ALL SELECT 'appointments', count(*) FROM "Appointments"`));
