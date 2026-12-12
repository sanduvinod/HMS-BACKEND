<#
.SYNOPSIS
    Starts Galen HMS on this PC: the portable PostgreSQL database, the API and the UI.

.DESCRIPTION
    Local development only. Each part that is already running is left alone.
      1. PostgreSQL from D:\hms-backend\.tools (port 55432, database hms_local).
      2. The API on http://localhost:5080, in its own window (close the window to stop it).
         Built first if no release build exists, or when -Build is given.
      3. The UI on http://localhost:4310, in its own window (close the window to stop it).
    Passwords and keys are read from files in .tools inside each window; they never appear on a
    command line or in this script.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File D:\hms-backend\scripts\start-local.ps1
    powershell -ExecutionPolicy Bypass -File D:\hms-backend\scripts\start-local.ps1 -Build
#>
param(
    [switch]$Build,
    [string]$UiFolder = 'D:\hms-ui\Galen-HMS'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$tools = Join-Path $root '.tools'
$pgBin = Join-Path $tools 'pgsql\bin'
$apiDll = Join-Path $root 'bin\Release\net8.0\HMS.API.dll'

function Test-Port([int]$port) {
    [bool](Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue)
}

function Wait-Port([int]$port, [string]$name, [int]$seconds) {
    for ($i = 0; $i -lt $seconds; $i++) {
        if (Test-Port $port) { Write-Host "  $name is ready." -ForegroundColor Green; return $true }
        Start-Sleep -Seconds 1
    }
    Write-Host "  $name did not start within $seconds seconds. Check its window or log." -ForegroundColor Red
    return $false
}

foreach ($f in 'hms-app.pw', 'jwt.secret', 'superadmin.pw') {
    if (-not (Test-Path (Join-Path $tools $f))) { throw "Missing $tools\$f. The local setup files are needed to run the API." }
}

# 1. Database
Write-Host '1. PostgreSQL'
$pgPort = 5432
$dbName = 'HMS_local'
$pgUser = 'postgres'
$pgPass = 'root'

if (Test-Port 5432) {
    Write-Host '  PostgreSQL 17 on standard port 5432 is running.' -ForegroundColor Green
    $pgPort = 5432
} elseif (Test-Port 55432) {
    Write-Host '  PostgreSQL on port 55432 is running.' -ForegroundColor Green
    $pgPort = 55432
    $pgUser = 'hms_app'
    if (Test-Path "$tools\hms-app.pw") { $pgPass = (Get-Content "$tools\hms-app.pw" -Raw).Trim() }
} else {
    if (Test-Path $pgBin) {
        Start-Process -FilePath (Join-Path $pgBin 'pg_ctl.exe') -WindowStyle Hidden `
            -ArgumentList @('-D', (Join-Path $tools 'data'), '-l', (Join-Path $tools 'pg.log'), 'start')
        if (Wait-Port 55432 'PostgreSQL' 30) {
            $pgPort = 55432
            $pgUser = 'hms_app'
            if (Test-Path "$tools\hms-app.pw") { $pgPass = (Get-Content "$tools\hms-app.pw" -Raw).Trim() }
        }
    }
}

# 2. API
Write-Host '2. API (http://localhost:5080)'
if (Test-Port 5080) {
    Write-Host '  Already running.' -ForegroundColor Green
} else {
    if ($Build -or -not (Test-Path $apiDll)) {
        Write-Host '  Building the API (release)...'
        $env:DOTNET_ROLL_FORWARD = 'Major'
        & dotnet build (Join-Path $root 'HMS.API.csproj') -c Release --nologo -v q
        if ($LASTEXITCODE -ne 0) { throw 'The API build failed.' }
    }
    $connStr = if ([string]::IsNullOrWhiteSpace($env:HMS_DB_CONNECTION)) {
        "Host=localhost;Port=$pgPort;Database=$dbName;Username=$pgUser;Password=$pgPass"
    } else {
        $env:HMS_DB_CONNECTION
    }
    $apiCommand = @"
`$host.UI.RawUI.WindowTitle = 'Galen HMS API (close to stop)'
Set-Location '$root'
`$env:DOTNET_ROLL_FORWARD = 'Major'
`$env:ASPNETCORE_ENVIRONMENT = 'Development'
`$env:ASPNETCORE_URLS = 'http://localhost:5080'
`$env:ConnectionStrings__DefaultConnection = '$connStr'
dotnet '$apiDll'
"@
    Start-Process powershell -ArgumentList @('-NoExit', '-NoProfile', '-Command', $apiCommand)
    if (-not (Wait-Port 5080 'API' 60)) { exit 1 }
}

# 3. UI
Write-Host '3. UI (http://localhost:4310)'
if (Test-Port 4310) {
    Write-Host '  Already running.' -ForegroundColor Green
} else {
    if (-not (Test-Path (Join-Path $UiFolder 'node_modules'))) { throw "No node_modules in $UiFolder. Run 'npm ci' there once first." }
    $uiCommand = @"
`$host.UI.RawUI.WindowTitle = 'Galen HMS UI (close to stop)'
Set-Location '$UiFolder'
npx ng serve --port 4310
"@
    Start-Process powershell -ArgumentList @('-NoExit', '-NoProfile', '-Command', $uiCommand)
    if (-not (Wait-Port 4310 'UI' 120)) { exit 1 }
}

Write-Host ''
Write-Host 'Galen HMS is running. Open http://localhost:4310 in your browser.' -ForegroundColor Cyan
Write-Host "pgAdmin: connected to PostgreSQL on port $pgPort, database $dbName." -ForegroundColor Green
