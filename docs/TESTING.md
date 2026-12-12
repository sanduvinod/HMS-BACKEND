# Running the tests

`HMS.Tests` runs the real API in-process against a **throwaway PostgreSQL database** named `hms_test_<random>`. The database is
created at the start of the run and dropped at the end. The tests refuse to run unless the server is on this machine.
Never point them at a real database: composite foreign keys, `ON CONFLICT`, row locks and `lower()` indexes are PostgreSQL
features, so SQLite or in-memory databases would give false confidence.

## One-time: a separate test server
The portable PostgreSQL in `.tools/pgsql` is used for a second cluster that never touches your development database.

```powershell
$bin = '.tools\pgsql\bin'; $data = '.tools\testpg-data'
& "$bin\initdb.exe" -D $data -U postgres -A trust -E UTF8 --locale=C
Start-Process "$bin\pg_ctl.exe" -ArgumentList 'start','-D',$data,'-l','.tools\testpg.log','-w','-o','"-p 55433"' -WindowStyle Hidden
```

Trust authentication is only safe because this cluster listens on localhost and holds no real data.
Use another server by setting `HMS_TEST_POSTGRES` (for example `Host=localhost;Port=5432;Username=postgres;Password=...`).

## Run
```powershell
dotnet test HMS.Tests\HMS.Tests.csproj -c Release
```
Use `-c Release` when the development API is running: it locks the Debug build output.

## What is covered
- `TenantIsolationTests`: hospital A against hospital B (reads, writes, lists, forged claims and headers, platform API, and a scan of every GET route).
- `CharacterizationTests`: today's sign-in and revocation behaviour, kept stable while the access-snapshot cache and username index are built.
- `ArchitectureTests`: every tenant table is filtered, and the places that switch the filter off are reviewed (see `IGNORE_QUERY_FILTERS_AUDIT.md`).
- `HealthTests`: probes answer without sign-in with only a status; readiness fails when the database is unreachable or migrations are pending, without leaking details.
- `UsernameIndexTests`: the case-insensitive username/email indexes exist and are used, the database refuses names differing only by case, and the migration stops safely on existing duplicates.
- `MigrationTests`: concurrent `migrate` runs, and Production start-up that verifies (never changes) the schema and seeds once under concurrent starts.
- `AccessSnapshotTests`: live revocation (role permission removed, role taken away or deleted, staff deactivated, password reset, forced password change) takes effect on the next request with the snapshot cache on; cached and uncached loads give identical snapshots (hospital staff, hospital admin, platform admin); the subscription expiry follows the clock on every load; invalidation scope; and the measured query count of one access check (5 uncached, 2 warm).
- `NursingPagingTests`: pages of entries and tasks together equal the whole list (no repeats or gaps, ties included), filters, page-size cap, plain-array default unchanged, other hospitals never leak (same admission id), and the new indexes are usable by the paged queries.
- `PatientListCountsTests`: patient list counts equal the original separate queries.
