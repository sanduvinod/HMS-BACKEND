<#
.SYNOPSIS
  Creates the Galen HMS PostgreSQL database and its two accounts, then applies EF Core migrations.

.DESCRIPTION
  New installation (default):
    1. Creates the schema-owner role (runs migrations) and the runtime role (used by the API) if missing.
    2. Creates the database owned by the schema owner. If the database already exists the script
       stops without changing anything - it never drops, recreates or overwrites a database.
    3. Locks the database down: no PUBLIC access, runtime role gets CONNECT and data access only
       (SELECT/INSERT/UPDATE/DELETE, sequence use). It cannot create, alter or drop tables.
    4. Applies all migrations through `HMS.API migrate` with the owner account.

  -Upgrade: only applies new migrations to an existing database and refreshes runtime grants.

  Secrets are read from environment variables, never from parameters or source files:
    PGPASSWORD           password of the PostgreSQL administrator (-AdminUser)
    HMS_OWNER_PASSWORD   password for the schema-owner role (used only when the role is created)
    HMS_APP_PASSWORD     password for the runtime role (used only when the role is created)

.EXAMPLE
  $env:PGPASSWORD = '<admin password>'; $env:HMS_OWNER_PASSWORD = '<new>'; $env:HMS_APP_PASSWORD = '<new>'
  ./scripts/setup-database.ps1 -DbHost localhost -Port 5432 -Database galen_hms
#>
[CmdletBinding()]
param(
    [string]$DbHost = 'localhost',
    [int]$Port = 5432,
    [string]$AdminUser = 'postgres',
    [Parameter(Mandatory = $true)][ValidatePattern('^[a-z][a-z0-9_]{1,62}$')][string]$Database,
    [ValidatePattern('^[a-z][a-z0-9_]{1,62}$')][string]$OwnerRole = 'hms_owner',
    [ValidatePattern('^[a-z][a-z0-9_]{1,62}$')][string]$AppRole = 'hms_app',
    [string]$Psql = 'psql',
    [string]$ApiDll = (Join-Path $PSScriptRoot '..\bin\Release\net8.0\HMS.API.dll'),
    [switch]$Upgrade
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Require-Env([string]$name) {
    $value = [Environment]::GetEnvironmentVariable($name)
    if ([string]::IsNullOrWhiteSpace($value)) { throw "Environment variable $name is not set." }
    return $value
}

function Invoke-Psql([string]$db, [string]$sql, [hashtable]$vars = @{}) {
    $psqlArgs = @('-h', $DbHost, '-p', $Port, '-U', $AdminUser, '-d', $db, '-v', 'ON_ERROR_STOP=1', '-X', '-q', '-tA')
    foreach ($k in $vars.Keys) { $psqlArgs += @('-v', "$k=$($vars[$k])") }
    $out = $sql | & $Psql @psqlArgs
    if ($LASTEXITCODE -ne 0) { throw "psql failed (exit $LASTEXITCODE) on database '$db'." }
    return $out
}

function Quote-Literal([string]$value) { "'" + $value.Replace("'", "''") + "'" }

$null = Require-Env 'PGPASSWORD'
if (-not (Test-Path $ApiDll)) { throw "API build not found at $ApiDll. Run: dotnet build HMS.sln -c Release" }

$dbExists = (Invoke-Psql 'postgres' "SELECT count(*) FROM pg_database WHERE datname = :'db';" @{ db = $Database }).Trim() -eq '1'

if ($Upgrade) {
    if (-not $dbExists) { throw "Database '$Database' does not exist. Run without -Upgrade to create it." }
    Write-Host "Upgrading existing database '$Database' (data is kept)."
}
else {
    if ($dbExists) {
        throw "Database '$Database' already exists. Nothing was changed. Use -Upgrade to apply new migrations to it."
    }

    foreach ($role in @(@{ Name = $OwnerRole; Env = 'HMS_OWNER_PASSWORD' }, @{ Name = $AppRole; Env = 'HMS_APP_PASSWORD' })) {
        $exists = (Invoke-Psql 'postgres' "SELECT count(*) FROM pg_roles WHERE rolname = :'r';" @{ r = $role.Name }).Trim() -eq '1'
        if ($exists) {
            Write-Host "Role $($role.Name) already exists - password left unchanged."
        }
        else {
            $password = Require-Env $role.Env
            if ($password.Length -lt 16) { throw "$($role.Env) must be at least 16 characters." }
            Invoke-Psql 'postgres' ("CREATE ROLE ""$($role.Name)"" LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE PASSWORD " + (Quote-Literal $password) + ";") | Out-Null
            Write-Host "Created role $($role.Name)."
        }
    }

    Invoke-Psql 'postgres' "CREATE DATABASE ""$Database"" OWNER ""$OwnerRole"" ENCODING 'UTF8' TEMPLATE template0;" | Out-Null
    Write-Host "Created database $Database owned by $OwnerRole."

    Invoke-Psql $Database @"
REVOKE ALL ON DATABASE "$Database" FROM PUBLIC;
GRANT CONNECT, TEMPORARY ON DATABASE "$Database" TO "$OwnerRole";
GRANT CONNECT ON DATABASE "$Database" TO "$AppRole";
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
ALTER SCHEMA public OWNER TO "$OwnerRole";
GRANT USAGE ON SCHEMA public TO "$AppRole";
ALTER DEFAULT PRIVILEGES FOR ROLE "$OwnerRole" IN SCHEMA public GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO "$AppRole";
ALTER DEFAULT PRIVILEGES FOR ROLE "$OwnerRole" IN SCHEMA public GRANT USAGE, SELECT ON SEQUENCES TO "$AppRole";
"@ | Out-Null
    Write-Host "Locked down database privileges."
}

# Migrations run as the schema owner. The owner password is needed here for both modes.
$ownerPassword = Require-Env 'HMS_OWNER_PASSWORD'
$env:HMS_MIGRATIONS_CONNECTION = "Host=$DbHost;Port=$Port;Database=$Database;Username=$OwnerRole;Password=$ownerPassword"
try {
    if (-not $env:DOTNET_ROLL_FORWARD) { $env:DOTNET_ROLL_FORWARD = 'Major' }
    & dotnet $ApiDll migrate
    if ($LASTEXITCODE -ne 0) { throw "Migration failed (exit $LASTEXITCODE)." }
}
finally {
    Remove-Item Env:HMS_MIGRATIONS_CONNECTION -ErrorAction SilentlyContinue
}

# Re-assert runtime grants on everything that exists now (covers objects from older migrations).
Invoke-Psql $Database @"
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO "$AppRole";
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO "$AppRole";
REVOKE INSERT, UPDATE, DELETE ON TABLE "__EFMigrationsHistory" FROM "$AppRole";
"@ | Out-Null

Write-Host "Done. Start the API with ConnectionStrings__DefaultConnection using role $AppRole."
