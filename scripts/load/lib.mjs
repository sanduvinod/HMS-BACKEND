// Shared helpers for the HMS load harness (plain Node 18+, no dependencies).
import { spawnSync } from 'node:child_process';
import { readFileSync, writeFileSync, existsSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { dirname, join } from 'node:path';

export const HERE = dirname(fileURLToPath(import.meta.url));
export const ROOT = join(HERE, '..', '..');
export const FIXTURE = process.env.HMS_LOAD_FIXTURE || join(ROOT, '.tools', 'load-fixture.json');
export const PSQL = join(ROOT, '.tools', 'pgsql', 'bin', 'psql.exe');
export const PG = { host: 'localhost', port: '55433', user: 'postgres', db: process.env.HMS_LOAD_DB || 'hms_load' };

if (!/^hms_(load|test)/.test(PG.db)) throw new Error(`Refusing to touch database '${PG.db}': the load harness only runs on hms_load* / hms_test* scratch databases.`);

export const sleep = ms => new Promise(r => setTimeout(r, ms));
export const loadFixture = () => JSON.parse(readFileSync(FIXTURE, 'utf8'));
export const saveFixture = f => writeFileSync(FIXTURE, JSON.stringify(f, null, 1));
export const fixtureExists = () => existsSync(FIXTURE);

/** Runs SQL on the scratch database through psql; returns trimmed stdout. */
export function sql(text, { tuples = true } = {}) {
  const args = ['-h', PG.host, '-p', PG.port, '-U', PG.user, '-d', PG.db, '-v', 'ON_ERROR_STOP=1', ...(tuples ? ['-tA'] : []), '-c', text];
  const r = spawnSync(PSQL, args, { encoding: 'utf8', maxBuffer: 1 << 26 });
  if (r.status !== 0) throw new Error(`psql failed: ${r.stderr || r.stdout}`);
  return r.stdout.trim();
}

/** A tiny API client: JSON in/out, bearer token, per-call timing handed to `record`. */
export class Api {
  constructor(base, record) { this.base = base; this.record = record; }
  async call(method, path, { token, body, label, timeoutMs = 30000 } = {}) {
    const t0 = performance.now();
    let status = 0, text = '', errored = '';
    try {
      const res = await fetch(this.base + path, {
        method, signal: AbortSignal.timeout(timeoutMs),
        headers: { 'content-type': 'application/json', ...(token ? { authorization: `Bearer ${token}` } : {}) },
        body: body === undefined ? undefined : JSON.stringify(body),
      });
      status = res.status; text = await res.text();
    } catch (e) { errored = e.name === 'TimeoutError' ? 'timeout' : (e.cause?.code || e.message); }
    const ms = performance.now() - t0;
    this.record?.(label || `${method} ${path.split('?')[0]}`, status, ms, errored);
    let json = null; try { json = text ? JSON.parse(text) : null; } catch { /* non-JSON body */ }
    return { status, json, text, ms, errored };
  }
}

export function percentile(sorted, p) {
  if (!sorted.length) return 0;
  return sorted[Math.min(sorted.length - 1, Math.max(0, Math.ceil(p / 100 * sorted.length) - 1))];
}
