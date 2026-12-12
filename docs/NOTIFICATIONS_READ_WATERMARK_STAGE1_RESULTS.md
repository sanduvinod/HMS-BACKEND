# Notifications read watermark: Stage 1 results

Design: `NOTIFICATIONS_READ_WATERMARK_STAGE1_PLAN.md`. Stage 2 (compaction, unread exceptions) is **not** implemented. No notification or read record is deleted or changed by Stage 1; retention is unchanged.

## What changed
- `Notification.CreatedXid` (database default `txid_current()`), new table `NotificationReadMarks (UserId, MenuKey, HospitalId, ReadUpToXid, ReadUpToUtc)`, index `(HospitalId, CreatedXid)` built concurrently. Migration `20261206160000_NotificationReadWatermark` is hand-written (no table rewrite); `Down` removes only these objects.
- `NotificationsService`: unread count, list (`Read` flag, `unreadOnly`, `module`), individual Mark read and Mark all use one rule: read = read row **or** covered by a mark (`CreatedXid < mark.xid AND CreatedAtUtc <= mark.time`, for `'*'` or the notification's own menu key). Mark all is one SQL statement (one snapshot): it writes ordinary read rows for visible unread notifications the mark does not cover (the tail) and moves the marks forward with `GREATEST`. Visibility (`Visible()`), routes, DTOs and permissions are unchanged.
- Architecture guard test: `NotificationReadMark` added to the reviewed list of hospital-scoped tables without an automatic filter (scoped by user and hospital in the service, like `Notification`).

## PostgreSQL correctness review (done before coding)
| Question | Result |
|---|---|
| Snapshot semantics | `txid_snapshot_xmin(txid_current_snapshot())` is the oldest still-running transaction; all lower ids are finished. Verified with a transaction held open on a second connection: its row got an id equal to the snapshot's xmin (uncovered) while it was open. Inside one statement (CTE with the inserts), the snapshot function and the table scans use the same snapshot. |
| `CreatedXid` assigned safely | A column default evaluated by PostgreSQL in the inserting transaction, for EF inserts and raw SQL, with or without the column listed. Inside a savepoint it equals the top-level `txid_current()` (tested, also after `ROLLBACK TO`). Test: a row inserted without naming the column gets an id > 0. |
| Existing rows with 0 | Added with constant default 0 (metadata only). Covered by any mark if created by its time. Tested on a populated pre-migration database (200 notifications, 120 read rows): counts and lists identical before and after apply. |
| Wraparound | `txid_*` ids are 64-bit epoch-extended and the column is `bigint`, so ordering survives 32-bit wraparound by PostgreSQL's documented design. **Not tested empirically**: a scratch cluster with the counter reset near 2^32 lost catalog visibility (pg_resetwal), so I could not simulate it. A restore/reset of ids is covered by the time guard (tests below). |
| Long-running transactions | They hold X back, so rows of newer transactions are uncovered and get ordinary read rows at Mark all (correct, a bigger tail). Tested with a held-open insert (stays unread after Mark all, read by the next press). |
| Concurrent Mark all by one user | Six parallel loops of six presses while a producer inserts: no errors, one mark row, `ReadUpToXid` and `ReadUpToUtc` never decreased in any observer's sequence, final press leaves 0 unread. Tail rows use `ON CONFLICT DO NOTHING` and `ORDER BY Id` (no duplicate-key failures, consistent lock order). |
| Committed after the snapshot stay unread | Tested directly (rows inserted after a mark with an old clock, with id 1, id 0, huge id and old clock: all unread) and in the producer/consumer test: everything acknowledged before a press started is read. |
Revisions made to the design: none for correctness. One implementation change after measuring: Mark all first joined the marks table in SQL, which blocked index use (1.3 to 2.9 s per press). It now passes the user's marks as bound parameters, like the count query (7 to 50 ms).

## Tests (all on the isolated scratch databases of the test suite)
- `NotificationWatermarkTests` (8): **randomized equivalence** with a copy of the previous implementation kept in the test: 30 seeded scenarios x 28 random steps (create notifications including future timestamps, create inside an open transaction and commit later, mark some, mark all, change roles, idle), comparing after every step the unread count, `unreadOnly`, `module` filters, per-item `Read` flag, order, `modules` and the `marked` counts, in two separate hospitals holding identical notifications; role gain/loss written out; held-open transaction; producer/consumer concurrency; post-snapshot arrivals with extreme ids/clocks; concurrent presses by one user; two-hospital and platform isolation (same user id in two hospitals never sees the other's coverage); HTTP contract (JSON property names of the three endpoints, hospital A's press does not change hospital B's count, unknown ids mark 0).
- `NotificationWatermarkMigrationTests` (1): apply on existing data, insert without the new column, Mark all (no per-notification rows), roll back (nothing deleted, covered notifications look unread to old code: 81 unread, the documented one-time jump), apply again, Mark all again.
- Mutation check: removing the transaction-id guard made the randomized equivalence and the held-open test fail.
- Full suite: **74 / 74 passed**.

## Measurements (1M-notification hospital, same PC; the machine was busier in this second run, the previous implementation's poll measured 538 ms in the first run and 1,053 ms in this one, so compare within a run)
| Call (heavy reader who pressed Mark all) | Previous implementation | New code |
|---|---|---|
| Poll, tail 0 / 50 / 1,000 / 10,000 / 100,000 new notifications | 1,053 ms | 2.5 / 2.4 / 5.6 / 35.6 / 610 ms |
| Bell list (take 30), same tails | | 4.3 / 6.9 / 7.7 / 37 / 571 ms |
| Poll, role with 2 modules, same tails | | 2.4 / 2.8 / 2.8 / 5.1 / 16.5 ms |
| Mark all, same tails | | 34 / 20 / 7 / 50 / 621 ms |
| First Mark all ever (scans the history once) | | 2,103 ms |
| Poll before the user ever pressed Mark all | 1,053 ms | 960 ms (no mark: same cost as before) |
| Typical reader (10% scattered unread), no mark | 841 ms | 693 ms (unchanged until Stage 2) |
| Never-read user (1M unread), no mark | 199 ms | 201 ms |
| Mark all of 100,000 unread | 8.9 s, 1.1 GB allocated (earlier measurement) | 105 ms, no measurable allocation |
Plan (heavy reader, tail 1,000): BitmapOr of `IX_Notifications_HospitalId_CreatedXid` and `IX_Notifications_HospitalId_CreatedAtUtc`, 1,000 heap rows, index-only probes of the read primary key; 4,009 buffers (previous plan: parallel seq scan of the table plus 1.1M-row hash anti-join with temp spill, about 32,600 buffers). At a 100,000 tail the planner switches to a scan again (610 ms), no better than before.
Storage: marks table 24 kB; `(HospitalId, CreatedXid)` index 7.8 MB for 1.1M rows (will grow toward the 79 MB of the timestamp index as ids become distinct); one extra index entry per new notification. Write overhead of a press: one statement instead of one row per notification.

## Remaining risks and rollback limits
- Users who never press Mark all keep today's cost until Stage 2. The poll cost follows the number of notifications since the user's last press (negligible below about 10,000, as slow as before near 100,000).
- The first press per user scans the history once (about 2 s at 1M notifications).
- Rolling back the code (not the schema) while marks exist, or running `Down`, makes notifications covered only by a mark look unread again (one-time badge jump; no data lost). A materialize script (insert read rows for covered notifications) is not written; it would be heavy for large histories.
- A transaction that began before the migration and commits after a user's first press would have `CreatedXid` 0 and could be covered wrongly only if its timestamp is also at or before that press; practically impossible (the migration and first press are hours apart), noted for completeness.
- **Restore into a new cluster: UNSAFE without a re-base.** The statement that the time guard keeps a restore correct was disproved by a restore rehearsal (open transaction across Mark all after a logical restore: 6 of 8 notifications lost). See `NOTIFICATIONS_ACTIVATION_READINESS.md` section 5.
- Wraparound is covered by the documented 64-bit behaviour, not by a test.
