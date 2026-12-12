# Notifications (Stage 1 + Stage 2): activation and operational-readiness assessment

Scope: assessment only. The compaction worker was **not enabled anywhere** (default `Enabled=false`), no production data was touched, nothing pushed or deployed. Commit `d407775` is unchanged; this work is a separate commit.

**Verdict (updated after the scoped-staff investigation):** the scoped-user regression (F1) is **fixed and re-measured**, and the worker rotation bug (F0) is fixed and verified. F2 (no skip rule, measured) and F3 (run-summary logging) are resolved. What remains before activation are operational items (F4 single-instance rule, backups, staged rollout), not correctness problems. The worker stays **disabled by default** and has not been enabled anywhere.

## 0. Findings (most important first)

| # | Finding | Status |
|---|---|---|
| F0 | **Worker starvation bug** (in `d407775`): the user-selection ordering `OrderBy(x => x.Last.HasValue)` was translated by EF Core to `ORDER BY (SELECT TRUE ... LIMIT 1)`, which is NULL for never-compacted users and sorts LAST in PostgreSQL. The same first batch of users (those with a state row) was reprocessed every cycle and the other users were never reached (seen: 50 of 480 users, 826 cycles). Unit tests missed it because they call the compactor directly, not the worker. | **Fixed** (`OrderBy(Last == null ? 0 : 1)`), test added that fails on the old ordering (mutation-checked). Users of inactive/deleted hospitals are also excluded and a `Skipped` visit is recorded so unusable users cannot pin the front of the rotation. |
| F1 | **Scoped (non-administrator) users got no poll benefit and were slower after compaction.** Cause: users who see only some menu keys hold per-key marks, and the predicate kept a term `MenuKey <> ALL(keys) OR ...` that is always false for rows already limited to the user's scope but stops PostgreSQL using the (HospitalId, CreatedXid / CreatedAtUtc) indexes (it chose to read the user's whole read-row index instead). Same user, same mark: 11,397 buffers with the term vs 128 without. | **Fixed**: `NotificationsService.Effective` treats a group of per-key marks that contains every key the user can see as a `*` mark inside that scope (applied to the bell, Mark all and the compactor). Visibility is unchanged because the scope filter still applies to every query; mutation-checked (a wrong subset test fails 4 tests) and covered by the randomized role-change equivalence tests. See section 6a. |
| F2 | **Exception lookups cost about 5-7 buffers (about 0.005-0.02 ms) per exception row** (3,000 exceptions: 14.9 ms / 21k buffers, same time as the 16.6 ms scan it replaces at 40k notifications per hospital). Compaction therefore gives a clear win only when the history avoided is much larger than the user's exceptions (it is at 1M: 34k buffers to 359). Only slower (about 1 ms) on histories of about 5,000 with 500+ unread (section 6b). | **Decided: no skip rule** (measured, section 6b). The existing per-user limit (`MaxExceptionsPerUser`) is the only guard. |
| F3 | No per-run summary logging or metrics; failures are visible only as warnings. | **Fixed:** one structured summary line per run (section 4). |
| F4 | Two instances select the same batch and then serialise on the per-user locks: safe, but no parallel speed-up and duplicated reads. | Open (section 3). |

## 1. Safe configuration and activation
Keys (re-read every cycle, so they can be changed without restart; `Enabled` is the kill switch):
`Notifications:Compaction:Enabled` (default **false**), `IntervalMinutes` (5, 1-1440), `MaxUsersPerRun` (50, 1-5000), `MaxExceptionsPerUser` (5000, 0 = do nothing, 0-1,000,000). Startup delay 2 minutes. Defaults are unit-tested (`Enabled` false, limit 5000).
Recommended activation order: (1) deploy Stage 1 + Stage 2 code and migrations with `Enabled=false`; (2) watch Stage 1 in production for a few days; (3) enable on ONE low-traffic hospital database/instance first (there is no per-hospital switch today, see limitations) with `MaxUsersPerRun=10`; (4) watch section 4 queries; (5) widen.
Disable instantly: set `Enabled=false` (takes effect at the next cycle). Existing marks and exceptions keep working with the Stage 2 code.

## 2. Scheduling, batch size, database load
- One user at a time, one transaction per user, one connection; no parallelism inside a run. The first compaction of a heavy 1M-history user costs about 5 s and 3M buffers (read-mostly; 20-600 kB WAL); a repeat run costs 4-5 ms and writes nothing.
- Production-like load test (below): first full rotation of 480 users in **85 s** with two instances; per cycle of 50 users median 7.1 s, worst 15.6 s; WAL for the whole first rotation 150 MB (228k exceptions + marks); exceptions table 43 MB (about 190 bytes per row here).
- Rotation time for N users is about `ceil(N / MaxUsersPerRun) x (IntervalMinutes + run time)`: 5,000 users at 50 per 5 minutes = 100 intervals = about 8.5 hours per full rotation (later rotations are cheap NothingToDo runs, but still one visit per user per rotation). Raise `MaxUsersPerRun`, not the frequency, if rotation is too slow; keep run time well under the interval.
- No statement timeout or pacing is configured in the worker; a pathological user could hold a transaction for seconds. Recommended: a per-statement timeout on the worker's connection (not yet implemented).

## 3. Multi-instance execution and coordination
- Correctness with several instances is **safe by construction and tested**: the per-user advisory lock serialises compaction and Mark all for one user; exceptions use `ON CONFLICT DO NOTHING`; marks only move forward (`GREATEST`); runs are idempotent. In the load test two instances ran 20 cycles together with 0 errors and the final counts of 228 users matched an independent SQL oracle exactly.
- It is **not efficient**: there is no leader election or claim. Both instances pick the same oldest-first batch and queue on the same user locks, so a second instance adds load but no throughput (F4). Recommended (not yet built): a non-blocking global lock per run (`pg_try_advisory_lock`) so only one instance works at a time, or `FOR UPDATE SKIP LOCKED` claims on the state table. Until then, enable `Enabled=true` on **one** instance only (an environment setting), which is simple and safe.
- Different users never block each other; Mark all by one user waits only for that user's own compaction (milliseconds; measured Mark all p50 53 ms during compaction vs 44 ms baseline).

## 4. Monitoring, logging, retry, failure recovery
- Retry: every per-user compaction runs in an EF execution strategy (`EnableRetryOnFailure`, 3 tries, up to 5 s), as a single transaction: all or nothing. A failing user is logged (warning) and the run continues with the others; a failing run is logged and retried next interval. Nothing is half-applied.
- **Run summary (F3, implemented):** every run writes exactly one structured line (Information; Warning if any user failed):
  `Notification compaction run completed: started, completed, durationMs, examined, compacted, alreadyCompacted, overLimit, skipped, failed, exceptionRowsInserted, exceptionRowsRemoved, batchSize, exceptionLimit, failureTypes`.
  Per-user failure logs are capped at 3 per run (user id + exception only; the rest are only counted in `failed`/`failureTypes`). An aborted run logs one error with the error type and duration. WAL volume is deliberately not logged: PostgreSQL's WAL counter is global to the cluster, so a per-run figure would be wrong under load. Measure WAL from `pg_stat_wal` / replication metrics.
  Alert on: `failed > 0`, `examined = 0` repeatedly while users exist, `overLimit` growth, `durationMs` approaching the interval.
- **Pilot option:** `Notifications:Compaction:HospitalIds` (list of hospital ids; empty = all hospitals) restricts the worker to named hospitals for a controlled first activation. It only narrows selection; scope, tenant filters and the SQL are unchanged.
- **Known operational risk, long-running transactions:** compaction only covers notifications older than the oldest running transaction in the cluster (same rule as Stage 1). A transaction left open for minutes (a large seed, a stuck report, `idle in transaction`) makes users report `AlreadyCompacted`/uncovered for that time. Correctness is unaffected (read state is identical, polls are just not accelerated). Observed in testing: a 20-minute seed made compaction tests report no work until it committed. Alert on `idle in transaction` > 5 min and on `pg_stat_activity.xact_start` age.
- Also usable without logs, the state table (one row per user, updated every visit):
```sql
-- outcome mix and exception totals
SELECT "LastOutcome", count(*), sum("ExceptionCount") FROM "NotificationCompactionStates" GROUP BY 1;
-- lag: how long since the least recently visited user (alert if > ~2x expected rotation time)
SELECT now() - min("LastRunUtc") AS oldest_visit, count(*) AS users_visited FROM "NotificationCompactionStates";
-- users never visited
SELECT count(*) FROM "Users" u WHERE u."IsActive" AND NOT u."IsDeleted" AND NOT u."IsPlatformAdmin" AND u."HospitalId" IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM "NotificationCompactionStates" s WHERE s."UserId" = u."Id");
-- size
SELECT pg_size_pretty(pg_total_relation_size('"NotificationUnreadExceptions"')), (SELECT count(*) FROM "NotificationUnreadExceptions");
```
- Alerts to set: no state row updated for > 2 intervals while Enabled; `Skipped`/`NoScope` growth; warning rate of "Notification compaction failed"; exceptions table growth; replication lag (compaction WAL bursts, 150 MB for 480 users on first rotation: size replicas/WAL archiving for the first rotation).
- Recovery: a failed run needs no cleanup. To recover a user, see the single-user procedure in `NOTIFICATIONS_READ_WATERMARK_STAGE2_RESULTS.md` (delete the user's exceptions and compaction-only marks, restore `ReadUpTo* = Pressed*`). No notification data is ever deleted.
- Logging hygiene: log lines contain no patient or notification text; user ids only in exception detail; keep it that way when adding the summary line.

## 5. Backup, restore, rollback sequencing
- Before each migration take a full backup (or confirm PITR). Stage 1 migration adds a column with a constant default (no rewrite) and builds an index CONCURRENTLY; Stage 2 adds small tables and two nullable columns.
- Sequence to ACTIVATE: backup -> Stage 1 migration -> Stage 1+2 code (`Enabled=false`) -> Stage 2 migration -> observe -> enable worker.
- Sequence to ROLL BACK (reverse): set `Enabled=false` -> migrate down to `20261206160000` (marks restored to each user's last press, compaction-only marks removed, exceptions dropped; every user's unread equals Stage 1's, tested; except after a logical restore without a re-base, where it is NOT true: 99 users, +67,408 unread in the rehearsal) -> deploy Stage 1 code -> (only if abandoning Stage 1) migrate down to `20261206150000` (documented one-time badge jump for users who pressed Mark all).
  Never roll the CODE back to Stage 1 before the Stage 2 `Down`: Stage 1 code ignores exceptions and would show covered-but-unread notifications as read.
- **Restore: a logical restore (pg_dump/pg_restore) into a new cluster WITHOUT a re-base is UNSAFE. Do not rely on it.** (Measured, see `NOTIFICATIONS_RESTORE_REBASE_FINDINGS.md`.) `CreatedXid`/`ReadUpToXid`/`PressedXid` are restored as plain numbers, but the new cluster's transaction counter restarts low. Restored notifications stay correctly covered (counts and lists are exact immediately after the restore), but the commit-order guard is defeated for every user who already has a mark: a notification written by a transaction that is still open when the user presses Mark all, and commits afterwards, is silently treated as read (6 of 8 test cases lost; 0 of 8 on an un-restored copy). Mark all also writes a large permanent tail of read rows (22,223 extra rows for 2 presses) and compaction finds nothing to do (480 of 480 users `NothingToDo`). The exposure lasts until the new counter passes the highest restored mark xid. A physical restore or point-in-time recovery keeps the counter and is safe (rehearsed: base backup, restore and three PITR targets all reproduced the source fingerprints exactly). Before any logical restore, the transaction counter must be raised above every stored xid (`pg_resetwal --epoch` on a new empty cluster) or the stored values re-based (order-preserving compression); both were rehearsed on scratch clusters only and are NOT approved for production.

## 6. Over-limit users and long-running histories
- A user whose unread backlog does not fit in the exception headroom is left completely untouched (`OverLimit`): same query, same result, same cost as Stage 1 (A/B within noise: 509 vs 519 ms typical, 148 vs 158 ms never-read at 1M). Never-read and heavy-backlog users therefore do NOT benefit; they pay the history scan on each poll (150-500 ms at 1M).
- Long histories: cost after compaction is proportional to what arrived since the last visit (+1,000: 4.6 ms; +10,000: 26 ms at 1M) plus ~0.02 ms per exception (F2). Frequent runs keep that small; each visit moves the mark.
- No retention: nothing is deleted. Deactivated users keep their (bounded, <= limit) exception rows; they are not purged (small; add a clean-up job if wanted).
- Load-test mix: see section 6a (final run).

## 6a. Scoped-user investigation: plans, buffers, final load-test run
Execution plans (auto_explain, warm, load database, 40k notifications per hospital, compaction limit 5000). Poll = uncovered query + exception query:

| User (module scope, class) | Before compaction | After, previous predicate | After, corrected predicate |
|---|---|---|---|
| all-modules, heavy (1-1) | 79.6 ms / 11,427 buf | 1 ms / 169 buf | 0.6 ms / 358 buf |
| 2-modules, heavy (1-11) | 17.5 ms / 11,388 buf | 38 ms / 11,397 buf (uncovered query used the user's whole read index) | **0.3 ms / 358 buf** |
| 1-module, heavy (1-36) | 15.0 ms / 11,388 buf | not measured (same predicate shape) | **0.2 ms / 185 buf** |
| 2-modules, casual (1-17, about 3,000 exceptions) | 16.6 ms / 10,995 buf | 53+ ms / 12.5k buf | 14.9 ms / 21,041 buf (parity: cost is now the exceptions) |
| 1-module, casual (1-12) | 13.7 ms / 10,954 buf | not measured | 7.9 ms / 10,707 buf |
| all-modules, casual (1-2, over limit) | 27.5 ms / 11,421 buf | unchanged | unchanged (OverLimit, by design) |

Final production-like run (corrected worker ordering and predicate), poll latency p50 / p95 / p99 in ms, phase A (before compaction) -> phase C (after one full rotation, steady traffic):

| Scope, class | A p50 / p95 / p99 | C p50 / p95 / p99 |
|---|---|---|
| all-modules, heavy | 60.6 / 1673 / 1673 | **6.8 / 9.9 / 9.9** |
| all-modules, inactive-ish | 58.2 / 104 / 104 | **7.0 / 10.4 / 10.4** |
| all-modules, diligent | 60.8 / 74 / 74 | 23.0 / 44 / 44 |
| all-modules, casual (3-12k unread) | 56.6 / 75 / 75 | 53.8 / 60 / 60 |
| all-modules, never-read | 21.4 / 28 / 28 | 22.2 / 35 / 35 |
| 2-modules, heavy | 49.8 / 75 / 166 | **5.1 / 9.3 / 11.8** |
| 2-modules, inactive-ish | 50.7 / 72 / 86 | **4.9 / 8.7 / 9.2** |
| 2-modules, diligent | 52.1 / 64 / 111 | **8.0 / 12.5 / 13.8** |
| 2-modules, casual (about 3,000 unread) | 44.1 / 65 / 80 | 49.1 / 76 / 105 (about +11% p50, exceptions cost; parity) |
| 2-modules, never-read | 18.0 / 32 / 55 | 18.5 / 28 / 51 |
| 1-module, heavy | 63.5 / 74 / 74 | **4.1 / 11.2 / 11.2** |
| 1-module, inactive-ish | 53.3 / 99 / 99 | **3.5 / 6.7 / 7.7** |
| 1-module, diligent | 41.2 / 1675 / 1675 | **7.1 / 11.8 / 11.8** |
| 1-module, casual | 53.9 / 116 / 116 | **38.1 / 56 / 56** |
| 1-module, never-read | 16.0 / 41 / 41 | 18.2 / 26 / 26 |

(The 1.6-1.7 s p95/p99 values in phase A are first-touch/cold-cache effects of the freshly built database; phase C is warm.) Phase B (worker x2 plus traffic): polls p50 25-71 ms with p99 up to 270 ms (the worker and clients share one developer machine); creating notifications p50 about 1 ms, Mark all p50 4.2 ms / p95 16.8 ms; 0 errors in all three phases.
Database resource use (pg_stat_database deltas): A 135k buffer hits/s + 57k disk reads/s over 47 s; B (worker running) 350k hits/s + 124k reads/s over 80 s; C 78k hits/s + 22k reads/s (about 42% fewer buffer hits and 62% fewer disk reads per second than baseline for the same request mix). Worker: 480 users in one rotation in 80 s, 20 cycles (10 per instance), median cycle 6.2 s, worst 15.2 s, WAL 116 MB, exceptions table 39 MB; outcomes Advanced 20 / NothingToDo 357 (212,405 exceptions) / OverLimit 103 (never-read and large casual backlogs): all 480 users visited (fair rotation, also covered by a unit test).
Exactness at the end of the run, against an independent SQL oracle: **228 users, each checked for unread count, the bell list (take 30, with per-item Read flag) and the unread-only list: 0 mismatches**, across all categories (all-modules 24, 2-modules 168 and 1-module 36 users; every behaviour class), after concurrent creation, single reads, Mark all and two worker instances.

## 6b. Exception lookup cost and the optional skip rule (measured)
Scratch database, PostgreSQL 16, one user per cell (unread N of the history), median of 7 polls, limit 5000, nothing else running. `before` = uncompacted poll, `after` = poll after one compaction. Buffers come from auto_explain (shared hit+read, both statements of one poll).

| history | unread N | before ms / buffers | after ms / buffers | compaction ms |
|---|---|---|---|---|
| 1,000 | 50 | 2.8 / 966 | 2.8 / 406 | 147 |
| 5,000 | 50 | 5.3 / 4,818 | 3.1 / 406 | 81 |
| 5,000 | 500 | 6.2 / 4,401 | 6.8 / 4,014 | 123 |
| 5,000 | 1,000 | 6.7 / 3,953 | 7.8 / 4,133 | 201 |
| 100,000 | 50 | 248 / 43,064 | 2.6 / 406 | 978 |
| 100,000 | 500 | 247 / 43,058 | 4.6 / 4,015 | 994 |
| 100,000 | 1,000 | 243 / 43,010 | 7.4 / 8,025 | 1,044 |
| 100,000 | 2,500 | 224 / 42,771 | 13.9 / 12,357 | 1,077 |
| 100,000 | 5,000 | 228 / 42,484 | 23.6 / 23,043 | 1,132 |
| 1,000,000 | 50 | 602 / 70,147 | 2.2 / 406 | 8,861 |
| 1,000,000 | 500 | 708 / 70,145 | 5.3 / 4,014 | 8,515 |
| 1,000,000 | 1,000 | 850 / 70,146 | 7.4 / 8,025 | 8,890 |
| 1,000,000 | 2,500 | 633 / 70,144 | 13.8 / 20,055 | 8,605 |
| 1,000,000 | 5,000 | 602 / 70,140 | 23.7 / 40,105 | 8,664 |

(Timings from the timing run; buffers from a separate instrumented run. Instrumented timings are higher and are not used.)
- Cost per exception row is about 7-8 buffers (about 0.004 ms). A compacted poll costs a base of 406 buffers plus that per exception.
- The only cells where the poll got slower are 5,000-notification histories with 500 or more unread: +0.6 to +1.1 ms on a 6-8 ms poll (ratio 1.09-1.16). At 1,000 notifications the poll is unchanged. From 100,000 notifications up, compaction wins by 10x-400x at every N up to the limit.
- **Skip-rule decision: not implemented.** The worst case is about 1 ms on small histories and cannot justify a new rule, new configuration and extra boundary tests; the break-even is roughly "exceptions about equal to history/10 on histories under about 5,000", where both polls are already single-digit milliseconds. Over-limit users are already left untouched by the all-or-nothing rule. If a threshold is ever wanted, the data support: skip when visible history < 5,000 and unread > history/10. No read semantics are involved either way.
- Compaction itself is the expensive part for large heavy users (first run ~9 s for a 1M history, in one transaction under the user lock); it happens once per user and subsequent runs are cheap, so keep `MaxUsersPerRun` small during the first rotation.

## 7. Production-like load test (what was run)
`HMS.Tests/NotificationLoadTests.cs` + `scripts/perf/seed-notification-load.sql` (manual, env-gated: `HMS_LOAD_DB`, `HMS_LOAD_NOTIF=1`). 8 hospitals, 480 users (48 administrators; 432 staff of which 72 have a one-module role and 360 a two-module role; five behaviour classes each), 320,000 notifications, 4.65M read rows (632 MB). Simulated clients at the real rate: 16 polls/s (480 users, one per 30 s; 20% open the bell), 5 new notifications/s, 2 single-read operations/s, 1 Mark all/s by a reserved set of "presser" users. Phases: A baseline 45 s, B real worker x 2 instances until one full rotation, C steady 45 s, then an exactness check.
Results: 0 errors in every phase; creation p50 1.1-2 ms (unaffected); Mark all p50 44 / 53 / 42 ms (A / B / C); single reads p50 3.7 ms; **228 users compared to an independent SQL count of visible notifications without a read row: 0 mismatches**, under concurrent creation, reading, Mark all and two compaction instances. Limits of this test: one 100k-class database on a developer machine, not production hardware; per-hospital history (40k) is far below the 1M case where compaction clearly wins; 5 s of per-user spikes (1.6-2.6 s p99 in phase A) are first-touch/cold-cache effects of the freshly built database.

## 8. Remaining limitations
- F4 above (F1-F3 resolved). Long-running transactions delay compaction (section 4).
- Transaction-id wraparound behaviour is by design (64-bit `txid_*`) but untested; logical restore needs a re-base procedure (section 5).
- No per-hospital or per-user switch for compaction; no admin screen; no purge of exceptions of deactivated users.
- Users above the limit gain nothing; a per-user unread counter would be a different design (not started).
- Everything was measured on a developer machine with PostgreSQL 16 portable build; production hardware, connection pooling and replica behaviour are unmeasured.

## 9. Production activation checklist (do not tick without approval)
- [x] F0 (rotation) and F1 (scoped predicate) fixed, re-measured, full suite green.
- [x] F2 policy decided (no skip rule, section 6b); F3 run-summary log implemented and tested. Full suite 98/98.
- [ ] Decide single-instance enablement (F4) or implement the run lock.
- [ ] Full backup / PITR confirmed; restore tested on a scratch cluster; logical-restore re-base procedure decided.
- [ ] Apply Stage 1 migration in a maintenance-free window (index is CONCURRENTLY); deploy code with `Compaction:Enabled=false`; verify Mark all and bell on one hospital.
- [ ] Apply Stage 2 migration; verify schema and that nothing changed for users (unread counts identical before/after on sampled users).
- [ ] Dashboards/alerts from section 4 in place; WAL/replica headroom checked for the first rotation.
- [ ] Enable on one instance, `MaxUsersPerRun=10`, limit 5000; watch outcome mix, lag, warnings, API p95 for 24 h.
- [ ] Widen `MaxUsersPerRun` stepwise; re-check API p95 and WAL each step.
- [x] Rollback rehearsal on scratch copies of restored data (Option D, Option A, physical, PITR; interrupted and retried): exact, see `NOTIFICATIONS_RESTORE_REBASE_FINDINGS.md` section 6. [ ] Still open: the same rehearsal on a production-sized copy, and never after a logical restore without a re-base.
