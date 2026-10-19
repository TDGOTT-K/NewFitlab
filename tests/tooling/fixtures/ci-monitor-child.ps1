param(
  [ValidateSet('Workload', 'Sample', 'Stall', 'Unavailable', 'MissingDisk', 'Stale', 'Error', 'CProtection', 'Offset')]
  [string]$Mode,
  [string]$OutputDirectory,
  [switch]$SkipProcessInventory,
  [int]$DelaySeconds = 0,
  [int]$NativeExit = 0,
  [switch]$WriteMarkers,
  [string]$WaitForPath,
  [switch]$FailDuringObservation
)

if ($Mode -eq 'Workload') {
  if ($WaitForPath) {
    $wait = [Diagnostics.Stopwatch]::StartNew()
    while (!(Test-Path -LiteralPath $WaitForPath) -and $wait.Elapsed.TotalSeconds -lt 3) {
      Start-Sleep -Milliseconds 10
    }
    if (!(Test-Path -LiteralPath $WaitForPath)) { exit 19 }
  }
  if ($WriteMarkers) {
    Write-Output "synthetic stdout $env:CI_SERIAL_FIXTURE"
    [Console]::Error.WriteLine('synthetic stderr')
  }
  Start-Sleep -Seconds $DelaySeconds; exit $NativeExit
}
if ($Mode -eq 'Stall') { Start-Sleep -Seconds 20; exit 0 }
if ($Mode -eq 'Error') { Write-Error 'Synthetic collector native failure.'; exit 13 }
# Synthetic payload only. Never collect CIM, foreign identities or real resource values.
New-Item -ItemType Directory -Path $OutputDirectory | Out-Null
if ($FailDuringObservation -and (Split-Path $OutputDirectory -Leaf) -like 'sample-*') {
  Write-Error 'Synthetic naturally completed observer failure.'; exit 13
}
if ($DelaySeconds) { Start-Sleep -Seconds $DelaySeconds }
$io = @('C:', 'D:' | ForEach-Object {
  [ordered]@{
    Name = $_; PercentDiskTime = 0; PercentIdleTime = 100; CurrentDiskQueueLength = 0
    AvgDiskQueueLength = 0; DiskBytesPersec = 0; DiskReadBytesPersec = 0; DiskWriteBytesPersec = 0
    DiskReadsPersec = 0; DiskWritesPersec = 0; DiskTransfersPersec = 0; unavailable_fields = @{}
  }
})
if ($Mode -eq 'MissingDisk') {
  $io[0].DiskBytesPersec = $null
  $io[0].unavailable_fields.DiskBytesPersec = 'Synthetic provider field unavailable.'
}
[ordered]@{
  captured_utc = if ($Mode -eq 'Offset') { [DateTimeOffset]::UtcNow.ToOffset([TimeSpan]::FromHours(8)).ToString('o') }
  elseif ($Mode -eq 'Stale') { [DateTime]::UtcNow.AddSeconds(-31).ToString('o') } else {
    [DateTime]::UtcNow.ToString('o')
  }
  cpu_load_percent = 1; available_memory_bytes = 1024; committed_memory_bytes = 2048
  commit_limit_bytes = 4096; commit_margin_bytes = 2048; pages_input_per_sec = 0; pages_output_per_sec = 0
  pagefiles_bytes = @(@{ name = 'C:\pagefile.sys'; allocated_bytes = 1024; used_bytes = 512 })
  drive_availability = @{
    'C:' = @{ free_space_bytes = 1000000000; io_unavailable_reason = $null }
    'D:' = @{ free_space_bytes = 1000000000; io_unavailable_reason = $null }
  }
  resource_samples = @{
    disk_io = @{
      source_class = 'Win32_PerfFormattedData_PerfDisk_LogicalDisk'; instances = $io; unavailable_reason = $null
      field_units = @{
        Name = 'instance'; PercentDiskTime = 'percent (may exceed 100)'; PercentIdleTime = 'percent'
        CurrentDiskQueueLength = 'outstanding requests'; AvgDiskQueueLength = 'requests (provider precision)'
        DiskBytesPersec = 'bytes/second'; DiskReadBytesPersec = 'bytes/second'; DiskWriteBytesPersec = 'bytes/second'
        DiskReadsPersec = 'reads/second'; DiskWritesPersec = 'writes/second'; DiskTransfersPersec = 'transfers/second'
      }
    }
  }
  collection_errors = @()
  synthetic = $true
  unavailable_reason = if ($Mode -eq 'Unavailable') { 'Synthetic field unavailable.' } else { $null }
} | ForEach-Object {
  if ($Mode -eq 'Unavailable') { $_.available_memory_bytes = $null }
  if ($Mode -eq 'CProtection') { $_.drive_availability.'C:'.free_space_bytes -= 104857601 }
  $_ | ConvertTo-Json -Depth 5
} | Out-File -LiteralPath (Join-Path $OutputDirectory 'host-synthetic.json') -Encoding utf8 -NoClobber
