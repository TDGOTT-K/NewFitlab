param([Parameter(Mandatory)][string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
$serial = Join-Path $PSScriptRoot '../../tools/ci-serial.ps1'
$monitor = (Resolve-Path "$PSScriptRoot/../../tools/ci-monitor.ps1").Path
$fixture = Join-Path $PSScriptRoot 'fixtures/ci-monitor-child.ps1'
$null = New-Item -ItemType Directory -Path $OutputDirectory
$baseline = @{ drive_availability = @{ 'C:' = @{ free_space_bytes = 1000000000 } }
  pagefiles_bytes = @(@{ name = 'C:\pagefile.sys'; allocated_bytes = 1024; used_bytes = 512 }) }
$session = [Diagnostics.Stopwatch]::StartNew()
# Debugger synchronization only: both natural exits precede the monitor's root-exit snapshot.
$line = (Select-String -LiteralPath $monitor -SimpleMatch '$rootExited = $WorkloadProcess.HasExited').LineNumber
$breakpoint = Set-PSBreakpoint -Script $monitor -Line $line -Action {
  if ($observer) {
    $null = $observer.WaitForExit(2000); $null = $WorkloadProcess.WaitForExit(2000)
  }
}
try {
  foreach ($name in @('observer-failure', 'active-overall')) {
    $commands = @(0..3 | ForEach-Object {
      $info = [Diagnostics.ProcessStartInfo]::new(); $info.FileName = [Environment]::ProcessPath
      $arguments = @('-NoProfile', '-NonInteractive', '-File', $fixture, '-Mode', 'Workload')
      if ($name -eq 'observer-failure' -and $_ -eq 0) {
        $arguments += @('-WaitForPath', "$OutputDirectory/$name/install/observation/sample-1")
      } elseif ($name -eq 'active-overall') { $arguments += @('-DelaySeconds', '20') }
      foreach ($argument in $arguments) { $info.ArgumentList.Add($argument) }; $info
    })
    $observerArguments = @('-Mode', 'Sample')
    if ($name -eq 'observer-failure') { $observerArguments += '-FailDuringObservation' }
    else { Remove-PSBreakpoint $breakpoint; $breakpoint = $null; $observerArguments += @('-DelaySeconds', '1') }
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $result = & $serial -OutputDirectory "$OutputDirectory/$name" -StartInfo $commands `
      -PriorResourceSamples @($baseline, $baseline) -OverallClock $clock -OverallTimeoutSeconds 3 `
      -ObserverScript $fixture -ObserverArgumentList $observerArguments -ObserverTimeoutSeconds 3
    $result | ConvertTo-Json -Depth 20 | Out-File "$OutputDirectory/$name.json" -NoClobber
    $phase = $result.phases[0]; $owned = $phase.monitor.supervision
    if ((($result.phases | ForEach-Object status) -join ',') -ne 'FAILED,NOTRUN,NOTRUN,NOTRUN' -or
        (Test-Path "$OutputDirectory/$name/syntax-1")) { throw "$name started a successor." }
    if ($name -eq 'observer-failure') {
      $sample = $owned.samples[0]
      if ($phase.native_exit -ne 0 -or $owned.reason -ne 'observer_failed' -or $sample.native_exit -ne 13 -or
          $sample.interrupted -ne $false -or $sample.unavailable_reason -match 'Interrupted') {
        throw 'Natural observer13 was hidden by root0.'
      }
    } elseif ($owned.reason -ne 'overall_timeout' -or !$owned.workload_exited -or
        $owned.elapsed_ms -ge $phase.timeout_seconds * 1000) { throw 'Active overall deadline did not win.' }
    foreach ($identity in $result.known_identities) {
      $process = Get-Process -Id $identity.pid -ErrorAction SilentlyContinue
      if ($process -and [DateTimeOffset]$process.StartTime.ToUniversalTime() -eq
          [DateTimeOffset]$identity.creation_utc) { throw 'Known owned identity remains.' }
    }
    Write-Output "$name passed; reason=$($owned.reason); native=$($phase.native_exit)"
  }
  if ($session.Elapsed.TotalSeconds -ge 13) { throw 'Targeted session exceeded internal budget.' }
} finally { if ($breakpoint) { Remove-PSBreakpoint $breakpoint } }
