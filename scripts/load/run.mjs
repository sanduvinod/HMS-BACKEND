// HMS workflow load test. Each virtual user (VU) is a signed-in staff member of one hospital who keeps working: it searches patients,
// opens the appointment list, registers patients, books appointments, bills a visit, checks notifications and opens the dashboard.
//   node run.mjs --vus 100 --duration 60 --ramp 15 --think 1500 --label baseline [--apis http://127.0.0.1:5101,http://127.0.0.1:5102]
//
// VUs are connections doing work with think time between steps; they are NOT "active users" (a signed-in user is idle most of the time).
import { spawn } from 'node:child_process';
import { writeFileSync, mkdirSync } from 'node:fs';
import { join } from 'node:path';
import { Api, HERE, ROOT, loadFixture, percentile, sleep, sql } from './lib.mjs';

const arg = (n, d) => { const i = process.argv.indexOf('--' + n); return i > 0 ? process.argv[i + 1] : d; };
const VUS = +arg('vus', 50), DURATION = +arg('duration', 60), RAMP = +arg('ramp', 10), THINK = +arg('think', 1500), LABEL = arg('label', 'run');
const fixture = loadFixture();
const APIS = arg('apis', fixture.base.replace('/api/v1', '')).split(',').map(s => s.trim() + '/api/v1');
const MIX = JSON.parse(arg('mix', '{}'));

// ---- recording ----
const okLat = [];                  // latencies of successful (2xx) requests only
const stats = new Map();           // label -> { lat: number[], ok, business, auth, throttled, server, network }
const errTimeline = new Map();     // second -> failed requests (5xx, network, throttled)
const timeline = new Map();        // second -> count
const record = (label, status, ms, err) => {
  let s = stats.get(label); if (!s) stats.set(label, s = { lat: [], ok: 0, business: 0, auth: 0, throttled: 0, server: 0, network: 0, networkKinds: {} });
  s.lat.push(ms);
  if (err) { s.network++; s.networkKinds[err] = (s.networkKinds[err] || 0) + 1; }
  else if (status >= 200 && status < 300) { s.ok++; okLat.push(ms); }
  else if (status === 429) s.throttled++;
  else if (status === 401 || status === 403) s.auth++;
  else if (status >= 400 && status < 500) s.business++;
  else s.server++;
  const sec = Math.floor((performance.now() - t0) / 1000); timeline.set(sec, (timeline.get(sec) || 0) + 1);
  if (err || status >= 500 || status === 429) errTimeline.set(sec, (errTimeline.get(sec) || 0) + 1);
};

// ---- sign in one account per hospital (VUs of that hospital share it) ----
const t0 = performance.now();
const hospitals = [];
for (const h of fixture.hospitals) {
  const api = new Api(APIS[0]);
  const r = await api.call('POST', '/auth/login', { body: { username: h.admin, password: h.password } });
  if (r.status !== 200) throw new Error(`login failed for ${h.admin}: ${r.status} ${r.text.slice(0, 200)}`);
  hospitals.push({ ...h, token: r.json.token });
}

// ---- resource sampler ----
const samples = [];
const sampler = spawn('powershell', ['-NoProfile', '-File', join(HERE, 'sampler.ps1'), '-Interval', '2'], { stdio: ['ignore', 'pipe', 'ignore'] });
let buf = ''; sampler.stdout.on('data', d => { buf += d; let i; while ((i = buf.indexOf('\n')) >= 0) { const line = buf.slice(0, i).trim(); buf = buf.slice(i + 1); try { samples.push({ ...JSON.parse(line), conns: lastConns }); } catch { /* partial */ } } });
let lastConns = null, connPeak = 0, activePeak = 0;
const connTimer = setInterval(() => {
  try {
    const [total, active] = sql(`SELECT count(*), count(*) FILTER (WHERE state = 'active') FROM pg_stat_activity WHERE datname = current_database() AND application_name LIKE 'hms-api%'`).split('|').map(Number);
    lastConns = total; connPeak = Math.max(connPeak, total); activePeak = Math.max(activePeak, active);
  } catch { /* a failed sample is not a failed test */ }
}, 2000);

// ---- workflows ----
const rnd = n => Math.floor(Math.random() * n);
const pick = a => a[rnd(a.length)];
const today = () => new Date().toISOString().slice(0, 10);
const isoDay = d => new Date(Date.now() + d * 86400000).toISOString().slice(0, 10);
const NAMES = ['Anita', 'Ravi', 'Sunita', 'Amit', 'Meera', 'Rahul', 'Priya', 'Vikram'];

const workflows = {
  patient_search: async (c) => c.api.call('GET', `/patients?page=1&pageSize=25&search=${encodeURIComponent(pick(NAMES))}`, { token: c.h.token, label: 'GET patients?search' }),
  patient_page: async (c) => c.api.call('GET', `/patients?page=${1 + rnd(40)}&pageSize=25`, { token: c.h.token, label: 'GET patients?page' }),
  appointment_list: async (c) => c.api.call('GET', `/appointments?page=1&pageSize=10&date=${isoDay(-rnd(30))}`, { token: c.h.token, label: 'GET appointments?page' }),
  notifications: async (c) => c.api.call('GET', '/notifications/unread-count', { token: c.h.token, label: 'GET notifications/unread-count' }),
  dashboard: async (c) => c.api.call('GET', `/analytics/overview?from=${isoDay(-29)}&to=${today()}`, { token: c.h.token, label: 'GET analytics/overview (30d)' }),
  register_patient: async (c) => c.api.call('POST', '/patients', { token: c.h.token, label: 'POST patients', body: { fullName: `${pick(NAMES)} Load${Date.now() % 1e6}${rnd(1e4)}`, gender: pick(['Male', 'Female']), age: 18 + rnd(60), phone: '9' + String(100000000 + rnd(899999999)), city: 'Pune' } }),
  book_appointment: async (c) => {
    const d = pick(c.h.doctors);
    const time = `${String(8 + rnd(12)).padStart(2, '0')}:${pick(['00', '10', '20', '30', '40', '50'])}`;
    return c.api.call('POST', '/appointments', { token: c.h.token, label: 'POST appointments', body: { patientId: c.h.seedPatientId, patientName: 'Seed Patient', patientPhone: '9000000001', doctorId: d.id, doctorName: d.name, appointmentDate: isoDay(1 + rnd(300)), appointmentTime: time, consultationFee: 500, paymentReceived: false } });
  },
  bill_visit: async (c) => {
    const d = pick(c.h.doctors);
    return c.api.call('POST', '/billing/op-invoices', { token: c.h.token, label: 'POST billing/op-invoices', body: { patientId: c.h.seedPatientId, patientName: 'Seed Patient', doctorName: d.name, totalPaid: 500, paymentMode: 'Cash', lines: [{ consultationDoctorId: d.id, category: 'Consultation', itemName: 'Consultation', price: 500, quantity: 1, lineTotal: 500 }] } });
  },
};
// Weights approximate a front-office/clinic mix: mostly reads, with the writes that matter for integrity.
const WEIGHTS = { patient_search: 30, patient_page: 8, appointment_list: 17, notifications: 15, dashboard: 5, register_patient: 9, book_appointment: 9, bill_visit: 7, ...MIX };
const bag = Object.entries(WEIGHTS).flatMap(([k, w]) => Array(w).fill(k));

// ---- run ----
const endAt = performance.now() + (RAMP + DURATION) * 1000;
const clients = [];
async function vu(i) {
  await sleep(RAMP * 1000 * i / VUS);                    // linear ramp-up
  const c = { h: hospitals[i % hospitals.length], api: new Api(APIS[i % APIS.length], record) };
  clients.push(c);
  while (performance.now() < endAt) {
    await workflows[pick(bag)](c);
    await sleep(THINK * (0.4 + Math.random() * 1.2));   // think time
  }
}
console.log(`[${LABEL}] ${VUS} VUs, ramp ${RAMP}s, hold ${DURATION}s, think ~${THINK}ms, ${APIS.length} API instance(s), ${hospitals.length} hospitals`);
const dbBefore = sql(`SELECT xact_commit, xact_rollback, deadlocks, temp_files FROM pg_stat_database WHERE datname = current_database()`);
const started = performance.now();
await Promise.all(Array.from({ length: VUS }, (_, i) => vu(i)));
const elapsed = (performance.now() - started) / 1000;
const dbAfter = sql(`SELECT xact_commit, xact_rollback, deadlocks, temp_files FROM pg_stat_database WHERE datname = current_database()`);
clearInterval(connTimer); sampler.kill();

// ---- report ----
const rows = [...stats.entries()].map(([label, s]) => {
  const l = s.lat.slice().sort((a, b) => a - b);
  return { label, n: l.length, p50: percentile(l, 50), p95: percentile(l, 95), p99: percentile(l, 99), max: l[l.length - 1], ok: s.ok, business: s.business, auth: s.auth, throttled: s.throttled, server: s.server, network: s.network, networkKinds: s.networkKinds };
}).sort((a, b) => b.n - a.n);
const total = rows.reduce((a, r) => a + r.n, 0);
const all = [...stats.values()].flatMap(s => s.lat).sort((a, b) => a - b);
const sum = k => rows.reduce((a, r) => a + r[k], 0);
const steady = [...timeline.entries()].filter(([s]) => s >= RAMP && s < RAMP + DURATION).map(([, n]) => n);
const avg = a => a.length ? a.reduce((x, y) => x + y, 0) / a.length : 0;
const mx = (k) => Math.max(0, ...samples.map(s => s[k] ?? 0));
const av = (k) => +avg(samples.filter(s => s[k] != null).map(s => s[k])).toFixed(1);
const [c0, r0, d0, t0f] = dbBefore.split('|').map(Number), [c1, r1, d1, t1f] = dbAfter.split('|').map(Number);
const summary = {
  label: LABEL, vus: VUS, apiInstances: APIS.length, hospitals: hospitals.length, thinkMs: THINK, rampSeconds: RAMP, holdSeconds: DURATION, elapsedSeconds: +elapsed.toFixed(1),
  requests: total, rpsOverall: +(total / elapsed).toFixed(1), rpsSteadyAvg: +avg(steady).toFixed(1), rpsSteadyPeak: Math.max(0, ...steady),
  latencyOkMs: (() => { const l = okLat.slice().sort((a, b) => a - b); return { n: l.length, p50: +percentile(l, 50).toFixed(1), p95: +percentile(l, 95).toFixed(1), p99: +percentile(l, 99).toFixed(1), max: +(l[l.length - 1] || 0).toFixed(1) }; })(),
  latencyMs: { p50: +percentile(all, 50).toFixed(1), p95: +percentile(all, 95).toFixed(1), p99: +percentile(all, 99).toFixed(1), max: +(all[all.length - 1] || 0).toFixed(1) },
  outcomes: { ok2xx: sum('ok'), business4xx: sum('business'), auth401403: sum('auth'), throttled429: sum('throttled'), server5xx: sum('server'), networkOrTimeout: sum('network') },
  errorRatePct: +((sum('server') + sum('network') + sum('throttled') + sum('auth')) / Math.max(1, total) * 100).toFixed(2),
  resources: { apiCpuPctAvg: av('apiCpuPct'), apiCpuPctMax: mx('apiCpuPct'), pgCpuPctAvg: av('pgCpuPct'), pgCpuPctMax: mx('pgCpuPct'), loadGenCpuPctAvg: av('nodeCpuPct'), apiMemMBMax: mx('apiMemMB'), pgMemMBMax: mx('pgMemMB'), apiThreadsMax: mx('apiThreads'), freeMemMBMin: Math.min(...samples.map(s => s.freeMemMB ?? 1e9)) },
  database: { appConnectionsPeak: connPeak, activeQueriesPeak: activePeak, commits: c1 - c0, rollbacks: r1 - r0, deadlocks: d1 - d0, tempFiles: t1f - t0f },
  failuresPerSecond: [...errTimeline.entries()].sort((a, b) => a[0] - b[0]).map(([second, failed]) => ({ second, failed })),
  perEndpoint: rows,
};
mkdirSync(join(ROOT, 'docs', 'load-results'), { recursive: true });
writeFileSync(join(ROOT, 'docs', 'load-results', `${LABEL}.json`), JSON.stringify(summary, null, 1));
console.log(JSON.stringify({ ...summary, perEndpoint: undefined, failuresPerSecond: undefined }, null, 1));
if (summary.failuresPerSecond.length) console.log('failures per second:', summary.failuresPerSecond.map(f => `${f.second}s:${f.failed}`).join(' '));
console.table(rows.map(r => ({ endpoint: r.label, n: r.n, p50: +r.p50.toFixed(0), p95: +r.p95.toFixed(0), p99: +r.p99.toFixed(0), max: +r.max.toFixed(0), ok: r.ok, '4xx': r.business, auth: r.auth, '429': r.throttled, '5xx': r.server, net: r.network })));
process.exit(0);
