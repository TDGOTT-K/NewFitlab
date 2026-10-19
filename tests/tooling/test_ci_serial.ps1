param([Parameter(Mandatory)][string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
$serial = Join-Path $PSScriptRoot '../../tools/ci-serial.ps1'
$fixture = Join-Path $PSScriptRoot 'fixtures/ci-monitor-child.ps1'
$session = [Diagnostics.Stopwatch]::StartNew()
$null = New-Item -ItemType Directory -Path $OutputDirectory
$originalEnvironment = $env:CI_SERIAL_FIXTURE
# Old B0 is deliberate: only the reserved final sample has the 30s freshness requirement.
$baseline = @{
  synthetic = $true; captured_utc = [DateTime]::UtcNow.AddHours(-1).ToString('o')
  drive_availability = @{ 'C:' = @{ free_space_bytes = 1000001000 } }
  pagefiles_bytes = @(@{ name = 'C:\pagefile.sys'; allocated_bytes = 1024; used_bytes = 512 })
}

function Invoke-SerialCase([string]$Name, [int[]]$Delays, [int[]]$Exits, [int]$Budget, [switch]$Expired) {
  if ($session.Elapsed.TotalSeconds -ge 25) { throw 'Session budget expired; later cases NOTRUN.' }
  $commands = @(0..3 | ForEach-Object {
    $info = [Diagnostics.ProcessStartInfo]::new()
    $info.FileName = [Environment]::ProcessPath
    $info.WorkingDirectory = $PSScriptRoot
    $info.Environment['CI_SERIAL_FIXTURE'] = "$Name-$_"
    foreach ($argument in @('-NoProfile', '-NonInteractive', '-File', $fixture, '-Mode', 'Workload',
        '-WriteMarkers', '-DelaySeconds', "$($Delays[$_])", '-NativeExit', "$($Exits[$_])")) {
      $info.ArgumentList.Add($argument)
    }
    $info
  })
  $clock = [Diagnostics.Stopwatch]::StartNew()
  if ($Expired) { Start-Sleep -Milliseconds 1100 }
  $result = & $serial -OutputDirectory "$OutputDirectory/$Name" -StartInfo $commands `
    -PriorResourceSamples @($baseline, $baseline) -OverallClock $clock -OverallTimeoutSeconds $Budget `
    -ObserverTimeoutSeconds 3 -SampleIntervalSeconds 10 -ObserverScript $fixture `
    -ObserverArgumentList @('-Mode', 'Sample')
  $result | ConvertTo-Json -Depth 20 | Out-File -LiteralPath "$OutputDirectory/$Name.json" -NoClobber
  foreach ($identity in $result.known_identities) {
    $process = Get-Process -Id $identity.pid -ErrorAction SilentlyContinue
    if ($process -and [DateTimeOffset]$process.StartTime.ToUniversalTime() -eq
        [DateTimeOffset]$identity.creation_utc) { throw "$Name left a known owned identity running." }
  }
  if ($env:CI_SERIAL_FIXTURE -ne $originalEnvironment) { throw 'Parent environment was mutated.' }
  $result
}

$success = Invoke-SerialCase 'success' @(2, 2, 2, 2) @(0, 0, 0, 0) 25
if ($success.reason -ne 'completed' -or @($success.phases | Where-Object { $_.status -ne 'COMPLETED' }).Count -or
    (($success.phases | ForEach-Object { $_.limit_seconds }) -join ',') -ne '900,30,30,120' -or
    $null -ne $success.phases[0].monitor.confirmation) { throw 'Serial ordering/caps/optional records failed.' }
for ($index = 0; $index -lt 4; $index++) {
  $phase = $success.phases[$index]
  $supervisor = if ($index -eq 0) { $phase.monitor.supervision } else { $phase.monitor }
  if ($phase.timeout_seconds -ge 25 -or $phase.native_exit -ne 0 -or
      (Get-Content -LiteralPath $phase.stdout_path -Raw) -notmatch "synthetic stdout success-$index" -or
      (Get-Content -LiteralPath $phase.stderr_path -Raw) -notmatch 'synthetic stderr' -or
      !$supervisor.samples.Count -or
      @($supervisor.samples | Where-Object { $_.c_protected_shared_drop_bytes -eq 1000 }).Count -eq 0) {
    throw 'Clamped timeout/child env/root logs/native/continuous original B0 propagation failed.'
  }
}
Write-Output 'success: four phases, clamped budgets, same B0, logs/native and known identities passed'

$failure = Invoke-SerialCase 'first-failure' @(0, 0, 0, 0) @(0, 7, 0, 0) 12
if ($failure.reason -ne 'phase_failed' -or $failure.phases[1].native_exit -ne 7 -or
    (($failure.phases | ForEach-Object { $_.status }) -join ',') -ne 'COMPLETED,FAILED,NOTRUN,NOTRUN' -or
    (Test-Path -LiteralPath "$OutputDirectory/first-failure/syntax-2")) {
  throw 'Native first-failure short-circuit/raw retention failed.'
}
Write-Output 'first-failure: native7 retained, later phases NOTRUN'

$clamp = Invoke-SerialCase 'remaining-time' @(20, 0, 0, 0) @(0, 0, 0, 0) 3
if ($clamp.reason -notin @('phase_failed', 'overall_timeout') -or
    $clamp.phases[0].timeout_seconds -notin @(1, 2) -or $clamp.phases[0].native_exit -eq 0 -or
    (($clamp.phases | ForEach-Object { $_.status }) -join ',') -ne 'FAILED,NOTRUN,NOTRUN,NOTRUN' -or
    $clamp.elapsed_ms -ge 6000) {
  throw 'Remaining clamp/active deadline/known-root stop failed.'
}
Write-Output 'remaining-time: deadline stopped owned fixture, no successor'

$expired = Invoke-SerialCase 'already-expired' @(0, 0, 0, 0) @(0, 0, 0, 0) 1 -Expired
if ($expired.reason -ne 'overall_timeout' -or $expired.known_identities.Count -or
    @($expired.phases | Where-Object { $_.status -ne 'NOTRUN' }).Count) {
  throw 'Expired overall clock started work.'
}
if ($session.Elapsed.TotalSeconds -ge 27) { throw 'Synthetic session exhausted its bounded budget.' }
Write-Output ("Serial-only mocks passed; elapsed_ms={0:F3}; no CIM/npm/product." -f
  $session.Elapsed.TotalMilliseconds)
