<#
.SYNOPSIS
    Stops Galen HMS on this PC: the UI, the API and the portable PostgreSQL database.

.DESCRIPTION
    Local development only. Stops whatever is listening on ports 4310 (UI) and 5080 (API), then shuts
    PostgreSQL down cleanly with pg_ctl (data is kept). Nothing is deleted.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File D:\hms-backend\scripts\stop-local.ps1
#>
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$tools = Join-Path $root '.tools'

foreach ($part in @(@{ Port = 4310; Name = 'UI' }, @{ Port = 5080; Name = 'API' })) {
    $owners = Get-NetTCPConnection -State Listen -LocalPort $part.Port -ErrorAction SilentlyContinue | Select-Object -ExpandProperty OwningProcess -Unique
    if (-not $owners) { Write-Host "$($part.Name): not running."; continue }
    foreach ($id in $owners) { Stop-Process -Id $id -Force -ErrorAction SilentlyContinue }
    Write-Host "$($part.Name): stopped."
}

if (Get-NetTCPConnection -State Listen -LocalPort 55432 -ErrorAction SilentlyContinue) {
    & (Join-Path $tools 'pgsql\bin\pg_ctl.exe') -D (Join-Path $tools 'data') stop -m fast | Out-Null
    Write-Host 'PostgreSQL: stopped (data kept).'
} else {
    Write-Host 'PostgreSQL: not running.'
}
