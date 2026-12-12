# Vendor payables, doctor earnings, work tasks: opt-in paging (measured)

`GET /api/v1/finance/payables`, `GET /api/v1/doctor-payments` and `GET /api/v1/work-tasks` returned every row of the hospital on each call.
They now accept `paged=true` with `page` (default 1) and `pageSize` (default 25, limited to 1-100) and answer
`{ items, totalCount, page, pageSize }`. **Without `paged=true` nothing changes** (plain array, same order, same permissions).

- Newest first (`CreatedAtUtc`), ties broken by `Id`, so no row repeats or is skipped between pages. These lists had no server-side filters, so none were added.
- Payables include vendor and payments, earnings include payments, exactly as in the full list (the tests compare each row's JSON with the full list's).
- Work tasks keep the own-tasks rule: without the manage permission only the tasks of the employee linked to the login are counted and paged; with no linked employee the page is empty.
- Every query keeps the hospital filter; another hospital's rows never appear.
- Indexes (migration `20261206150000_ManagementListIndexes`, built CONCURRENTLY, no write lock): `(HospitalId, CreatedAtUtc DESC, Id)` on each table. Roll back with the migration's `Down`.

## Measurement
Scratch database, one hospital: 100,000 payables (+100,000 payments), 300,000 earnings (+300,000 payments), 100,000 work tasks (`scripts/perf/seed-operations.sql`).
Median of 5 timed service calls (3 for whole lists) after a warm-up, same PC, EF materialisation included.
Run with `HMS_PERF_OPS_DB=<connection> dotnet test --filter Measure_management_lists`.

| Call | Whole list (today) | Page, no index | Page, with index | Index size (table) |
|---|---|---|---|---|
| payables, page 1 / page 400 | 3,848 ms (3,987 ms 2nd run) | 141 / 238 ms | 31 / 40 ms | 5.8 MB (16 MB) |
| earnings, page 1 / page 400 | 22,514 ms (7,643 ms 2nd run; machine load varied) | 299 / 587 ms | 66 / 84 ms | 17 MB (50 MB) |
| work tasks, page 1 / page 400 | 1,190 ms (609 ms 2nd run) | 207 / 201 ms | 18 / 19 ms | 5.8 MB (17 MB) |

The whole-list timings varied between the two runs on the same data (the machine was busy during the first); treat them as an order of magnitude. Page timings were steady.
The whole-list call also sends every row over the network, which is not in these timings. The remaining page time is the total count.
Write cost: one more index entry per row inserted.

## Review of the other candidates (nothing changed)
- **Notifications** `GET /notifications`: already bounded (`take` clamped to 1-200, newest first). Not unbounded. One watch item: `GET /notifications/unread-count`
  (polled by every signed-in user) counts all of the hospital's visible notifications that the user has no read row for. It is a count, not a list, but it grows with
  notification history and runs on every poll; measure it (and consider a retention job) before the multi-hospital load test.
- **Diagnostic tests** `GET /diagnostics/tests?category=`: returns the whole test catalogue (with the current price) and ignores the `page`/`pageSize` that the screen sends
  (`diagnostics-api.ts` asks for page 1 of 200). It is a master list that grows with a hospital's catalogue (hundreds to a few thousand rows), not with patient volume, so it is
  low risk; paging it needs a search-as-you-type picker decision in the frontend stage. Price history (`GetPriceHistory`) is per test.
- **Still unbounded** (not examined for volume): `GetVendors`, `GetDepartments`, `GetWorkflowTransitions` (small masters); Reports `GetCash` (date range, by design).

## Frontend note
The dashboard (`payablesDue`, `overduePayables`) and finance sources add up the whole payables and earnings lists in the browser. Paging those screens needs
server-side summary totals first, otherwise the dashboard figures would become page-sized. Not done here.
