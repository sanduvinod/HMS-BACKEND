# Notifications Stage 2 (compaction + unread exceptions): results, rollback, risks

Local only, nothing pushed or deployed, no production data touched. Scratch PostgreSQL 16 (`hms_perf_notif`): hospital M = 100k, L = 1M notifications, readers heavy (read all but newest 50), typical (90% read at random), never-read, scattered (50 random unread). Timings are medians of 5-7 runs through the real service (noisy shared machine: differences under ~25% between identical code paths are noise). Buffers/DB time come from `auto_explain` (analyze, buffers) over the same scenarios.

## What was built
- Migration `20261206170000_NotificationCompaction` (additive): `NotificationUnreadExceptions(UserId, NotificationId, HospitalId)`, `NotificationCompactionStates`, `NotificationReadMarks.PressedXid/PressedUtc` (existing marks backfilled as presses).
- Read rule: read = read row OR (covered by a mark AND no exception row). Unread count = uncovered unread + exception notifications without a read row (the exception query is driven from the user's exception rows; skipped when the user has no marks).
- `NotificationCompactor` (one statement per user under the same per-user advisory lock as Mark all), `NotificationCompactionWorker` (**off by default**).
- Config (`Notifications:Compaction:*`): `Enabled` (false), `MaxExceptionsPerUser` (5000; 0 = do nothing), `IntervalMinutes` (5), `MaxUsersPerRun` (50).
- Limit rule: all or nothing. If the unread notifications an advance would pass over exceed the remaining headroom, nothing changes (`OverLimit`). **No unread notification is ever marked read, dropped from a count or hidden because of the limit**; such users keep Stage 1 behaviour.
- Mark all inside a transaction with the user lock: counts and clears the user's exceptions, sets the mark and `Pressed*`. Individual Mark read inserts the read row and deletes the exception row. No Notification or NotificationReads row is ever deleted or written by compaction.

## Verification (all passing; whole notification suite 29/29)
- Randomized equivalence against the original row-per-notification implementation, including random compactions (limits 0/1/2/5/1000, repeated runs), single reads, open transactions, role changes: 30 scenarios x 32 steps with Mark all, plus 40 scenarios x 32 steps for a user who **never presses Mark all**; asserts compaction really advanced, hit the over-limit path and created exceptions.
- Limit behaviour (limits 1, 5, 29, 30, 31, 5000 against 30 unread), limit 0, idempotence (repeat run changes nothing, mark row not rewritten), arrivals after compaction, Mark all count with exceptions, role gaining/losing screens, two-hospital and two-user isolation.
- Concurrency: compaction x creation x single reads x two other compactions at once (final unread set equals created minus read exactly); compaction racing Mark all over 8 rounds.
- Migration: apply over existing Stage 1 marks (backfill), compaction, rollback (marks restored to presses, compaction-only marks removed, Notifications/NotificationReads counts unchanged, Stage 1 rule gives identical unread), re-apply.
- Mutation checks: ignoring the headroom, and ignoring exceptions in the count, each made the suite fail.

## Measurements (final code; timing pass, then auto_explain pass)
Poll = unread count. "Before" = Stage 1 code with no mark (what a user who never pressed Mark all has).

| Hospital / user | Poll before | Poll after compaction (limit 5000) | Buffers before -> after | First compaction run (background) |
|---|---|---|---|---|
| L 1M heavy | 721 ms (951 ms DB) | 2.2 ms | 34,162 -> 359 | 5.0 s, 3.0M buffers, 19 kB WAL |
| L 1M scattered (50 unread) | 634 ms | 2.4 ms | 34,181 -> 359 | 4.8 s, 18 kB WAL |
| M 100k heavy | 191 ms | 2.7 ms | 13,107 -> 359 | 0.5 s |
| M 100k scattered | 181 ms | 2.3 ms | 13,093 -> 359 | 0.5 s |
| L 1M typical (100k unread) | 416 ms | unchanged (OverLimit) | 33,067 -> 33,062 | 0.4 s, no writes |
| L 1M never-read (1M unread) | 146 ms | unchanged (OverLimit) | 23,340 | 8 ms, no writes |
| M 100k typical / never-read | 149 / 152 ms | unchanged (OverLimit) | no change | no writes |

- **Over-limit A/B (interleaved, 6 rounds x 5 polls per side, 1M hospital):** typical (100k unread) poll 509 ms before vs 519 ms after an OverLimit run (+2%), bell list 544 vs 521 ms (-4%); never-read (1M unread) poll 148 vs 158 ms (+7%), bell list 155 vs 150 ms (-3%). All within run-to-run noise (p10 values 430-467 / 414-416 ms overlap): the 20-45% slowdown seen with the earlier partial-advance design is gone, as expected since an over-limit user now has no mark and no exception rows (same query as Stage 1).
- Repeat run of compaction when nothing changed: 4-5 ms, 0 WAL. Bell list (take 30) after compaction: 2.6-4.1 ms for compacted users.
- After compaction, new arrivals (L 1M, heavy): +1,000 new -> 4.6 ms; +10,000 -> 26 ms (33.5k buffers; it grows with the uncovered tail until the next compaction run, as in Stage 1).
- Typical/never-read readings that differ between runs (e.g. 396-521 ms) are the same code path (no mark, no exception query) and show the machine's noise.
- Storage: exception row ~ 31 bytes of table + ~ 21 of index (measured 371 bytes per row at 10,100 rows incl. index fill; ~2.5 MB per 5,000 rows). At the 5,000-row cap one user costs at most ~2.5 MB; a hospital with 100 such users ~ 250 MB worst case, but only users with fewer unread than the cap ever get rows, and rows are removed by Mark all / single reads. Marks table 24 kB. Notifications/NotificationReads unchanged in size by compaction.
- Write overhead: compaction WAL is proportional to exceptions inserted (measured about 2.0 MB for 5,000 exceptions and 18-37 kB for 50); repeat runs write nothing.
- Mark all with a mark present is 70-90 ms (Stage 1); the 0.9-1.2 s figures above are first presses with no earlier mark (full history scan), as in Stage 1.

## Rollback and recovery
1. **Switch off without touching data:** set `Notifications:Compaction:Enabled=false` (default). Existing marks and exceptions keep working with the Stage 2 code; nothing else changes.
2. **Roll the code back to Stage 1 but keep the schema:** not supported: Stage 1 code ignores exceptions, so notifications compaction covered but the user never read would appear read. Do step 3 first.
3. **Roll back the schema:** `dotnet ef database update 20261206160000_NotificationReadWatermark` (the migration's `Down`). It restores every mark to the user's last press, deletes compaction-only marks, then drops exceptions, state and the Pressed columns. Result: each user's unread is exactly what Stage 1 shows (verified in the migration test; Notifications and NotificationReads untouched). Then deploy Stage 1 code. Step D rehearsed this on restored copies (Option D, Option A, physical, PITR: exact; interrupted and retried: exact). It is NOT safe after a logical restore without a re-base (99 users, +67,408 unread in the rehearsal): see `NOTIFICATIONS_RESTORE_REBASE_FINDINGS.md` section 6.
4. **Roll back to the original code (pre-Stage 1):** `Down` of Stage 1 as documented before (one-time badge jump for users who had pressed Mark all, no data loss).
5. **Recover a single user:** delete their rows in `NotificationUnreadExceptions` and their marks in `NotificationReadMarks` only if compaction-created (`PressedXid IS NULL`); for a user with a press set `ReadUpTo* = Pressed*`. That equals the `Down` for one user. Compaction can then re-run safely (idempotent, all-or-nothing, retry-safe).
6. A failed compaction run is one transaction: nothing is half-applied; the worker logs and continues with the next user.

## Remaining risks
- **Users with more unread than the limit get no benefit** (typical readers at 1M: 100k unread; never-read users). They stay at Stage 1 cost (~150-500 ms at 1M). Raising the limit raises storage and WAL (~2 MB per 5,000) and still cannot help users with six-figure unread counts; a different structure (per-user unread counter table) would be needed for them. Not started.
- First compaction of a heavy user at 1M scans history (5 s, 3M buffers) in the background; spread by `MaxUsersPerRun`. Not tested with many hundreds of such users at once.
- Compaction is off by default; nothing here has been exercised against production-like multi-instance load. Transaction-id wraparound still untested (64-bit txid design only), as in Stage 1.
- Rolling back application code without `Down` (step 2) would show compacted-over unread notifications as read.
- Poll cost for a compacted user grows with arrivals until the next run (26 ms at +10k).
