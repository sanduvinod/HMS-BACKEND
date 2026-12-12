# Notifications watermark: backup, restore and re-base findings (scratch rehearsals)

Status: **findings only. No production re-base strategy is approved.** Everything below was run on disposable PostgreSQL 16.13 clusters (Windows portable build, UTF8/C locale) built from one unmodified `pg_dump -Fc` of a scratch source database. Nothing touched production data, committed code or the dev database.

Source database: 8 hospitals, 480 users, 320,814 notifications, 4,650,568 read rows, 953 marks, 213,283 exception rows (after the real compaction worker ran under load). Source counter about 218,640; highest stored xid (`CreatedXid`, `ReadUpToXid`, `PressedXid`) 218,634.

## 1. The defect: a logical restore without a re-base is unsafe
`CreatedXid`, `ReadUpToXid` and `PressedXid` are 64-bit transaction ids of the cluster that wrote them. `pg_dump`/`pg_restore` copies them as numbers but the new cluster's counter restarts low (730 after `initdb`, 1,292 after the restore).

| Check (fresh cluster, no re-base) | Result |
|---|---|
| Counts, bell list, unread list right after the restore | exact: 480 of 480 users identical to the source (application and independent SQL oracle) |
| Open transaction across Mark all, 8 users in 8 hospitals | **6 of 8 notifications silently treated as read** (0 of 8 on the control and on every other scenario) |
| Mark all tail (read rows written) | **+22,223 read rows for 2 presses** (0 elsewhere) |
| Compaction sweep over 480 users | 473 exception rows added instead of 5,598 (restored notifications are never eligible; with no earlier presses: 480 of 480 `NothingToDo`) |
| Press by a user with an existing mark | `PressedXid` becomes the new low id while `ReadUpToXid` keeps the old high id (`GREATEST`): the two disagree, so the application shows 0 unread while an xid-based oracle shows 30-1,487 for 5 users |

Cause: after the restore the old high mark xid makes the commit-order guard useless for every user who already has a mark, so a notification written by a transaction that is open when the user presses Mark all and commits afterwards is covered and lost. The time guard does not help (it only protects notifications created after the press). The exposure lasts until the new counter passes the highest restored mark xid (about 217,000 transactions here). Physical restore and PITR keep the counter and are not affected.

Implications: the earlier statements that "the time guard keeps a restore correct" (Stage 1 plan and results) were wrong, and a Stage 2 rollback (`ReadUpTo := Pressed`) on an un-rebased restored database would resurface notifications as unread (predicted here; **confirmed in Step D, section 6**).

## 2. Physical backup, restore and PITR (safe, rehearsed)
Source: a fresh cluster (counter above every stored xid, WAL archiving on).

| Scenario | Duration | Result |
|---|---|---|
| `pg_basebackup -X stream -c fast` | 9.1 s, 715 MB, 30 MB WAL during backup | `pg_verifybackup`: verified |
| Restore (copy + start) | 4.1 s + 1.9 s | counter continues (4,294,968,609), application and oracle fingerprints identical to the source, 0 mismatches |
| PITR to restore point `rp_before_traffic` | 4.1 s | identical to the pristine baseline |
| PITR to a timestamp between two stages | 33.6 s | identical to the fingerprint captured on the source at that moment (8 guard notifications, 957 marks) |
| PITR to the end of the archive (40 segments, about 640 MB) | 9.8 s | identical to the final source state (217,125 exception rows) |

Every restore passed the dynamic suite (open transaction across Mark all 0/8 lost, 0 tail rows, sweep identical to the control, `pg_amcheck --heapallindexed` clean, 0 tenant violations). A compaction sweep changes no read state: the oracle fingerprint before and after it is byte-identical.

Operational notes learned:
- A restored cluster inherits `archive_mode`/`archive_command`; set `archive_mode = off` in the restored copy or it writes into the source's archive.
- On Windows, `archive_command` / `restore_command` backslashes are consumed by `postgresql.conf` parsing (`\n` became a newline and the archiver "succeeded" while writing into the data directory). Use forward slashes for the destination and a small `.bat` for a source path; test with `pg_switch_wal()` and check `pg_stat_archiver` and the archive directory.
- A restore with a missing `restore_command` target stops with "recovery ended before configured recovery target was reached"; scripts must time out, not wait for connections forever.

## 3. Logical restore with a re-base (both rehearsed on scratch only)
**Option D, `pg_resetwal -e 1` on a new empty cluster before the restore.** `txid_current()` is `epoch << 32 | xid`; choose epoch E = floor(highest stored xid / 2^32) + 1 (here 1). Control data NextXID `0:730` became `1:730`, `oldestXID` unchanged (722, no clog files involved), counter 4,294,968,026 at start and 4,294,968,588 after the restore. Passed: static fingerprints identical to the source, amcheck clean (also after restart and after the workload), migrate "Schema is up to date", DDL and writes, open transaction across Mark all 0/8 lost, 0 tail rows, sweep 378/102/5,598 (same as the control), 0 tenant violations. Restore 55.1 s, 542 MB WAL, 676 MB. Needs filesystem access and `pg_resetwal` on a new empty cluster; likely unavailable on managed services. Not tested: crash during restore, a standby built from the cluster.

**Option A, order-preserving compression of the stored xids** (`scripts/restore/rebase-xids.sql`). `g(v)` = number of distinct mark xids <= v, applied to notification and mark xids; for every mark value x and notification xid c, `c < x <=> g(c) < g(x)`, so coverage is unchanged; precondition: largest new value (368 here) below the new counter (about 1,300). Triggers block Mark all and compaction writes in the database; originals are kept in side tables with digests. Passed: 0 of 320,814 rows differ from the expected mapping, 0 coverage pairs changed, fingerprints identical to the source, open transaction 0/8 lost, 0 tail rows, sweep identical, amcheck clean, interruptions (simulated failure, `pg_ctl stop -m immediate` crash, forced verification failure) all resumed to the same final digests as an uninterrupted run, `revert()` restored values identical to digests computed independently on the source. Cost on a fresh cluster: prepare 7.2 s, run 50.8 s (33 s in an earlier run), 292 MB WAL, 320,814 dead tuples until vacuum, database 676 MB to 742 MB, side tables 26 MB; counter-burn fallback about 129,000 xids/s. Needs the application offline for the re-base; works on any PostgreSQL including managed.

| | Option D | Option A |
|---|---|---|
| Stored data changed | none | all notification xids and mark xids (reversible) |
| Tool | `pg_resetwal` (last-resort tool, new empty cluster only) | plain SQL |
| Managed database | likely not available | works |
| Extra WAL / storage | none | about 290 MB and 26 MB side table per 320k rows, index bloat |
| Interruption | discard the empty cluster and redo | resumable, crash-tested |
| Maintenance | one rule (epoch) | bespoke script coupled to the schema |

## 4. Resource use of the rehearsal
Free disk fell from 33 GB to 17 GB for 8 clusters and about 20 databases (backup 715 MB, archive 640 MB, each restored cluster about 700 MB-1.4 GB).

## 5. Remaining limits and dependencies
- Production hosting decides whether Option D is possible.
- Measured at 320k notifications and 480 users; Option A verification and WAL scale with rows and marks.
- Stage 2 rollback and re-apply on restored data: rehearsed in Step D (section 6). Not rehearsed: interrupted restore recovery (Step E); standby built after an epoch change; restore under real production concurrency.
- Nothing here approves a production procedure. A production runbook needs the user's approval of one option, a rehearsal on a production-sized copy, and a written rollback.

## 6. Rollback rehearsal on restored data (Step D, scratch only)
Question: after a restore, compaction and Mark all, does rolling back (migration `Down` to Stage 1 and the real Stage 1 code, commit `0650fc7` built in a scratch checkout) and re-applying Stage 2 keep every user's unread count and list exact? Each dataset was a fresh template copy of a pristine restored database: 120 Mark-all presses, a compaction sweep, 32 new notifications, an open-transaction Mark-all test (8 users, 8 hospitals), a second sweep, then `Down` to `20261206160000_NotificationReadWatermark`, the Stage 1 application and oracle, the Stage 1 open-transaction test, `Up` again, Stage 2 application and oracle, a further sweep. Application and independent oracle were compared for all 480 users at every stage.

| Dataset | Rollback vs Stage 2 state (app and oracle) | Stage 1 open-transaction guard | Re-apply and re-compaction | App vs oracle | amcheck / tenant violations | Result |
|---|---|---|---|---|---|---|
| Logical restore + Option D | identical | 0 of 8 lost | identical | 0 of 480 differ | clean / 0 | passed |
| Logical restore + Option A | identical | 0 of 8 lost | identical | 0 of 480 differ | clean / 0 | passed |
| Physical restore | identical | 0 of 8 lost | identical | 0 of 480 differ | clean / 0 | passed |
| PITR (end of archive) | identical | 0 of 8 lost | identical | 0 of 480 differ | clean / 0 | passed |
| **Logical restore WITHOUT re-base** | **application differs for 99 of 480 users** (oracle identical) | **1 of 8 lost** (Stage 2 test: 6 of 8) | re-apply identical to the Stage 1 state | 99 of 480 differ before the rollback, 0 after | clean / 0 | **FAILED** |

On the four supported datasets the rollback never touched `Notifications` or `NotificationReads` (count and digests equal), the marks equalled the users' own presses exactly (digest of user, menu, hospital, press xid and time), and the compaction-only marks, exceptions and compaction states were gone; after `Up` the press columns were rebuilt and a new sweep changed nothing a user can see. Per-hospital notification counts were identical across all eight hospitals, and there were no cross-hospital mark or exception rows in any run.

### The un-rebased restore defect (data correctness, not performance)
- Cause: after a press, `ReadUpToXid` keeps the old high restored value (`GREATEST`) while `PressedXid` is the new low value. `Down` sets `ReadUpTo := Pressed`, which covers fewer notifications.
- Impact, measured: **99 users in all 8 hospitals** saw their unread count rise, **none fell**. Total unread **1,143,542 -> 1,210,950 (+67,408)**; per user +3 to +3,086; about 8,300-8,500 extra unread per hospital; each of the 99 users' lists changed too. The per-user list is kept in `hms-backend/.tools/stepD_unrebased_affected_users.tsv` (scratch evidence, not committed).
- The oracle result is identical before and after, and the application after the rollback equals it. Compaction had hidden these notifications correctly under a high mark; the rollback resurrects them. Before the rollback, the application and the xid-based oracle disagreed for the same 99 users because the oracle's premise (comparable xids) is broken on such a database.
- **A logical restore without a re-base is not a valid recovery path**, for the live guard (section 1) and for rollback (this section).

### Interrupted rollback (Option A and Option D datasets)
Method: a second session holds an exclusive lock on `NotificationUnreadExceptions` so `Down` (one transaction) stops at its last `DROP TABLE` after the large rewrite of the marks table; other sessions still read the old marks. Then the rollback was interrupted and the database compared with its pre-attempt baseline (all four notification-state tables with every column, notification and read digests, application and oracle fingerprints), `amcheck` run, the rollback retried, and `Up` re-applied.

| Test | After interruption | Retry and re-apply | Guard after recovery, tenant | Result |
|---|---|---|---|---|
| Option A dataset, migrator backend terminated (`pg_terminate_backend`) | state identical to before; amcheck clean; fingerprints identical | marks equal presses; Stage 1 identical to before; re-apply identical; 0 of 480 differ | 0 of 8 lost; 0 violations | passed |
| Option D dataset, cluster `pg_ctl stop -m immediate` (crash) | recovery clean, counter continuous in epoch 1; state identical; amcheck clean; fingerprints identical | same | 0 of 8 lost; 0 violations | passed |

Evidence kept: a first pair of interruption runs hit the client's 30 s command timeout (Option A) or crashed after the migrator had already gone (Option D); both also matched their baselines but are NOT counted as the controlled tests and were repeated with no command timeout. All their databases and logs are kept.

### Statements corrected by Step D
- `NOTIFICATIONS_READ_WATERMARK_STAGE2_DESIGN.md` (Rollback) and `NOTIFICATIONS_READ_WATERMARK_STAGE2_RESULTS.md` (Rollback and recovery, step 3): "every user's unread equals Stage 1's" holds for data written by one cluster (migration test), physical restore, PITR and a logical restore with Option D or Option A; it does NOT hold after a logical restore without a re-base.
- `NOTIFICATIONS_ACTIVATION_READINESS.md` section 5 and checklist: the rollback rehearsal is now done on scratch copies, not on a production-sized copy.

### Limits of this evidence
- Scratch scale only: 320,814 notifications, 480 users, 8 hospitals.
- Interruption tested at one point of `Down` (before its last drops; the migration is one transaction); not tested: interruption of the restore itself (Step E), a standby built after an epoch change, rollback of the deployed application binaries (Stage 1 code was run against the rolled-back database), real production concurrency.
- Production hosting is unresolved (decides whether Option D is possible). **Neither Option A nor Option D is declared production-ready, and no production re-base strategy is approved.**
