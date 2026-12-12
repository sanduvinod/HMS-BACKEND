# Galen HMS documentation

| Document | What it covers |
|---|---|
| [SETUP.md](SETUP.md) | Installing and running the API and the UI |
| [DATABASE_SETUP.md](DATABASE_SETUP.md) | Creating or upgrading the PostgreSQL database safely |
| [TABLES.md](TABLES.md) | Every database table and what it holds |
| [API_ENDPOINTS.md](API_ENDPOINTS.md) | Every API endpoint and the permission it needs |
| [UI_API_DB_MAP.md](UI_API_DB_MAP.md) | Each screen → API store → endpoints → tables |
| [TEST_RESULTS.md](TEST_RESULTS.md) | The last test run, test by test |
| [OPEN_ISSUES.md](OPEN_ISSUES.md) | Known gaps and blockers |
| [archive/](archive/) | Review notes on the code as received (outdated) |

## Project layout

```
HMS.sln
HMS.API/                  the whole backend, one project
  Program.cs, appsettings.json
  Controllers/            API endpoints (HMS.API.Controllers)
  Hubs/                   SignalR (HMS.API.Hubs)
  Security/               permission checks and gates (HMS.API.Security, HMS.Application.Security)
  Services/               business services (HMS.Application.Services), file storage and tokens (HMS.Infrastructure.Services)
  DTOs/                   request and response shapes (HMS.Application.DTOs)
  Entities/               database entities (HMS.Domain.Entities)
  Common/                 shared helpers and interfaces (HMS.Application.Common, HMS.Domain.Common)
  Infrastructure/
    Persistence/          EF Core DbContext and tenant rules (HMS.Infrastructure.Persistence)
    Migrations/           database migrations
HMS.Tests/                unit, architecture and PostgreSQL integration tests
scripts/                  database setup
docs/
```

Each file's namespace says which layer it belongs to, whatever folder it is in. `ArchitectureTests.Layers_reference_only_inward` checks by namespace that Domain code uses no other layer, EF Core or ASP.NET code; that Application code uses no ASP.NET, Npgsql, Infrastructure or API code; and that Infrastructure code does not use the API.

Migrations: `dotnet ef migrations add <Name> -p HMS.API -s HMS.API` (the output goes to `HMS.API/Infrastructure/Migrations`).
