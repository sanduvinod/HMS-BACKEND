# Patient search: measurement (nothing changed yet)

**Setup.** Scratch database `hms_perf_patients` on the throw-away test server (PostgreSQL 16, local, no real data), real schema from the migrations.
510,000 synthetic patients: one hospital with 300,000 and 30 hospitals with 7,000 each (`scripts/perf/seed-patients.sql`). Timings are
the best of 3 `EXPLAIN (ANALYZE)` runs on one developer PC, so read them as relative, not as production numbers (`scripts/perf/measure-patient-search.sh`).
The SQL is what EF Core generates today: `lower(col) LIKE '%term%'` over UHID, name, phone and city, filtered by `HospitalId`.

## What one list request costs today (`GetPatientPage`)
It runs five queries: all-patients count, period count, gender breakdown, matching count, and the page.

| Hospital size | Count of all rows | Search count (any term) | Page, no search | Whole request (approx., summed) |
|---|---|---|---|---|
| 7,000 patients | 2.5 ms | 5–7 ms | 0.2 ms | about 25 ms |
| 300,000 patients | 121 ms | 200–230 ms | 0.2 ms | about 0.5 s without search, 0.65–1.05 s with search |

The **counts dominate**, not the page. Three of the four counts scan the hospital's whole patient range; one scan returning all three numbers costs the same as one count (125 ms measured).
A search page is fast when the term is common (the first 20 matches are found at once) and slow when it is rare or absent (phone fragment 101 ms, UHID fragment 391 ms, no match 298 ms), because it scans everything.

## Trigram indexes (pg_trgm), measured in the scratch database only
Four GIN indexes (`lower(Uhid)`, `lower(FullName)`, `Phone`, `lower(City)`), 36 MB for 510,000 rows. EF's generated SQL used them unchanged.

| Term (300k hospital) | Matches | Page before → after | Count before → after |
|---|---|---|---|
| `98765` (phone part) | 56 | 101 → 6 ms | 225 → 8 ms |
| `000123` (UHID part) | 1 | 391 → 7 ms | 221 → 8 ms |
| `zzqq` (no match) | 0 | 298 → 4 ms | 201 → 4 ms |
| `sharma` (common name) | 14,865 | 0.5 → 1.2 ms | 228 → 150 ms |
| `sh` (2 letters) | 82,645 | 0.2 → 0.5 ms | 215 → **391 ms (worse)** |

Trigram indexes fix selective searches (what front-desk staff type: phone, UHID, a rare name) and do nothing useful for common or very short terms. Not measured: the slowdown they add to patient registration and edits.

## Findings and what I recommend
1. **Merge the counts into one query.** No schema change, no extension, identical results. Measured saving: about 60% of the count time (e.g. 3 × 120 ms → 125 ms). I recommend doing this first, guarded by a test that the page response is unchanged.
2. **Trigram indexes: needs your approval** (adds the `pg_trgm` extension, which the owner role must create, plus index build time and write overhead on a busy table). Worth it only for hospitals with tens of thousands of patients. Build with `CREATE INDEX CONCURRENTLY`.
3. **Ignore search below 3 characters** would avoid the `sh` regression, but it changes behaviour, so it is your decision.
4. Hospitals under about 10,000 patients are already fast (about 25 ms per request); nothing needed there.

## Result of merging the counts (done)
`GetPatientPage` now answers all four counts (all patients, date range, search matches, gender-filtered matches, plus the gender split) with one query grouped by gender, instead of four scans. The page query is unchanged. Search rules, the tenant filter, the response shape and the one- and two-character searches are unchanged.

End-to-end time of `GetPatientPage` on the 300,000-patient hospital (510,000-row scratch database, median of 7 runs after a warm-up, same PC, includes EF materialisation):

| Request | Before | After | Saved |
|---|---|---|---|
| no search | 729 ms | 186 ms | 74% |
| search `sharma` (common) | 842 ms | 305 ms | 64% |
| search `98765` (rare) | 859 ms | 456 ms | 47% |
| search `sh` (2 characters) | 734 ms | 265 ms | 64% |
| search `zzqq` (no match) | 1000 ms | 577 ms | 42% |
| gender Female + search `patel` | 849 ms | 546 ms | 36% |

All six requests returned identical totals, gender split and first items before and after. `PatientListCountsTests` compares the API with the original method on 80+ filter combinations (search, gender, dates, sort, paging, untidy gender values, another hospital's matching patients). Changing the city condition in the new query makes that test fail, so it does catch divergence. Measure again with `HMS_PERF_DB=<connection> dotnet test --filter PatientPagePerformanceTests`.

## The unpaged list `GET /patients` (no `page`)
The legacy screens fill their pickers (and map patient ids) from the whole list, so it cannot be capped without changing those screens.
One call on the 300,000-patient hospital costs **135 MB of JSON** whatever the code does, which is why the real fix is the frontend stage (search-as-you-type pickers and id lookups, no whole-list load).
Meanwhile the server side was made cheaper with an identical answer: no change tracking and the DTO filled by the query (`PatientWholeListTests` compares every row with the old mapping).

| 300,000 patients, query + map + serialize | Before | After |
|---|---|---|
| whole list | 4,472 ms, 1,303 MB allocated | 1,253 ms, 830 MB allocated (-72% time, -36% memory) |
| search `sharma` (14,852 rows) | 379 ms, 55 MB | 256 ms, 32 MB |
