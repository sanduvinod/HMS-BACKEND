# Prints one JSON line every $Interval seconds with CPU % (of the whole machine) and memory of: the HMS API processes, PostgreSQL, and this machine overall.
param([int]$Interval = 2)
$cores = [Environment]::ProcessorCount
function Snap {
  $api = @(Get-CimInstance Win32_Process -Filter "Name='dotnet.exe'" | Where-Object { $_.CommandLine -match 'HMS\.API\.dll' } | ForEach-Object { Get-Process -Id $_.ProcessId -ErrorAction SilentlyContinue })
  $pg = @(Get-Process -Name postgres -ErrorAction SilentlyContinue)
  $node = @(Get-Process -Name node -ErrorAction SilentlyContinue)
  [pscustomobject]@{
    t = [DateTime]::UtcNow
    apiCpu = ($api | ForEach-Object { $_.TotalProcessorTime.TotalSeconds } | Measure-Object -Sum).Sum
    apiMem = ($api | ForEach-Object { $_.WorkingSet64 } | Measure-Object -Sum).Sum
    pgCpu = ($pg | ForEach-Object { $_.TotalProcessorTime.TotalSeconds } | Measure-Object -Sum).Sum
    pgMem = ($pg | ForEach-Object { $_.WorkingSet64 } | Measure-Object -Sum).Sum
    nodeCpu = ($node | ForEach-Object { $_.TotalProcessorTime.TotalSeconds } | Measure-Object -Sum).Sum
    apiThreads = ($api | ForEach-Object { $_.Threads.Count } | Measure-Object -Sum).Sum
  }
}
$prev = Snap
while ($true) {
  Start-Sleep -Seconds $Interval
  $now = Snap
  $dt = ($now.t - $prev.t).TotalSeconds
  $os = Get-CimInstance Win32_OperatingSystem
  $line = [ordered]@{
    ts = $now.t.ToString('o')
    apiCpuPct = [math]::Round(($now.apiCpu - $prev.apiCpu) / $dt / $cores * 100, 1)
    pgCpuPct = [math]::Round(($now.pgCpu - $prev.pgCpu) / $dt / $cores * 100, 1)
    nodeCpuPct = [math]::Round(($now.nodeCpu - $prev.nodeCpu) / $dt / $cores * 100, 1)
    apiMemMB = [math]::Round($now.apiMem / 1MB)
    pgMemMB = [math]::Round($now.pgMem / 1MB)
    apiThreads = $now.apiThreads
    freeMemMB = [math]::Round($os.FreePhysicalMemory / 1KB)
  }
  $line | ConvertTo-Json -Compress
  $prev = $now
}
