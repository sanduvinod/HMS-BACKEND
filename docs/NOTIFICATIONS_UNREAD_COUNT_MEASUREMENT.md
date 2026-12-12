# Notifications: unread-count cost (measured, no code change)

## The query
`GET /notifications/unread-count` (polled by every signed-in user, `notification-center.ts`) and every `GET /notifications` (bell open) run
`NotificationsService.Visible()` + `CountAsync(n => !NotificationReads.Any(r => r.NotificationId == n.Id && r.UserId == me))`, i.e.
```sql
SELECT count(*) FROM "Notifications" n WHERE n."HospitalId" = @hospital [AND n."MenuKey" = ANY(@menu keys the role opens)]
  AND NOT EXISTS (SELECT 1 FROM "NotificationReads" r WHERE r."NotificationId" = n."Id" AND r."UserId" = @me)
```
Business rules: a notification belongs to one hospital (or the platform when `HospitalId` is null); a hospital user sees the ones for screens their role opens
(everything with the "all modules" permission); it stays unread for each user until a `NotificationReads` row exists for that user. **There is no date window and no
retention job**, so the count covers the hospital's whole notification history. `Notifications` has no global query filter, the hospital condition comes only from `Visible()`.
Indexes today: `(HospitalId, CreatedAtUtc)`, `(EntityType, EntityId)`, `NotificationReads` PK `(NotificationId, UserId)` and `(UserId)`.

## Data and method
Scratch database (`scripts/perf/seed-notifications.sql`): hospitals of 1,000 / 5,000 / 100,000 / 1,000,000 notifications over 2 years, 8 menu keys; per hospital three readers:
**heavy** (read everything but the newest 50), **typical** (read 90%), **never** (read nothing). The 1M hospital has 1.1M read rows for the heavy reader, 1.1M for the typical one
(whole table 169 MB, reads 137 MB). Median of 7 service calls after a warm-up, same PC. Run with `HMS_PERF_NOTIF_DB=<connection> dotnet test --filter Measure_notifications`.

## Results (service call, ms)
| Hospital history | heavy reader | typical reader | never read | role with 2 modules (heavy) |
|---|---|---|---|---|
| 1,000 | 3.4 | 3.3 | 0.7 | |
| 5,000 | 60 | 67 | 2.6 | |
| 100,000 | 179 | 151 | 54 | 151 |
| 1,000,000 | 651 | 552 | 154 | 308 |
| 1,000,000, bell list (count + 30 items) | 682 | 530 | 144 | |

`EXPLAIN (ANALYZE, BUFFERS)` for the 1M heavy reader: **Parallel Seq Scan of the whole `Notifications` table** (`Rows Removed by Filter` 106k = other hospitals), Parallel Hash Anti Join
against 1.1M rows read through `IX_NotificationReads_UserId`; 32,500 buffers (about 254 MB) touched, of which 31,700 read from disk/OS, plus temp-file spill (9,000 pages each way). 753 ms.
Never-read reader: same seq scan, 21,700 buffers, 146 ms. `IX_Notifications_HospitalId_CreatedAtUtc` is **not used** for the count; `idx_scan` on it stays near zero.

## Findings
1. **Yes: every poll scans the user's entire hospital history**, and the work grows linearly with it: 3 ms (1k) -> 60 ms (5k) -> 179 ms (100k) -> 651 ms (1M).
2. The cost is highest for users who have read the most (the usual case), because each notification needs an anti-join probe/hash against that user's read rows.
3. At 1M history a poll costs roughly 0.3-0.7 s of database time using parallel workers. 500 signed-in users of that hospital polling every 30 s is about 17 polls/s, which would
   need several cores for this one query alone. This is an estimate from the measurements above, not a load test.
4. Tenant isolation holds: the hospital condition is in the SQL and results are per hospital (hospital B, 1,000 rows, returned 1,000 for a reader id that has no reads, unaffected by the other
   hospitals' 1.1M rows; the cost for B is 0.7-3.4 ms).
5. The cost is a product of unbounded history, not of a missing index.

## Options evaluated (scratch only; nothing was changed in code or migrations)
| Option | Result on 1M history, heavy reader | Verdict |
|---|---|---|
| Covering index `NotificationReads (UserId, NotificationId)` (100 MB) | 632 ms vs 648 ms (planner keeps the same plan) | **No benefit; do not add** |
| Force nested loop on the read PK instead of hash | 3 million buffer hits, not faster | No |
| Count only the last 90 days (existing `(HospitalId, CreatedAtUtc)` index) | 210-265 ms (130k rows in window) | Helps 2.5x, still linear |
| Count only the last 30 days | about 200 ms (43k rows in window) | Linear in window |
| Count only the last 7 days | 46-49 ms (index scan + PK probes) | 13x better |

## Recommendation (needs your approval; both change behaviour slightly)
1. **Retention + bounded count.** Decide how long notifications matter (for example 30-90 days). Run a scheduled purge of older notifications (their read rows cascade) and have
   the count and list use the same window, so the cost is bounded by the window (about 50-250 ms at the heavy 1M-hospital rate of ~1,400 notifications/day instead of growing forever).
   No new index is needed. Business impact: old unread notifications stop counting. This is the main change; I recommend it first.
2. **If a window is not acceptable or the cost must be near-constant:** store a per-user "everything up to T is read" watermark (one small table), so "mark all read" stops writing one row
   per notification and the count only looks at notifications newer than T that have no individual read row. Cost then follows the unread backlog, not the history. Needs a migration and
   a semantic check of "mark all read"; measure again before relying on it.
3. Not recommended: a per-user cached count (the poll interval is 30 s, so a short cache saves nothing), a materialised counter table (a write per notification per user), a covering index (no gain).
4. Also worth doing with 1: stop `GET /notifications` repeating the unread count when the screen only needs the list (it costs the same as a poll).

## Not done
No code, migration or index changes. The frontend still polls every 30 s.
