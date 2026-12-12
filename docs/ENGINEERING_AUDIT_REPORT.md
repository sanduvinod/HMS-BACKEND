# HMS – Production-Grade Architecture Audit, Optimization & Implementation: Engineering Report

Status: all changes are **local and uncommitted** (no branch, stage, commit, push, deploy, or migration against an existing database was performed).
Evidence tiers used throughout:

| Tier | Meaning |
|---|---|
| **Implemented** | Code/config exists in the working tree |
| **Tested** | Covered by an automated test that was executed (result quoted) |
| **Measured** | Observed in a load/DB measurement on the **single development laptop** (load generator + API + PostgreSQL share one machine) |
| **Verified in hosting environment** | Observed on the real deployment target. **Nothing in this report has this tier.** |
| **Not verified** | Stated as a recommendation or open item only |

All load figures are lower bounds from a shared laptop. They are **not** a capacity claim for production hardware.

## 1. Scope and method
Frontend (Angular 22), backend (ASP.NET Core 8), PostgreSQL, multi-tenancy, analytics, performance, load, observability, tests. Scratch database `hms_load` (10 hospitals, ~22k patients in the measured hospital) and per-run scratch test databases on a private PostgreSQL 55433 cluster. No existing database was migrated.

## 2. Summary of changes
| Area | Change | Tier |
|---|---|---|
| Analytics | New `GET api/v1/analytics/overview` + dashboard UI, DB-side aggregates, configurable fixed-offset time zone | Implemented, Tested (6 backend + 9 frontend tests), Measured in browser |
| Multi-instance safety | `SubscriptionExpiryNotifier` guarded by a Postgres advisory try-lock | Implemented, Tested (concurrency test, mutation-proven) |
| Overload protection | Opt-in (default off) global concurrency limiter returns fast 503 `SERVER_BUSY` + `Retry-After`; health endpoints exempt | Implemented, Tested, Measured at 5,000 VUs |
| Observability | `X-Correlation-Id` middleware (validated/echoed/generated), connection `Application Name`, `Database:MaxPoolSize` | Implemented, Tested |
| DB | Migration `20261207120000_LiveRowCountIndexes` (CONCURRENTLY partial indexes) | Implemented, Tested (real migrator), Measured A/B |
| API | CancellationToken on patient list/page | Implemented |
| Frontend | Shared chart components, `hms-state-block`, `hms-page-header`; silent-error HTTP token for background fetches; legacy dashboard moved to `/dashboard/modules` | Implemented, Tested |
| Tests | Migration-order tests made order-robust (see §14) | Tested |

## 3. Frontend audit
Findings (evidence: code reading, build output, browser measurement):
1. **Legacy dashboard loads whole lists**: 37 API calls and 11.2 MB per load (10 MB is the entire patient list) for a hospital with ~22k patients, 1.9 s of long tasks after sign-in (4 tasks). *Root cause:* dashboard counted client-side from full lists. *Change:* replaced as `/` by the analytics dashboard (one aggregate request); old page kept at `/dashboard/modules`.
2. Routes are lazy (65+ lazy chunks in the production build). No change needed.
3. Error interceptor toasted failures of background fetches (e.g. hospital logo 404 → console/toast noise). *Change:* `SILENT_HTTP_ERROR` context token + `api.blob(path, silent)`.
4. Legacy pickers that load every patient (see memory note "whole patient list") remain: **Not done**, belongs to a separate frontend pagination stage.
5. New code uses OnPush + signals, accessible controls (44 px targets, `aria-pressed`, labelled charts with text alternatives), responsive grid (2 columns → 1 at ≤900 px, tiles 2-up at ≤480 px).

Before/after (same hospital, same browser, full page load, **Measured**):

| | Legacy `/dashboard/modules` | New `/` |
|---|---|---|
| API calls | 37 | 10 |
| API payload | 11.2 MB | 0.03 MB |
| FCP / LCP | 700 ms | 696 ms |
| CLS | 0 | 0 |
| Long tasks | 1 (53 ms); after sign-in 4 tasks, 1.9 s total | 0 |

Not measured: INP, Lighthouse score, real mobile devices/throttled networks, viewports other than a spot check. **Not verified.**

## 4. Backend audit
- **N+1 / projections:** analytics uses only grouped LINQ aggregates; subscription notifier de-duplicated per-row existence checks into one batched `HashSet` query. Other services were not exhaustively re-audited in this pass.
- **Cancellation:** added to the patient list/page path; other endpoints not swept (**open item**).
- **Errors:** existing `AppExceptionMiddleware` kept; correlation id now emitted on every response including errors.
- **Multi-instance state** (code reading): rate limiter and any in-memory caches are per instance; SignalR is not used so no backplane is required; background jobs: notification compaction and subscription expiry use DB advisory locks (expiry fixed in this work). Graceful shutdown and health endpoints exist; behaviour under a real load balancer is **Not verified**.

## 5. Database audit
Method: `pg_stat_statements` and `EXPLAIN (ANALYZE, BUFFERS)` on the loaded scratch DB (`scripts/db-audit/audit.sql`).
- Bottleneck at 300–1,000 VUs is PostgreSQL CPU (60–70 % of the laptop) with the API at 8–12 %: **DB-bound**, not API-bound.
- Hot statements were live-row counts / list queries filtered by `IsDeleted = false`. *Change:* two partial indexes (live rows only), created CONCURRENTLY: `IX_Appointments_HospitalId_Live (HospitalId)` and `IX_Patients_HospitalId_Gender_Live (HospitalId, Gender) INCLUDE (RegisteredDate)`. Plans (EXPLAIN ANALYZE, 30,272 appointments / 20,246 patients, warm cache): appointment total 10.7–14.7 ms → 2.1–3.6 ms (1,200 → 29 buffers); patient totals by gender 8.3–11.6 ms → 4.2–10.3 ms (index-only scan).
- A/B at 500 VUs, same data and run profile: without indexes 204 RPS steady, p50 669 ms, p95 1,564 ms; with indexes 235 RPS, p50 445 ms, p95 1,033 ms (≈ +15 % throughput, −33 % p50/p95). **Measured.**
- Trigram index for patient search was evaluated and **rejected** (no benefit measured).
- Admissions/payments index evidence is incomplete: **Not done**.

### Connection pool sizing
Npgsql default `Maximum Pool Size` is 100 **per API instance**. Rule: `instances × MaxPoolSize + migration/admin/monitoring connections < max_connections`. Example: 4 instances × 100 = 400 > default `max_connections=100`, so set `Database:MaxPoolSize` (new) or the connection-string value (wins) accordingly. Connections show up as `hms-api` in `pg_stat_activity` (new `Application Name`). Observed peak at 500–1,000 VUs: 30 app connections for one instance, 60 for two (**Measured**), far below the cap, so the pool was not the limit in these runs. If many instances are needed, put PgBouncer (transaction mode) in front; this requires `No Reset On Close`/prepared-statement settings review and the advisory locks used by the background jobs are **transaction-level** (`pg_try_advisory_xact_lock`), which is compatible with transaction pooling. **Not verified** against a real PgBouncer.

### Vacuum / maintenance
Notification and payment tables are insert-heavy with updates on read flags. Recommendation (**Not verified**): keep autovacuum on, lower `autovacuum_vacuum_scale_factor` for the busiest tables if bloat is observed in `pg_stat_user_tables`; monitor `n_dead_tup`. No tuning was applied.

## 6. Multi-tenant performance and isolation
Analytics adds no `IgnoreQueryFilters` or raw SQL; the architecture-test allowlists are unchanged (SuperAdminService 26, DbInitializer 10). Tenant isolation tests (existing suite) and a new analytics isolation test pass (see §14). Per-hospital load: 10 hospitals active concurrently in every run.

## 7. Hospital Analytics Dashboard
- Endpoint requires `dashboard.view`; each section is returned only when the caller holds the matching module permission, otherwise `null` (UI hides it; a role with none sees an explanatory empty state).
- All numbers are DB aggregates; day buckets use `Analytics:TimeZone` (default `Asia/Kolkata`); only fixed-offset zones are accepted (DST zones are rejected at startup/request with a clear error rather than being mis-bucketed). Ranges up to 400 days; > 92 days are rolled up to months; empty buckets are filled.
- UI: presets 7/30/90/365 days + date pickers, skeleton, error with retry, per-section empty text, stale-response guard, accessible SVG charts (no chart library added).
- **Tested:** AnalyticsTests (6): totals vs known fixtures, permission nulling, tenant isolation, range validation, time-zone boundary, gap filling. Verified in a real browser against seeded data and cross-checked with the legacy dashboard figures. Note: in the measured hospital Admissions/Beds show 0 because that load fixture did not seed beds/admissions; this is not a defect.

## 8. Load and stress tests
Scripts: `scripts/load/*` (setup, run, sampler, start-api, UI server). Workload: realistic user mix (patient search, appointment lists, dashboards, billing lists, notifications...) with 1.5 s think time, 30 s ramp + 60 s hold, 10 hospitals. VU ≠ active user ≠ RPS: a VU thinks 1.5 s between calls, so VUs produce far fewer RPS than VUs.

| Run | VUs | API inst. | Steady RPS | p50 / p95 / p99 (ms) | Error % | API CPU / PG CPU % | App conns |
|---|---|---|---|---|---|---|---|
| smoke | 10 | 1 | 18.5 | 10 / 34 / 78 | 0 | – | 6 |
| p100 | 100 | 1 | 65.5 | 23 / 66 / 130 | 0 | 3.9 / 15.6 | 19 |
| diag300 | 300 | 1 | 183.9 | 76 / 282 / 420 | 0 | 7.6 / 57.6 | 30 |
| p500 | 500 | 1 | 178.2 | 886 / 1,958 / 2,422 | 0 | 7.5 / 65.6 | 30 |
| p500 after index | 500 | 1 | 230.7 | 471 / 1,115 / 1,832 | 0 | 12.4 / 60.6 | 30 |
| p1000 | 1,000 | 1 | 320.6 | 1,943 / 3,973 / 7,756 | 0 | 10.2 / 67.9 | 30 |
| p1000 two instances | 1,000 | 2 | 265.8 | 2,276 / 4,593 / 6,582 | 0 | 14.6 / 65.5 | 60 |
| p5000 | 5,000 | 1 | 245.7 | 15,869 / 30,411 / 31,181 | 7.4 (2,025 network/timeouts) | 11.4 / 70.0 | 30 |
| p5000 + overload guard | 5,000 | 1 | 759.8 | 4,043 / 8,995 / 13,253 | 70.5 (53,232 fast 503 `SERVER_BUSY`, 0 timeouts, 0 non-503 5xx) | 9.9 / 62.7 | 30 |
| p10000 | 10,000 | 1 | 749.6 | 30,461 / 37,825 / 39,461 | 73.3 (25,550 network/timeouts) | 4.8 / 26.3 | 30 |
| DB restart under load | 100 | 1 | 94.6 | 29 / 132 / 2,437 | 0 | 5.7 / – | 60 |

Interpretation (honest limits):
- Up to 300 VUs latency is low; 500+ VUs saturate PostgreSQL CPU on this laptop (the generator, API and DB all share it). The bottleneck at every failing point was the database CPU, then queueing in the API.
- Beyond ~1,000 VUs one instance cannot serve the offered load: without the guard, clients time out (p5000: 7 %, p10000: 73 %, and in the p10000 run the generator itself is a limiting factor). With the guard, the API rejects excess requests in milliseconds instead of letting them queue to timeout; this protects latency of admitted requests but **does not add capacity**.
- Two instances on one laptop did **not** improve throughput (shared CPU/DB); this run proves only that two instances run correctly side by side (duplicate-alert defect found and fixed), not scale-out gains.
- The database restart run completed with 0 errors and a one-off p99 of 2.4 s; the API reconnected automatically (execution strategy retries).
- **No statement is made about 10 hospitals × 1,000 concurrent users on production hardware.** To validate that plan, repeat these scripts with the generator on a separate machine and the real DB tier.

### How to run
1. Start the private PostgreSQL and create an empty scratch database (never an existing one).
2. Migrate it with the app: set `HMS_MIGRATIONS_CONNECTION` to the scratch DB and run `dotnet run --project HMS.API -- migrate`.
3. `scripts/load/start-api.ps1` (published build, scratch DB), `node scripts/load/setup.mjs` (creates hospitals/users/data and a fixture), `node scripts/load/run.mjs --vus N --label name` (writes `docs/load-results/<label>.json`), `scripts/load/sampler.ps1` samples CPU/RAM.

## 9. Observability
- `X-Correlation-Id`: accepted only if 8–64 chars of `[A-Za-z0-9._-]` (prevents log forging), else a 32-hex id is generated; echoed on every response, added to the log scope. **Tested** (5 cases incl. forged-line input).
- Connection `Application Name=hms-api` for `pg_stat_activity` attribution; no secrets logged.
- Health: `/health/live` exempt from the overload limiter (**Tested**).
- Metrics: built-in .NET runtime counters (`dotnet-counters monitor`) are available; no metrics backend (Prometheus/OTel exporter) was added. **Not done / recommended** once hosting is chosen.

## 10. Multi-instance and failure behaviour
- Defect found: two instances both ran the subscription-expiry check and produced duplicate alerts. Fixed with `pg_try_advisory_xact_lock` in a transaction; `SubscriptionExpiryConcurrencyTests` fails when the lock is removed (mutation-proven).
- Rate limiter, memory caches: per instance (acceptable; no shared-state correctness dependency found).
- Load-balancer failover, rolling restart, SignalR scale-out (unused): **Not verified**.

## 11. Configuration added
| Key | Default | Purpose |
|---|---|---|
| `Analytics:TimeZone` | `Asia/Kolkata` | Day boundaries for analytics (fixed-offset zones only) |
| `Database:MaxPoolSize` | Npgsql default (100) | Per-instance pool cap |
| `Overload:MaxConcurrentRequests` | `0` (guard **off**) | Max simultaneous requests per instance; set > 0 to enable shedding |
| `Overload:QueueLimit` | equals the concurrency limit | Requests allowed to wait before a 503 |

## 12. Security and tenant isolation
No permission or filter was weakened for performance. Analytics respects per-section permissions; unauthenticated/forged correlation ids cannot reach logs unvalidated.

## 13. Code quality
New shared UI (charts, state block, page header) replaces ad-hoc markup in the new page only; other pages were not migrated (**open item**).

## 14. Test results
- Backend, full suite, sequential, first run after all changes: **185 tests: 178 passed, 7 failed.** All 7 were in `PlatformPermissionMigrationTests`, caused by tests that assumed the two permission migrations were the **last** migrations (my new `LiveRowCountIndexes` migration follows them). Fix: the tests now assert that the two migrations are adjacent, in order, and directly after the previous migration (`Pair()` helper); no assertion was removed or loosened (the order and adjacency checks are retained, and the real migrator still has to apply everything). Re-run of that class: **14/14 passed** (this also proves the new CONCURRENTLY-index migration applies through the real migrator).
- Full-suite re-run after the fix, sequential: **185 passed, 0 failed, 0 skipped (5 m 29 s).**
- Line endings: three tracked files (`PatientsController.cs`, `app.routes.ts`, `hospital-logo.ts`) had been left with CRLF while the repository stores LF, inflating their diffs; restored to LF (diff now 12 insertions / 5 deletions across the three). Builds re-run afterwards: backend 0 errors, frontend production build succeeded.
- Frontend: `ng test` 9/9 passed; `ng build` (production) succeeded.

## 15. Not done / not verified
Hosting-environment verification of anything; load balancer failover; PgBouncer; INP/Lighthouse/real devices; metrics exporter; CancellationToken sweep beyond patients; legacy patient pickers/pagination; admissions & payments index evidence; vacuum tuning; tuned-PostgreSQL run (shared_buffers etc.); migration of other pages to the shared UI components.

## 16. Risks
- New migration uses `CREATE INDEX CONCURRENTLY`; it cannot run inside a transaction and must be applied by the app migrator (done in tests), taking longer on large tables but without blocking writes.
- Overload guard returns 503 to clients past the limit; the UI should treat `SERVER_BUSY` + `Retry-After` as retryable (current UI shows a generic error).

## 17. Recommended next steps
1. Repeat load tests on separate hardware with generator, API and DB split; record capacity per instance.
2. Add a metrics exporter and dashboards once hosting is decided.
3. Frontend pagination stage for legacy pickers.
4. Apply the migration in staging (not production first) and re-check plans with `scripts/db-audit/audit.sql`.
5. Await your explicit instruction before any Git operation or deployment.
