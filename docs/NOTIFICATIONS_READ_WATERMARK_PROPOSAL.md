# Notifications: per-user read watermark (technical proposal, measured, NOT implemented)

Nothing is deleted, expired or hidden: every notification stays in the table and keeps showing in the list. The proposal only changes **how "unread" is stored and counted**.
Companion to `NOTIFICATIONS_UNREAD_COUNT_MEASUREMENT.md` (problem statement). All figures: scratch database, hospital with 1,000,000 notifications, same PC, `EXPLAIN (ANALYZE, BUFFERS)`.

## 1. Current schema and workflows (traced)
- `Notifications`: Id, HospitalId (null = platform), MenuKey, Module, Title, Message, EntityType/EntityId, Link, ActorUserId/Name, CreatedAtUtc. Written in the same `SaveChanges` as the business change (`AppDbContext` -> `ChangeNotifications.Collect`; `SubscriptionExpiryNotifier` for platform events). No tenant query filter; the hospital condition comes only from `NotificationsService.Visible()`.
- `NotificationReads (NotificationId, UserId, ReadAtUtc)`, PK (NotificationId, UserId), index (UserId): one row per user per notification they have read.
- Visibility (`Visible()`): platform admin -> HospitalId null; hospital user with `NotificationsAll` -> all of the hospital's notifications; otherwise only MenuKeys of screens the role opens (computed from the role **at request time**).
- Unread = visible and no read row for the user. Computed for the poll (`/unread-count`, every 30 s), for every bell open (`List`), for the `Read` flag of each listed item, the `unreadOnly` filter, and after every mark-read.
- Mark read, individual (`ids`): inserts one read row per id (only for visible ones). Mark all (`all: true`): loads every visible unread id into memory and inserts one read row each.
- Frontend (`notification-center.ts`): poll every 30 s while the tab is visible; the badge shows 99+ above 99; opening a notification marks it read; "mark all" posts `{all:true}`.

**Measured current mark-all cost:** 100,000 unread -> 100,000 rows in **8.9 s and 1.1 GB allocated** (service call, EF). At 1M unread that extrapolates to roughly 90 s and 11 GB in one request (not run; it would risk the API process). This is a second problem the same design fixes.

## 2. Can a watermark preserve the exact behaviour? Yes, with three rules
A single per-user timestamp would **not** be exact, because mark-all today marks only what the user could *see at that moment*. So:
1. **Per user and per menu key.** Table `NotificationReadMarks (UserId, MenuKey, HospitalId, ReadUpToUtc)`, PK (UserId, MenuKey). Mark-all by a user with `NotificationsAll` writes one row with MenuKey `'*'` (covers every key, including keys the role may later lose); by a role user, one row per key they can see. Count: a notification is covered when `CreatedAtUtc <= GREATEST(mark('*'), mark(its MenuKey))`. If the role later gains a screen, its older notifications are **not** covered, exactly as today (no read rows exist for them). If it loses one, covered notifications stay read, as today.
2. **The watermark never runs ahead of what was really visible.** Set `ReadUpToUtc = now - 60 s` and write ordinary read rows for the (few) visible unread notifications newer than that. A notification whose transaction commits more than 60 s late (or from a clock more than 60 s off) would be mis-covered; today's transaction-time scope has no such window. Notifications are inserted in the same short transaction as the business change, so this is a theoretical limit; the margin is configurable.
3. **Old unread notifications stay unread (exceptions).** When a watermark is advanced by background compaction (not by the user pressing mark-all, see section 4), notifications older than it that the user has *not* read must keep counting as unread, exactly as today. They are listed explicitly in `NotificationUnreadExceptions (UserId, NotificationId)` and removed when the user reads them. When the user presses mark-all, everything visible becomes read, as today, so the exceptions of the keys marked are deleted.

Mark all by the user always means "everything visible is read": exceptions of the keys marked are deleted, the watermark moves. Mark one: if the notification is older than the user's watermark for its key, delete its exception row; otherwise insert the read row as today. New notifications (newer than the watermark) behave exactly as today.

## 3. Query strategy (all existing queries share one predicate)
```sql
unread(user) =
    exceptions of the user (joined to Notifications only when a role filter or module filter needs MenuKey/hospital)
  + notifications of the hospital, visible keys, CreatedAtUtc > threshold(key), with no read row
```
`threshold(key)` comes from the user's few mark rows (read once per request, at most about 30 rows). The list's `Read` flag, `unreadOnly` and `module` filters use the same two parts. In EF: load the marks, group visible keys by identical threshold, build `(MenuKey IN group AND CreatedAtUtc > t)` clauses plus a coarse `CreatedAtUtc > min(t)` bound so the existing `(HospitalId, CreatedAtUtc)` index is used. **No new index is needed on `Notifications`.** Old read rows are still honoured (they only become redundant).

## 4. Backward-compatible migration
1. Migration creates the two new tables (empty, additive, instant). With no mark rows the threshold is -infinity and no exceptions exist, so **behaviour and counts are identical to today the moment it deploys**.
2. Code release reads marks/exceptions; mark-all starts writing the watermark. Old read rows keep working.
3. Optional background "compaction" (per user, rate limited, off-peak): sets each (user, key) watermark to `now - 60 s`, and writes an exception row for every notification the user has *not* read that is older than that. This preserves the exact count by construction and is what makes users who never press mark-all fast. After it, the user's old `NotificationReads` rows are redundant and can be removed in a later, separately approved step (reclaims space). Compaction is capped (see limits).

## 5. Measurements (hospital of 1,000,000 notifications)
Readers: **heavy** (read all but the newest 50), **scattered** (read all but 50 random old ones), **typical** (10% unread, scattered = 100,597), **never-read** (1,000,000 unread). Every new-design count was compared with the current query's result and is **identical** (50, 100,597, 25,077 for a 2-module role, 13, 12).

| Reader | Current | Watermark only | Watermark + exceptions (exact) |
|---|---|---|---|
| heavy, all modules | 535 ms, 32,576 buffers + temp spill, parallel seq scan | **0.98 ms, 156 buffers**, index scans | same as left |
| heavy, 2-module role (per-key marks) | 329-382 ms, 32,700 buffers | **0.22-0.54 ms, 14-45 buffers** | |
| scattered (50 old unread), all modules | 661 ms | 677 ms (watermark cannot move past the oldest unread) | **0.31 ms, 19 buffers** |
| scattered, 2-module role | | | 1.5 ms |
| typical (100,597 unread) all modules | 467 ms | 559 ms (no gain) | **13 ms** |
| typical, 2-module role (25,077 exceptions) | | | 214 ms (join of 25k exceptions to Notifications for the key filter) |
| never-read (1M unread) | 144 ms | 161 ms | exceptions would be 1,000,000 rows, so **not compacted**; see limits |

Plan change for the heavy reader: parallel seq scan of the table + 1.1M-row hash anti-join with temp spill -> index range scan on `IX_Notifications_HospitalId_CreatedAtUtc` plus PK index-only probes of `NotificationReads`.
**Write overhead:** mark-all current 8.9 s / 1.1 GB for 100k rows; proposed **about 19 ms** (watermark upsert 10 ms, exception delete 1.5 ms, tail insert 7 ms; measured in a rolled-back transaction on the 1M dataset). Individual mark-read: unchanged (one row). New notification creation: unchanged (no fan-out). Compaction, one user with 100,597 unread: about 1.6 s once (history scan + 100k exception inserts).
**Storage:** mark rows: 32 kB for an entire hospital's users (one row per user per key at most). Exceptions: about 120 bytes per old unread notification (100,647 rows = 12 MB) versus about 100 bytes per *read* notification in `NotificationReads` today (3.2M read rows = 441 MB in the scratch data); exceptions scale with the unread backlog, reads with all history. Net after the optional cleanup: far smaller.

## 6. Tenant isolation
Marks carry `HospitalId` and every count query keeps `Notifications.HospitalId = current` (exceptions are joined to notifications and filtered by hospital; check query returned 0 exception rows pointing at another hospital's notifications). A user belongs to one hospital, so marks of one hospital never match another's notifications; the new entities must be covered by the same integration tests as `NursingPagingTests` (two hospitals, same user ids).

## 7. Edge cases, concurrency, limits, rollback
- Concurrent mark-all and new notification: the 60 s margin plus tail rows (above). Concurrent mark-alls: upsert with `GREATEST`, so the watermark only moves forward. Mark-one racing mark-all: both outcomes mean "read".
- Role changes: covered in rule 1. Platform admin: hospital null; marks use HospitalId null and MenuKey `'*'`.
- Users with a huge unread backlog (never-read 1,000,000; typical 100k with a role filter 214 ms): compaction stores exceptions only up to a cap (proposal 5,000 per user); above it the user simply stays on today's query (unchanged cost) until they press mark-all. Such users already see "99+".
- A cap on the returned count (`LIMIT 101`) was tested as an additional trick and **rejected**: when unread items are scarce the planner walks the whole history in order (scattered reader 3.8 s vs 0.66 s today).
- Dormant/new users: no marks -> today's behaviour.
- **Rollback limitation:** code can be rolled back at any time while marks are empty. Once marks/exceptions exist, rolling back to the old code makes notifications covered only by a watermark look unread again (a one-time badge jump, no data loss). A scripted rollback step can first materialise read rows (`INSERT ... SELECT` of covered notifications; heavy for 1M-history users), then drop the tables. Dropping the new tables is otherwise non-destructive; `Notifications` and `NotificationReads` are never modified or deleted by this change.
- Residual cost: a user who leaves more than the cap of old notifications unread and never marks all stays at today's cost.
- Tests required before release: equivalence test (new count vs old query over randomised read/unread/role scenarios), concurrency test for mark-all vs create, role gain/lose, two-hospital isolation, list `Read` flag and filters, migration with empty tables.
