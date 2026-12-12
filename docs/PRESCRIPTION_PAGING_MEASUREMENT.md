# Prescription list: opt-in paging (measured)

`GET /api/v1/pharmacy/prescriptions` returned every prescription of the hospital, with all medicine lines, on each call (and ignored any
page values). It now accepts `paged=true`, like the other lists: the answer is `{ items, totalCount, page, pageSize }`; `page` (default 1) and
`pageSize` (default 25, limited to 1-100) are the new query values. **Without `paged=true` nothing changes** (plain array, same order, same filters),
so no screen behaves differently until it asks for pages.

- Same filters as the full list: `status` (case-insensitive) and `patientId`. Same row content (the test compares each row with the full list's).
- Newest first; ties are broken by `Id`, so no prescription repeats or is skipped between pages. No default date window.
- Every query keeps the hospital filter; another hospital's rows are never returned, even for the same patient id.
- Index (migration `20261206140000_PrescriptionListIndex`, built CONCURRENTLY, no write lock): `Prescriptions (HospitalId, CreatedAtUtc DESC, Id)`,
  11 MB for 200,000 prescriptions (the table is 32 MB). Roll back with the migration's `Down` (drops it).
  Writes: one more index entry per prescription (a few hundred per day per hospital at most).

## Measurement
One hospital with 200,000 prescriptions (600,000 medicine lines) in a scratch database (`scripts/perf/seed-prescriptions.sql`), median of 5 timed service
calls after a warm-up, same PC, whole call including EF materialisation. Run with
`HMS_PERF_RX_DB=<connection> dotnet test --filter Measure_prescription_lists`.

| Call | Today (whole list) | Paged, no index | Paged, with the index |
|---|---|---|---|
| whole list | 10,244 ms (17,618 ms in a second run; minimum 10,066 ms) | | |
| page 1 of 25 | | 220 ms | 91 ms |
| page 400 of 25 | | 348 ms | 111 ms |
| status `Prescribed`, page 1 of 25 | | 222 ms | 104 ms |

The whole-list call also sends every row and line over the network, which is not in these timings. The remaining ~90 ms of a page is the total count over the
hospital's rows. The status filter compares `lower(Status)`, as before, so it cannot use the `(HospitalId, Status)` index; it is unchanged on purpose (a business-visible
matching rule) and cheap enough after paging.

## Not done here
No screen calls this list with `paged=true` yet (frontend stage). The unpaged call is not optimised further: it still tracks every entity.
