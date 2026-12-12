// Fast volume seeding: copies hospital 1's patients and appointments (already seeded by setup.mjs) into hospitals 2..N of the fixture.
// A plain INSERT ... SELECT with ids re-mapped is many times faster than setup.mjs's per-row jsonb cloning (19 min per 200k patients there).
//   HMS_LOAD_DB=hms_load2 HMS_LOAD_FIXTURE=... node clone-hospitals.mjs
import { loadFixture, saveFixture, sql } from './lib.mjs';

const fixture = loadFixture();
const src = fixture.hospitals[0];
const cols = t => sql(`SELECT column_name FROM information_schema.columns WHERE table_name='${t}' AND table_schema='public' ORDER BY ordinal_position`).split(/\r?\n/).map(x => x.trim()).filter(Boolean);
const list = (t, over) => cols(t).map(c => over[c] ?? `s."${c}"`).join(', ');
const names = t => cols(t).map(c => `"${c}"`).join(', ');

for (const h of fixture.hospitals.slice(1)) {
  const t0 = Date.now();
  const have = +sql(`SELECT count(*) FROM "Patients" WHERE "HospitalId"='${h.id}'`);
  if (have > 1000) { console.log(`hospital ${h.index}: already has ${have} patients, skipped`); continue; }
  // Old->new id maps, kept in real tables so the appointment copy is a hash join.
  sql(`
    DROP TABLE IF EXISTS pmap; DROP TABLE IF EXISTS dmap;
    CREATE UNLOGGED TABLE pmap AS SELECT "Id" old_id, gen_random_uuid() new_id FROM "Patients" WHERE "HospitalId"='${src.id}';
    CREATE UNIQUE INDEX ON pmap(old_id);
    CREATE UNLOGGED TABLE dmap AS
      SELECT a."Id" old_id, b."Id" new_id FROM
      (SELECT "Id", row_number() OVER (ORDER BY "Id") rn FROM "Doctors" WHERE "HospitalId"='${src.id}') a JOIN
      (SELECT "Id", row_number() OVER (ORDER BY "Id") rn FROM "Doctors" WHERE "HospitalId"='${h.id}') b USING (rn);
    INSERT INTO "Patients" (${names('Patients')})
      SELECT ${list('Patients', { Id: 'pmap.new_id', HospitalId: `'${h.id}'::uuid`, Uhid: `replace(s."Uhid", 'LD${src.index}-', 'LD${h.index}-')` })}
      FROM "Patients" s JOIN pmap ON pmap.old_id = s."Id" WHERE s."HospitalId"='${src.id}';
    INSERT INTO "Appointments" (${names('Appointments')})
      SELECT ${list('Appointments', { Id: 'gen_random_uuid()', HospitalId: `'${h.id}'::uuid`, PatientId: 'pmap.new_id', DoctorId: 'dmap.new_id' })}
      FROM "Appointments" s JOIN pmap ON pmap.old_id = s."PatientId" JOIN dmap ON dmap.old_id = s."DoctorId" WHERE s."HospitalId"='${src.id}';
    DROP TABLE pmap; DROP TABLE dmap;`);
  h.seedPatientId = sql(`SELECT "Id" FROM "Patients" WHERE "HospitalId"='${h.id}' ORDER BY "Uhid" LIMIT 1`);
  saveFixture(fixture);
  console.log(`hospital ${h.index}: cloned in ${((Date.now() - t0) / 1000).toFixed(0)}s`);
}
sql('ANALYZE');
console.log(sql(`SELECT 'patients', count(*) FROM "Patients" UNION ALL SELECT 'appointments', count(*) FROM "Appointments"`));
