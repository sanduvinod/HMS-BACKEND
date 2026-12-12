<#
.SYNOPSIS  Starts one HMS API instance for load testing against a SCRATCH database (never a real one).
.EXAMPLE   .\start-api.ps1 -Port 5101 -Database hms_load -MaxPool 30
           .\start-api.ps1 -Port 5102 -Database hms_load -MaxPool 30      # a second instance on the same database
Prerequisites: the database exists and was migrated with `HMS.API migrate` (see README.md in this folder).
#>
param(
  [int]$Port = 5101,
  [string]$Database = 'hms_load',
  [string]$PgHost = 'localhost',
  [int]$PgPort = 55433,
  [string]$PgUser = 'postgres',
  [int]$MaxPool = 30,
  [int]$MaxConcurrent = 0,   # Overload:MaxConcurrentRequests (0 = off)
  [int]$Queue = 0,           # Overload:QueueLimit (0 = same as MaxConcurrent)
  [string]$Publish = (Join-Path $PSScriptRoot '..\..\.tools\loadapi'),
  [string]$Log
)
if ($Database -notmatch '^hms_(load|test)') { throw "Refusing to start against '$Database': load tests only run on a scratch database named hms_load* / hms_test*." }
if ($PgHost -notin 'localhost','127.0.0.1') { throw 'Load tests only run against a local PostgreSQL.' }
if (-not $Log) { $Log = Join-Path $PSScriptRoot "..\..\.tools\load-api-$Port.log" }
$env:ASPNETCORE_URLS = "http://127.0.0.1:$Port"
$env:ASPNETCORE_ENVIRONMENT = 'Production'
$env:ConnectionStrings__DefaultConnection = "Host=$PgHost;Port=$PgPort;Database=$Database;Username=$PgUser"
$env:Database__MaxPoolSize = "$MaxPool"
if ($MaxConcurrent -gt 0) { $env:Overload__MaxConcurrentRequests = "$MaxConcurrent"; if ($Queue -gt 0) { $env:Overload__QueueLimit = "$Queue" } }
# One fixed scratch-only signing key so several instances accept each other's tokens. Never reuse it anywhere real.
$env:Jwt__Secret = 'load-test-scratch-signing-key-not-a-secret-0123456789abcdef0123456789abcdef'
$env:Bootstrap__SuperAdminPassword = 'Load-Test-Passw0rd!'
$env:RateLimit__AuthPerMinute = '100000'     # the per-address sign-in limit would reject a single load generator
$env:Email__DevLogOnly = 'true'
$env:Logging__LogLevel__Default = 'Warning'
$env:Logging__LogLevel__Microsoft = 'Warning'
Set-Location $Publish
dotnet HMS.API.dll *> $Log
