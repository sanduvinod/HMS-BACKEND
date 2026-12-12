# Notifications read watermark: Stage 2 design (compaction + unread exceptions)

> **Amendment after measurement (see STAGE2_RESULTS):** compaction is **all or nothing** per user. Section 3's "partial advance up to the (H+1)-th unread" was implemented first and measured: for users with more unread than the limit it gave no speed-up and made the poll 20-45% slower (extra exception join, no coverage gain). It was replaced by: if the unread notifications an advance would pass over do not fit in the headroom, the run changes nothing (outcome `OverLimit`) and the user stays exactly as in Stage 1. Correctness is unchanged and simpler: an over-limit user is never touched.

Goal: make the unread count cheap for users who do **not** press Mark all, without ever changing what any user sees as read or unread, deleting notifications, or adding retention.
Builds on Stage 1 (marks with two guards). Stage 1 behaviour is untouched for users who never get compacted.

## 1. Model
Read state of notification `n` for user `u` (visible to `u`):
**read = (a read row exists) OR (n is covered by a mark of u AND no exception row exists for (u, n))**.
- A *mark* (`NotificationReadMarks`, per user and menu key or `'*'`) covers `CreatedXid < X AND CreatedAtUtc <= T` (Stage 1).
- An *exception* (`NotificationUnreadExceptions (UserId, NotificationId, HospitalId)`) says: "covered by the mark, but the user has **not** read it". Invariant: an exception always points at a notification covered by one of the user's marks.
- Compaction advances a mark **only over notifications that are either already read (have a read row) or receive an exception row in the same statement**. So advancing a mark never changes anybody's read state; it only changes how it is stored.
- Unread count = (uncovered notifications without a read row, as in Stage 1) + (exception notifications visible to the user without a read row). The two sets are disjoint by the invariant.

## 2. Compaction (one statement per user, one snapshot)
Per user (hospital users only), in the user's current visible scope (all keys, or the role's keys), after taking a per-user advisory lock (see section 4):
1. `X = oldest running transaction`, `T = now()` from the statement snapshot.
2. Candidates = notifications in scope, **not covered by the user's existing marks**, with `CreatedXid < X AND CreatedAtUtc <= T`, and **no read row** (these are the unread ones that advancing would cover). Take them oldest first.
3. Headroom `H = MaxExceptionsPerUser - current exception rows of the user` (configuration key, section 3).
4. Cut-off `Tf = GREATEST(existing mark time, created time of the (H+1)-th candidate - 1 microsecond)`, or `T` when there are at most H candidates. The new mark is `(X, Tf)` for each key in scope (or `'*'`), combined with the old marks with `GREATEST` (marks never move back).
5. Newly covered unread notifications = candidates with `CreatedAtUtc <= Tf`. **If their number is not at most H, the statement changes nothing** (abort, safe). Otherwise it inserts one exception row for each (`ON CONFLICT DO NOTHING`) and moves the marks.
6. Also deletes exception rows whose notification now has a read row (clean-up).
Idempotent: running it again finds no uncovered unread notifications older than the mark, adds nothing and moves nothing; a retry after a failure re-does the same statement atomically (all-or-nothing). It never writes read rows and never deletes notifications or read rows.

## 3. Users with more than the limit stay correct
The limit (`Notifications:Compaction:MaxExceptionsPerUser`, default 5000, 0 = compaction does nothing) bounds only how **far the mark may advance**, never what is counted:
- If the user has more unread notifications than the headroom, the mark advances only up to just before the (H+1)-th oldest unread notification. Everything after that point stays **uncovered**, so it is counted exactly as in Stage 1 / before (read row or not). Nothing is marked read and nothing is dropped because the limit was reached.
- With `H = 0` the mark advances only over the leading run of notifications the user has actually read, up to their oldest unread one.
- The cost for such a user is the cost of the uncovered part (history after the cut-off), i.e. no worse than today and never wrong. A dormant user with 1M unread simply stays uncompacted (candidates are cheap to find: the first H+1), which is the same as Stage 1.
- Exceptions already at the limit: the next run has headroom 0, so it can only advance over read notifications.
- Pressing Mark all deletes the user's exception rows for the keys marked (and writes ordinary read rows for them, so the previous code version also sees them as read), and sets the mark as in Stage 1; the headroom is free again.

## 4. Concurrency
- **Compaction vs Mark all (same user):** both run inside a transaction that first takes `pg_advisory_xact_lock(user)`; their statements start after the lock is held, so each sees the other's committed result. No exception can be inserted for a notification the user has just marked all read.
- **Compaction vs individual Mark read:** individual reads insert a read row and delete the exception row (both in one `SaveChanges`). If compaction inserts an exception for a notification read a moment earlier, the read row wins (read = read row OR ...), and the next compaction removes the orphan.
- **New notifications while compacting:** only `CreatedXid < X` rows (finished transactions) can be covered, as in Stage 1; later or in-flight ones stay uncovered.
- **Two compactions at once (several API instances):** same lock, then idempotent; duplicates are ignored (`ON CONFLICT`).
- **Different users** never block each other.
- Compaction runs in a background worker, off by default (`Notifications:Compaction:Enabled`), in small batches (`MaxUsersPerRun`), oldest-compacted user first, with its own error handling; a failure on one user does not stop the others.

## 5. Role-based visibility
Scope (all keys or the role's keys) comes from the same code as the list (`NotificationScope`), fed with the user's effective permissions from the same role tables the access snapshot reads. Marks and exceptions are kept per user; visibility is applied at read time exactly as before, so a role that gains a key sees that key's uncovered unread notifications as unread; a key not in the scope at compaction time is never covered by that run. If the role later loses a key, its exceptions stop being counted (not visible), as read rows would.

## 6. Schema and backward compatibility (migration 2)
- `NotificationUnreadExceptions (UserId, NotificationId, HospitalId null)`, PK (UserId, NotificationId), foreign key to `Notifications` cascade.
- `NotificationCompactionState (UserId, HospitalId, LastRunUtc, ExceptionCount, LastOutcome)` for fair rotation.
- `NotificationReadMarks.PressedXid / PressedUtc` (new, nullable): the value of the user's own last Mark all press. Existing Stage 1 marks are all presses, so they are copied into these columns. Compaction advances `ReadUpTo*` only; a press sets both.
- Nothing in `Notifications` or `NotificationReads` is changed.
**Rollback (`Down`)**: first restores every mark to its press value (`ReadUpTo* := Pressed*`) and deletes marks that were created only by compaction, then drops the new tables and columns. After that Stage 1 code reads exactly what the user pressed; every notification compaction had covered is uncovered again and is read only if a read row exists, which is exactly its true state (compaction covered only notifications with a read row or an exception). Tested. **Correction (Step D, `NOTIFICATIONS_RESTORE_REBASE_FINDINGS.md` section 6):** this holds for data written by one cluster, a physical restore, PITR and a logical restore with Option D or Option A; after a logical restore WITHOUT a re-base, `Pressed*` is lower than `ReadUpTo*` and `Down` resurfaces notifications as unread (99 users, +67,408 unread in the rehearsal).

## 7. Verification plan
Randomized equivalence with the original implementation including random compaction runs with random limits (0, 1, small, large) at random points, open transactions, role changes and presses; concurrency (compaction x press x creation, two compactions); idempotence; migration apply/rollback with data; two-hospital isolation; benchmarks for heavy / scattered / typical / never-read users at 100k and 1M notifications and several exception counts, with plans, buffers, storage and write cost.
