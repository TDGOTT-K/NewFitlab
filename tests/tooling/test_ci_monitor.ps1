param([Parameter(Mandatory)][string]$OutputDirectory, [switch]$ReviewCases)
$ErrorActionPreference = 'Stop'
$monitor = Join-Path $PSScriptRoot '../../tools/ci-monitor.ps1'
$fixture = Join-Path $PSScriptRoot 'fixtures/ci-monitor-child.ps1'
$sessionClock = [Diagnostics.Stopwatch]::StartNew()
$known = [Collections.Generic.List[Diagnostics.Process]]::new()
New-Item -ItemType Directory -Path $OutputDirectory -ErrorAction Stop | Out-Null

function Start-TestWorkload([int]$Seconds, [int]$NativeExit) {
  $info = [Diagnostics.ProcessStartInfo]::new()
  $info.FileName = [Environment]::ProcessPath
  $info.UseShellExecute = $false
  $info.CreateNoWindow = $true
  foreach ($argument in @('-NoProfile', '-NonInteractive', '-File', $fixture, '-Mode', 'Workload',
      '-DelaySeconds', "$Seconds", '-NativeExit', "$NativeExit")) { $info.ArgumentList.Add($argument) }
  $process = [Diagnostics.Process]::new()
  $process.StartInfo = $info
  $null = $process.Start()
  $null = $process.Handle
  $known.Add($process)
  $process
}

try {
  if ($ReviewCases) {
    $blockedPath = Join-Path $OutputDirectory 'existing-file'
    'Synthetic directory failure fixture.' | Out-File -LiteralPath $blockedPath -NoClobber
    $waiting = Start-TestWorkload 20 0
    $result = & $monitor -OutputDirectory $blockedPath -WorkloadProcess $waiting `
      -TimeoutSeconds 12 -ObserverScript $fixture -ObserverArgumentList @('-Mode', 'Sample')
    $result | ConvertTo-Json -Depth 12 | Out-File "$OutputDirectory/initialization-failure.json" -NoClobber
    if ($result.reason -ne 'supervision_error' -or !$result.failure -or !$result.failure_id -or
        !$result.failure_type -or !$result.workload_exited -or !$waiting.HasExited -or
        !$result.cleanup.Count -or $result.samples.Count -or
        @($result.cleanup | Where-Object { !$_.owned_handle_exited }).Count) {
      throw 'Initialization failure must retain error/cleanup and stop before starting an observer.'
    }
  }
  $normal = Start-TestWorkload 5 7
  $result = & $monitor -OutputDirectory "$OutputDirectory/normal" -WorkloadProcess $normal `
    -TimeoutSeconds 12 -ObserverTimeoutSeconds 6 -ObserverScript $fixture `
    -ObserverArgumentList @('-Mode', 'Sample')
  $result | ConvertTo-Json -Depth 12 | Out-File "$OutputDirectory/normal.json" -NoClobber
  if ($result.reason -ne 'workload_completed' -or $result.native_exit -ne 7 -or
      !@($result.samples | Where-Object { $_.resource.synthetic }).Count) {
    throw 'Normal completion/native status/synthetic sample failed.'
  }

  if ($ReviewCases) {
    $waiting = Start-TestWorkload 20 0
    $result = & $monitor -OutputDirectory "$OutputDirectory/missing-disk" -WorkloadProcess $waiting `
      -TimeoutSeconds 12 -ObserverTimeoutSeconds 6 -ObserverScript $fixture `
      -ObserverArgumentList @('-Mode', 'MissingDisk')
    $result | ConvertTo-Json -Depth 12 | Out-File "$OutputDirectory/missing-disk.json" -NoClobber
    $raw = Get-Content -LiteralPath $result.samples[0].raw_path -Raw | ConvertFrom-Json
    $disk = $raw.resource_samples.disk_io.instances | Where-Object Name -eq 'C:'
    if ($result.reason -ne 'sample_unavailable' -or !$result.workload_exited -or
        $null -ne $result.samples[0].resource -or
        $result.samples[0].unavailable_reason -notmatch 'C: DiskBytesPersec' -or
        $null -ne $disk.DiskBytesPersec -or !$disk.unavailable_fields.DiskBytesPersec) {
      throw 'Missing disk field was accepted, fabricated or its raw null/reason was lost.'
    }
    if ($sessionClock.Elapsed.TotalSeconds -ge 25) { throw 'Targeted session exceeded prepared25s budget.' }
    Write-Output ("Targeted review cases passed; elapsed_ms={0:F3}; no live sampling." -f
      $sessionClock.Elapsed.TotalMilliseconds)
    return
  }
  $waiting = Start-TestWorkload 20 0
  $result = & $monitor -OutputDirectory "$OutputDirectory/stalled" -WorkloadProcess $waiting `
    -TimeoutSeconds 3 -ObserverTimeoutSeconds 15 -ObserverScript $fixture `
    -ObserverArgumentList @('-Mode', 'Stall')
  $result | ConvertTo-Json -Depth 12 | Out-File "$OutputDirectory/stalled.json" -NoClobber
  if ($result.reason -ne 'workload_timeout' -or $result.elapsed_ms -ge 10000 -or
      !$result.workload_exited -or !$result.cleanup.Count -or
      @($result.cleanup | Where-Object { !$_.owned_handle_exited }).Count -or
      $null -ne $result.samples[0].resource -or !$result.samples[0].unavailable_reason) {
    throw 'Stalled observer blocked deadline, lost unknown reason, or left a known owned handle running.'
  }

  $waiting = Start-TestWorkload 20 0
  $result = & $monitor -OutputDirectory "$OutputDirectory/observer-timeout" -WorkloadProcess $waiting `
    -TimeoutSeconds 12 -ObserverTimeoutSeconds 2 -ObserverScript $fixture `
    -ObserverArgumentList @('-Mode', 'Stall')
  $result | ConvertTo-Json -Depth 12 | Out-File "$OutputDirectory/observer-timeout.json" -NoClobber
  if ($result.reason -ne 'observer_timeout' -or !$result.workload_exited -or
      $null -ne $result.samples[0].resource -or !$result.samples[0].unavailable_reason -or
      @($result.cleanup | Where-Object { !$_.owned_handle_exited }).Count) {
    throw 'Observer timeout failed to report unknown/stop known owned handles.'
  }

  $waiting = Start-TestWorkload 20 0
  $result = & $monitor -OutputDirectory "$OutputDirectory/unavailable" -WorkloadProcess $waiting `
    -TimeoutSeconds 12 -ObserverTimeoutSeconds 6 -ObserverScript $fixture `
    -ObserverArgumentList @('-Mode', 'Unavailable')
  $result | ConvertTo-Json -Depth 12 | Out-File "$OutputDirectory/unavailable.json" -NoClobber
  if ($result.reason -ne 'sample_unavailable' -or !$result.workload_exited -or
      $null -ne $result.samples[0].resource -or !$result.samples[0].unavailable_reason) {
    throw 'Unavailable resource field was accepted or fabricated.'
  }
  if ($sessionClock.Elapsed.TotalSeconds -ge 55) { throw 'Synthetic session exceeded its prepared55s budget.' }
  Write-Output ("Synthetic monitor cases passed; elapsed_ms={0:F3}; no live sampling." -f
    $sessionClock.Elapsed.TotalMilliseconds)
} finally {
  foreach ($process in $known) {
    if (!$process.HasExited) { $process.Kill(); $null = $process.WaitForExit(1000) }
    $process.Dispose()
  }
}
