param([Parameter(Mandatory)][string]$OutputDirectory, [switch]$ReviewCases)
$ErrorActionPreference = 'Stop'
$monitor = Join-Path $PSScriptRoot '../../tools/ci-monitor.ps1'
$fixture = Join-Path $PSScriptRoot 'fixtures/ci-monitor-child.ps1'
$sessionClock = [Diagnostics.Stopwatch]::StartNew()
$known = [Collections.Generic.List[Diagnostics.Process]]::new()
$directory = New-Item -ItemType Directory -Path $OutputDirectory -ErrorAction Stop
$OutputDirectory = $directory.FullName
$nativeLocation = [Environment]::CurrentDirectory

function Start-TestWorkload([int]$Seconds, [int]$NativeExit) {
  $info = [Diagnostics.ProcessStartInfo]::new([Environment]::ProcessPath)
  $info.UseShellExecute = $false; $info.CreateNoWindow = $true
  foreach ($argument in @('-NoProfile', '-NonInteractive', '-File', $fixture, '-Mode', 'Workload',
      '-DelaySeconds', "$Seconds", '-NativeExit', "$NativeExit")) { $info.ArgumentList.Add($argument) }
  $process = [Diagnostics.Process]::Start($info)
  $null = $process.Handle
  $known.Add($process)
  $process
}

function Invoke-TestMonitor($Name, $Workload, $Mode, $Timeout = 12, $ObserverTimeout = 6) {
  $result = & $monitor -OutputDirectory "./$Name" -WorkloadProcess $Workload -TimeoutSeconds $Timeout `
    -ObserverTimeoutSeconds $ObserverTimeout -ObserverScript $fixture -ObserverArgumentList @('-Mode', $Mode)
  $result | ConvertTo-Json -Depth 12 | Out-File "$OutputDirectory/$Name.json" -NoClobber
  $result
}

Push-Location $OutputDirectory
try {
  [Environment]::CurrentDirectory = (New-Item -ItemType Directory "$OutputDirectory/native-cwd").FullName
  if ($ReviewCases) {
    'Synthetic directory failure fixture.' | Out-File -LiteralPath './existing-file' -NoClobber
    $waiting = Start-TestWorkload 20 0
    $result = Invoke-TestMonitor 'existing-file' $waiting 'Sample' 12 10
    if ($result.reason -ne 'supervision_error' -or !$result.failure -or !$result.failure_id -or
        !$result.failure_type -or !$result.workload_exited -or !$waiting.HasExited -or
        !$result.cleanup.Count -or $result.samples.Count -or
        @($result.cleanup | Where-Object { !$_.owned_handle_exited }).Count) {
      throw 'Initialization failure must retain error/cleanup and stop before starting an observer.'
    }
  }
  $result = Invoke-TestMonitor 'normal' (Start-TestWorkload 5 7) 'Sample'
  if ($result.reason -ne 'workload_completed' -or $result.native_exit -ne 7 -or
      !@($result.samples | Where-Object { $_.resource.synthetic }).Count -or
      $result.samples[0].raw_path -ne (Join-Path $OutputDirectory 'normal/sample-1/host-synthetic.json') -or
      !(Test-Path "$OutputDirectory/normal/observer-1.stdout.log") -or
      !(Test-Path "$OutputDirectory/normal/observer-1.stderr.log") -or
      (Test-Path (Join-Path ([Environment]::CurrentDirectory) 'normal'))) {
    throw 'Relative Owned root/logs/sample or native completion failed with differing CWDs.'
  }

  if ($ReviewCases) {
    $result = Invoke-TestMonitor 'missing-disk' (Start-TestWorkload 20 0) 'MissingDisk'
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
  foreach ($case in @(
      @{ name = 'stalled'; mode = 'Stall'; timeout = 3; observer = 15; reason = 'workload_timeout' },
      @{ name = 'observer-timeout'; mode = 'Stall'; timeout = 12; observer = 2; reason = 'observer_timeout' },
      @{ name = 'unavailable'; mode = 'Unavailable'; timeout = 12; observer = 6; reason = 'sample_unavailable' })) {
    $result = Invoke-TestMonitor $case.name (Start-TestWorkload 20 0) $case.mode $case.timeout $case.observer
    if ($result.reason -ne $case.reason -or !$result.workload_exited -or
        $null -ne $result.samples[0].resource -or !$result.samples[0].unavailable_reason -or
        @($result.cleanup | Where-Object { !$_.owned_handle_exited }).Count) {
      throw "$($case.name): unavailable resource or known owned handle contract failed."
    }
    if ($case.name -eq 'stalled' -and ($result.elapsed_ms -ge 10000 -or !$result.cleanup.Count)) {
      throw 'Stalled observer blocked deadline or lost cleanup.'
    }
  }
  if ($sessionClock.Elapsed.TotalSeconds -ge 55) { throw 'Synthetic session exceeded its prepared55s budget.' }
  Write-Output ("Synthetic monitor cases passed; elapsed_ms={0:F3}; no live sampling." -f
    $sessionClock.Elapsed.TotalMilliseconds)
} finally {
  [Environment]::CurrentDirectory = $nativeLocation
  Pop-Location
  foreach ($process in $known) {
    if (!$process.HasExited) { $process.Kill(); $null = $process.WaitForExit(1000) }
    $process.Dispose()
  }
}
