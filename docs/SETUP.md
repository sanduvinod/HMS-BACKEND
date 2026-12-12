# Setting up Galen HMS

Two parts: the API (`hms-backend`, ASP.NET Core 8, PostgreSQL 16) and the UI (`hms-ui/Galen-HMS`, Angular 22). The steps below are for a new installation. Upgrading an existing database is covered in [DATABASE_SETUP.md](DATABASE_SETUP.md).

## What you need
- .NET SDK 8 or later. This code was built and tested with SDK 10.0.401, running the net8.0 build with `DOTNET_ROLL_FORWARD=Major` because no .NET 8 runtime was installed.
- PostgreSQL 16.
- Node.js 24 and npm. Tested with Node 24.21.0 and Angular CLI 22.2.4.
- PowerShell, for `scripts/setup-database.ps1`.

## Quick start on this development PC

The portable PostgreSQL in `.tools` (port 55432, database `hms_local`) holds the local data. To start the database, the API and the UI together:

```
powershell -ExecutionPolicy Bypass -File D:\hms-backend\scripts\start-local.ps1
```

The API and the UI each open in their own window; close a window to stop that part. Add `-Build` to rebuild the API first. To stop everything (data is kept):

```
powershell -ExecutionPolicy Bypass -File D:\hms-backend\scripts\stop-local.ps1
```

To browse the data in pgAdmin 4, register a server with host `localhost`, port `55432`, maintenance database `hms_local`, and the `postgres` user; its password is in `.tools\pg-superuser.pw`.

## 1. Database
Follow [DATABASE_SETUP.md](DATABASE_SETUP.md). In short:

```
dotnet build HMS.sln -c Release
$env:PGPASSWORD = "<postgres admin password>"
$env:HMS_OWNER_PASSWORD = "<new owner password, 16+ chars>"
$env:HMS_APP_PASSWORD = "<new runtime password, 16+ chars>"
./scripts/setup-database.ps1 -DbHost localhost -Port 5432 -Database galen_hms
```

The script refuses to touch a database that already exists, and it never drops anything.

## 2. API settings
Give these settings to the API as environment variables or from a secret store. Never put them in `appsettings.json` or any other file in the repository.

| Setting | Value |
|---|---|
| `ConnectionStrings__DefaultConnection` | `Host=…;Port=5432;Database=galen_hms;Username=hms_app;Password=<runtime password>` |
| `Jwt__Secret` | Random, at least 32 bytes |
| `Bootstrap__SuperAdminPassword` | First start only: creates the `superadmin` platform account, which must change its password at first sign-in. At least 12 characters |
| `AWS__UseS3`, `AWS__BucketName`, `AWS__Region` | Enable private S3 storage. On EC2, the API uses its instance role; do not configure long-lived access keys. Keep the bucket private and require TLS. When S3 is disabled, local development uses `wwwroot/uploads`. |
| `AWS__AccessKey`, `AWS__SecretKey` | Optional local-development credentials only. Production should use the EC2 instance role. |
| `ASPNETCORE_URLS` | For example `http://localhost:5080` |

## 3. Run the API

```
dotnet HMS.API/bin/Release/net8.0/HMS.API.dll
```

Access cache: `Access:SnapshotCacheSeconds` (default 60, `0` turns it off). Roles, permissions, department and menu of a signed-in hospital user are kept in memory per server for that long; the account, security stamp, hospital status and subscription are checked on every request, so sign-out, suspension and expiry are immediate. Role and user changes made through the application clear the hospital's entries at once on that server. With several API servers a role change can take up to this many seconds to reach the others.

Health probes (no sign-in, status word only): `/health/live` (process is up) and `/health/ready` (database reachable, no pending migration, cached for 5 s). Keep them off the public internet (reverse proxy or network rule).

At start-up the API refuses to run if a migration is pending. It syncs the permission catalogue, and every system role (Hospital Administrator) receives any permission added since. It creates the platform administrator if it is missing.

## 4. First sign-in and a hospital
1. Sign in as `superadmin` with the bootstrap password, then choose a new password.
2. Create a hospital and its subscription. Use the Super Admin endpoints, listed under `superadmin` in [API_ENDPOINTS.md](API_ENDPOINTS.md); the UI has no Super Admin screen.
3. Creating a hospital creates its Hospital Administrator login with a temporary password, which must be changed at first sign-in.
4. That administrator signs in to the UI and adds roles, staff logins, doctors, wards and beds from the UI.

## 5. Run the UI

```
cd Galen-HMS
npm ci
npx ng serve --port 4310
```

`proxy.conf.json` sends `/api` and `/hubs` to `http://localhost:5080`. For production, run `npx ng build`. The output in `dist/hms` must be served from the same origin as the API, or behind a reverse proxy that forwards `/api` and `/hubs`.

## 6. Tests
- API: set `HMS_TEST_POSTGRES` to an administrator connection string without a database name, then run `dotnet test HMS.sln`. Each run creates its own `hms_test_*` database, applies every migration and drops only that database.
- UI: `npx ng build`, then run each file in `tests/` with node (`node tests/<name>.test.cjs`), or use the `test:*` scripts in `package.json`.

Results of the last run are in [TEST_RESULTS.md](TEST_RESULTS.md).
