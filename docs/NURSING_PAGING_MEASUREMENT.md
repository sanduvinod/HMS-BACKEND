# Nursing lists: opt-in paging (measured)

`GET /api/v1/nursing/entries` and `/api/v1/nursing/tasks` returned every row of the hospital's history on each call, and ignored the
`page`, `pageSize`, `from` and `to` values the screen already sends. They now accept `paged=true`, like the other lists
(beds, housekeeping, indents, ...): the answer is `{ items, totalCount, page, pageSize }` (tasks also `openCount`).
**Without `paged=true` nothing changes** (plain array, same order), so no screen behaves differently until it asks for pages.

- Entries: newest first, ties broken by `Id` (no line repeats or is skipped between pages). Filters: `admissionId`, `from`/`to` (local dates, inclusive). No default date window.
- Tasks: open first, earliest due first, ties by `Id`. Filters: `admissionId`, `done=true|false`.
- Page size is limited to 1-100. Every query keeps the hospital filter, so another hospital's rows are never returned, even for the same admission id.
- Indexes (migration `20261206130000_NursingListIndexes`, built CONCURRENTLY, no write lock): `NursingEntries (HospitalId, RecordedAtUtc DESC, Id)` 28 MB and `CareTasks (HospitalId, Done, DueAtUtc, Id)` 6.6 MB for 500,000 / 100,000 rows. Roll back with the migration's `Down` (drops both).

## Measurement
One hospital with 500,000 nursing lines and 100,000 care tasks in a scratch database (`scripts/perf/seed-nursing.sql`), median of 5 timed service calls
after a warm-up, same PC, whole call including EF materialisation. Run with `HMS_PERF_NURSING_DB=<connection> dotnet test --filter Measure_nursing_lists`.

| Call | Today (whole list) | Paged, no index | Paged, with the indexes |
|---|---|---|---|
| entries, whole list | 1,288 ms (1,129 ms in a second run) | | |
| entries page 1 of 25 | | 338 ms | 142 ms |
| entries page 400 of 25 | | 451 ms | 160 ms |
| tasks, whole list | 417 ms (334 ms in a second run) | | |
| tasks page 1 of 25 | | 173 ms | 30 ms |

The page query alone takes 0.15 ms with the index (`EXPLAIN ANALYZE`); the rest is the total count over 500,000 rows (134 ms). The whole-list call also moves
every row over the network (500,000 lines), which is not in these timings and is the larger cost in practice.

## Not done here
The nursing screen still calls the lists without `paged=true`; making it page needs a screen change (frontend stage).
