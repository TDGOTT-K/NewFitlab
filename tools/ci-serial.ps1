param(
  [Parameter(Mandatory)][string]$OutputDirectory,
  [Parameter(Mandatory)][ValidateCount(4, 4)][Diagnostics.ProcessStartInfo[]]$StartInfo,
  [Parameter(Mandatory)][ValidateCount(2, 2)][object[]]$PriorResourceSamples,
  [Parameter(Mandatory)][Diagnostics.Stopwatch]$OverallClock,
  [ValidateRange(1, 1500)][int]$OverallTimeoutSeconds = 1500,
  [ValidateRange(1, 86400)][int]$ObserverTimeoutSeconds = 10,
  [ValidateRange(1, 86400)][int]$SampleIntervalSeconds = 10,
  [string]$ObserverScript = "$PSScriptRoot/ci-diagnostics.ps1",
  [string[]]$ObserverArgumentList = @(),
  [System.Collections.IDictionary]$AdmissionBasis,
  [scriptblock]$ConfirmAdmission
)

$ErrorActionPreference = 'Stop'
$monitor = Join-Path $PSScriptRoot 'ci-monitor.ps1'
$names = @('install', 'syntax-1', 'syntax-2', 'focused-tests')
$limits = @(900, 30, 30, 120)
$phases = @(0..3 | ForEach-Object {
  [ordered]@{
    name = $names[$_]; limit_seconds = $limits[$_]; timeout_seconds = $null; status = 'NOTRUN'
    reason = $null; native_exit = $null; failure = $null; failure_id = $null
    workload_identity = $null; start_utc = $null; end_observed_utc = $null
    stdout_path = $null; stderr_path = $null; monitor = $null; cleanup = @()
  }
})
$record = [ordered]@{
  reason = 'setup_error'; failure = $null; failure_id = $null; phases = $phases
  overall_timeout_seconds = $OverallTimeoutSeconds; elapsed_ms = $null; known_identities = @()
  initial_resource_sample = $PriorResourceSamples[0]; admission_basis = $AdmissionBasis
  limitations = 'Unknown workload demand/peaks; no capacity PASS. Operational clock, not OS hard real-time. ' +
    'Only known root/collector handles; npm/Electron descendants are not enumerated/stopped. No host drain, ' +
    'network/install security enforcement, or attribution of shared C/D changes to own writes.'
}

try {
  $null = New-Item -ItemType Directory -Path $OutputDirectory -ErrorAction Stop
  if (!$OverallClock.IsRunning) { throw 'OverallClock must already cover the live phase, including admission.' }
  # All four commands/environment values are prepared before the final observation; no shell discovery.
  foreach ($info in $StartInfo) {
    $info.UseShellExecute = $false; $info.CreateNoWindow = $true
    $info.RedirectStandardOutput = $true; $info.RedirectStandardError = $true
  }
  $shared = @{
    OverallClock = $OverallClock; OverallTimeoutSeconds = $OverallTimeoutSeconds
    ObserverTimeoutSeconds = $ObserverTimeoutSeconds; SampleIntervalSeconds = $SampleIntervalSeconds
    ObserverScript = $ObserverScript; ObserverArgumentList = $ObserverArgumentList
  }
  for ($index = 0; $index -lt 4; $index++) {
    $remaining = [Math]::Floor($OverallTimeoutSeconds - $OverallClock.Elapsed.TotalSeconds)
    if ($remaining -lt 1) { $record.reason = 'overall_timeout'; break }
    $phase = $phases[$index]
    $phase.timeout_seconds = [int][Math]::Min($limits[$index], $remaining)
    $phase.status = 'RUNNING'
    $directory = Join-Path $OutputDirectory $phase.name
    $phase.stdout_path = Join-Path $directory 'workload.stdout.log'
    $phase.stderr_path = Join-Path $directory 'workload.stderr.log'
    $process = [Diagnostics.Process]::new()
    $started = $false; $streams = @(); $result = $null
    try {
      if ($index -eq 0) {
        $context = @{}
        if ($null -ne $AdmissionBasis) { $context.AdmissionBasis = $AdmissionBasis }
        if ($ConfirmAdmission) { $context.ConfirmAdmission = $ConfirmAdmission }
        $result = & $monitor -OutputDirectory $directory -WorkloadStartInfo $StartInfo[0] @context @shared `
          -PriorResourceSamples $PriorResourceSamples -TimeoutSeconds $phase.timeout_seconds
      } else {
        $null = New-Item -ItemType Directory -Path $directory -ErrorAction Stop
        foreach ($path in @($phase.stdout_path, $phase.stderr_path)) {
          $streams += @{ file = [IO.File]::Open($path, 'CreateNew', 'Write', 'Read'); task = $null }
        }
        $process.StartInfo = $StartInfo[$index]
        if ($OverallClock.Elapsed.TotalSeconds -ge $OverallTimeoutSeconds) { throw 'Overall deadline expired.' }
        $started = $process.Start()
        $null = $process.Handle
        $phase.start_utc = $process.StartTime.ToUniversalTime().ToString('o')
        $phase.workload_identity = @{ pid = $process.Id; creation_utc = $phase.start_utc }
        $streams[0].task = $process.StandardOutput.BaseStream.CopyToAsync($streams[0].file)
        $streams[1].task = $process.StandardError.BaseStream.CopyToAsync($streams[1].file)
        $result = & $monitor -OutputDirectory "$directory/observation" -WorkloadProcess $process @shared `
          -InitialResourceSample $PriorResourceSamples[0] -TimeoutSeconds $phase.timeout_seconds
      }
      $phase.monitor = $result
      $phase.reason = $result.reason; $phase.native_exit = $result.native_exit
      $phase.failure = $result.failure; $phase.failure_id = $result.failure_id
      $phase.workload_identity = $result.workload_identity
      if ($index -eq 0) { $phase.start_utc = $result.start_utc }
    } catch {
      $phase.reason = 'caller_error'; $phase.failure = $_.Exception.Message
      $phase.failure_id = $_.FullyQualifiedErrorId
    } finally {
      if ($started) {
        try {
          if (!$process.HasExited) { $process.Kill() }
          $phase.cleanup += @{ pid = $process.Id; exited = $process.WaitForExit(1000) }
          if ($process.HasExited) { $phase.native_exit = $process.ExitCode }
        } catch { $phase.cleanup += @{ error = $_.Exception.Message } }
      }
      foreach ($stream in $streams) {
        try { if ($stream.task -and !$stream.task.Wait(250)) { throw 'Root log copy incomplete.' } }
        catch { $phase.cleanup += @{ log_error = $_.Exception.Message } }
        finally { $stream.file.Dispose() }
      }
      $process.Dispose()
      if ($phase.start_utc) { $phase.end_observed_utc = [DateTime]::UtcNow.ToString('o') }
    }
    $supervision = if ($index -eq 0) { $result.supervision } else { $result }
    $badCleanup = @($phase.cleanup | Where-Object { $_.exited -ne $true })
    if ($index -eq 0) { $badCleanup += @($result.cleanup | Where-Object { $_.exited -ne $true }) }
    $badCleanup += @($supervision.cleanup | Where-Object { $_.owned_handle_exited -ne $true })
    $badLogs = @($supervision.samples | Where-Object { $_.log_error })
    $passed = $phase.reason -eq 'workload_completed' -and $phase.native_exit -eq 0 -and
      !$phase.failure -and !$badCleanup.Count -and !$badLogs.Count
    $phase.status = if ($passed) { 'COMPLETED' } else { 'FAILED' }
    if ($phase.workload_identity) { $record.known_identities += $phase.workload_identity }
    if ($result.collector_identity) { $record.known_identities += $result.collector_identity }
    foreach ($sample in @($supervision.samples)) {
      if ($sample.pid) { $record.known_identities += @{ pid = $sample.pid; creation_utc = $sample.creation_utc } }
    }
    $phase | ConvertTo-Json -Depth 18 | Out-File -LiteralPath "$OutputDirectory/$($phase.name).json" -NoClobber
    if (!$passed) { $record.reason = 'phase_failed'; break }
    if ($OverallClock.Elapsed.TotalSeconds -ge $OverallTimeoutSeconds) {
      $record.reason = 'overall_timeout'; break
    }
    $record.reason = 'completed'
  }
} catch {
  $record.reason = 'caller_error'; $record.failure = $_.Exception.Message
  $record.failure_id = $_.FullyQualifiedErrorId
} finally {
  $record.elapsed_ms = $OverallClock.Elapsed.TotalMilliseconds
}
$record
