# Database setup

Galen HMS uses PostgreSQL 16 with two accounts:

| Account | Default name | Used by | Rights |
|---|---|---|---|
| Schema owner | `hms_owner` | `scripts/setup-database.ps1` (migrations only) | Owns the database and every table |
| Runtime | `hms_app` | The API | Connect, read/write rows, use sequences. Cannot create, alter or drop tables, or edit migration history |

## New installation

1. Build the API first:

   ```
   dotnet build HMS.sln -c Release
   ```

2. Set three environment variables. Never put these passwords in files under source control.
   - `PGPASSWORD`: the PostgreSQL administrator's password.
   - `HMS_OWNER_PASSWORD`: a new password for the schema owner, at least 16 characters.
   - `HMS_APP_PASSWORD`: a new password for the runtime account, at least 16 characters.

3. Run the setup script:

   ```
   ./scripts/setup-database.ps1 -DbHost <host> -Port 5432 -Database galen_hms
   ```

The script creates both roles if they are missing. A role that already exists keeps its password. It then creates the database, removes PUBLIC access, grants the runtime role data access only, and applies every migration.

**If the database already exists, the script stops and changes nothing.** It never drops, recreates or overwrites a database, and never uses `EnsureCreated`.

## Applying new migrations to an existing database

```
./scripts/setup-database.ps1 -DbHost <host> -Port 5432 -Database galen_hms -Upgrade
```

This needs `PGPASSWORD` and `HMS_OWNER_PASSWORD`. Existing data is kept, and only pending migrations run.

## Starting the API

Set these settings through environment variables or a secret store:

| Setting | Value |
|---|---|
| `ConnectionStrings__DefaultConnection` | `Host=<host>;Port=5432;Database=galen_hms;Username=hms_app;Password=<runtime password>` |
| `Jwt__Secret` | A random value of at least 32 bytes |
| `Bootstrap__SuperAdminPassword` | Needed only for the very first start, which creates the `superadmin` platform account (must change password at first sign-in). At least 12 characters |

On start-up the API checks that no migration is pending and refuses to run if one is. It never migrates with the runtime account. It also syncs the permission catalogue and creates the platform administrator if it is missing.

`Database:ApplyMigrationsOnStartup` defaults to off (on only in the Development environment, where the API connects as the owner). Do not enable it in production.

### Deploy order
1. Back up the database.
2. Run `HMS.API migrate` with the owner credentials (`HMS_MIGRATIONS_CONNECTION`). It applies pending migrations and syncs the permission catalogue and navigation menu.
3. Deploy and start the new API build. It only verifies the schema.
4. Wait for `/health/ready` to answer `Healthy` before sending traffic.

`migrate` and start-up seeding hold a PostgreSQL advisory lock (`pg_try_advisory_lock`, polled for up to 15 minutes), so two instances starting or migrating together run the work one at a time. A waiting instance never blocks index builds.

## Migration baseline

The project's 51 earlier migrations were replaced by one baseline migration, `20261208171421_Baseline`, which creates the whole schema. New and empty databases simply run it.

A database built by the old migrations has the same schema, so `HMS.API migrate` (and Development start-up) switches its `__EFMigrationsHistory` to the baseline row in one transaction. No table or data is changed. It does this only when **all 51** old migrations are recorded and the schema matches the model (tables, columns, indexes, constraints, extensions). Otherwise it stops with a message and changes nothing. A database that is behind the last old migration (`20261209020000_BilledDiagnosticOrders`) must first be brought up to it with the release that still has the old migrations (kept in `backups/old-migrations-before-baseline.tgz`). The runtime account `hms_app` cannot edit history, so for production run `HMS.API migrate` once with the owner account.

New migrations are created as usual (`dotnet ef migrations add <Name>`); they sit after the baseline.

## What the schema enforces

- **Tenant keys:** every reference between hospital-owned rows is a composite foreign key, `(HospitalId, XId)` → `X(HospitalId, Id)`. PostgreSQL rejects a link to another hospital's patient, doctor, bed, admission and so on, even if application code missed a check.
- **No cascading deletes:** deleting a hospital, patient, admission or invoice is refused while dependent rows exist. The application soft-deletes records instead, and clinical and financial history is never removed.
- **Numbering:** human-readable numbers (UHID, invoice, receipt, admission, prescription, order, token and the various codes) come from `NumberSequences`, one atomically incremented counter per hospital. Each number also has a unique index per hospital. Records are always identified by their Guid; the numbers are display codes only.

## Running the tests

The integration tests start the real API and run it against a real PostgreSQL server. They need an administrator connection string *without* a database name:

```
HMS_TEST_POSTGRES="Host=localhost;Port=5432;Username=postgres;Password=<admin password>" dotnet test HMS.sln
```

Each run works like this:

- It creates a new database named `hms_test_<random>` and applies every migration to it, so each run is also a fresh-install check.
- At the end it drops only the databases it created itself.

If `HMS_TEST_POSTGRES` is not set, the integration tests fail with a clear message instead of being skipped. To run only the tests that need no database:

```
dotnet test HMS.sln --filter "Category!=Integration"
```
