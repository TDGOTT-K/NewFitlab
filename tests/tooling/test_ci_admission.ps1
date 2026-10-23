param([Parameter(Mandatory)][string]$OutputDirectory, [switch]$RiskAccepted)
$ErrorActionPreference = 'Stop'
$monitor = Join-Path $PSScriptRoot '../../tools/ci-monitor.ps1'
$fixture = Join-Path $PSScriptRoot 'fixtures/ci-monitor-child.ps1'
$clock = [Diagnostics.Stopwatch]::StartNew()
$directory = New-Item -ItemType Directory -Path $OutputDirectory
$OutputDirectory = $directory.FullName
$nativeLocation = [Environment]::CurrentDirectory
$prior = @{
  synthetic = $true
  drive_availability = @{ 'C:' = @{ free_space_bytes = 1000000000 } }
  pagefiles_bytes = @(@{ name = 'C:\pagefile.sys'; allocated_bytes = 1024; used_bytes = 512 })
}
$basis = @{ physical_commit = 'Synthetic physical/commit only, not capacity limits.'
  paging = 'Synthetic allocation/usage, no host sampling.'; cpu = 'Synthetic CPU only.'
  disk_storage = 'Synthetic C/D counters only.'; own_demand = 'Harmless mock child, not product demand.' }
$confirm = {
  param($Previous, $Final, $Basis)
  if ($Previous.Count -ne 2 -or !$Final.synthetic -or !$Basis.own_demand) { throw 'Mock basis lost.' }
  $decisions = @{}
  foreach ($name in $Basis.Keys) {
    $decisions[$name] = @{ confirmed = $true; reason = 'Explicit synthetic fixture confirmation only.' }
  }
  $decisions
}
$cases = @(
  @{ name = 'normal'; mode = 'Sample'; reason = 'workload_completed' },
  @{ name = 'offset'; mode = 'Offset'; reason = 'workload_completed' },
  @{ name = 'stale'; mode = 'Stale'; reason = 'stale' },
  @{ name = 'null'; mode = 'Unavailable'; reason = 'final_sample_error' },
  @{ name = 'error'; mode = 'Error'; reason = 'final_sample_error' },
  @{ name = 'missing-disk'; mode = 'MissingDisk'; reason = 'final_sample_error' },
  @{ name = 'c-protection'; mode = 'CProtection'; reason = 'final_sample_error' },
  @{ name = 'basis-rejected'; mode = 'Sample'; reason = 'basis_unconfirmed' },
  @{ name = 'basis-null'; mode = 'Sample'; reason = 'basis_unconfirmed' }
)
if ($RiskAccepted) {
  $cases = @(@{ name = 'risk-record-only'; mode = 'Sample'; reason = 'workload_completed' })
}
Push-Location $OutputDirectory
try {
  [Environment]::CurrentDirectory = (New-Item -ItemType Directory "$OutputDirectory/native-cwd").FullName
  foreach ($case in $cases) {
    if ($clock.Elapsed.TotalSeconds -gt 25) { throw 'Synthetic session budget exhausted; no later case.' }
    $info = [Diagnostics.ProcessStartInfo]::new([Environment]::ProcessPath)
    $info.UseShellExecute = $false; $info.CreateNoWindow = $true
    $info.RedirectStandardOutput = $true; $info.RedirectStandardError = $true
    foreach ($argument in @('-NoProfile', '-NonInteractive', '-File', $fixture, '-Mode', 'Workload',
        '-NativeExit', '7', '-DelaySeconds', $(if ($case.name -eq 'normal') { '2' } else { '0' }))) {
      $info.ArgumentList.Add($argument)
    }
    $confirmation = $confirm
    if ($case.name -eq 'basis-rejected') {
      $confirmation = { param($Previous, $Final, $Basis)
        @{ physical_commit = @{ confirmed = $false; reason = 'Explicit synthetic rejection.' } }
      }
    }
    if ($case.name -eq 'basis-null') { $confirmation = { $null } }
    $context = if ($RiskAccepted) { @{} } else { @{ AdmissionBasis = $basis; ConfirmAdmission = $confirmation } }
    $result = & $monitor -OutputDirectory "./$($case.name)" -WorkloadStartInfo $info @context `
      -PriorResourceSamples @($prior, $prior) `
      -TimeoutSeconds 5 -ObserverTimeoutSeconds 3 -SampleIntervalSeconds 10 `
      -ObserverScript $fixture -ObserverArgumentList @('-Mode', $case.mode)
    $result | ConvertTo-Json -Depth 12 | Out-File "$OutputDirectory/$($case.name).json" -NoClobber
    if ($result.reason -ne $case.reason) { throw "$($case.name): unexpected reason $($result.reason)." }
    if (@($result.cleanup | Where-Object { $_.exited -ne $true }).Count) {
      throw "$($case.name): known handle cleanup/logging failed."
    }
    if ($case.name -in @('normal', 'offset', 'risk-record-only')) {
      if ($result.failure -or $result.native_exit -ne 7 -or !$result.workload_identity -or
          [DateTimeOffset]$result.captured_utc -gt [DateTimeOffset]$result.collector_completed_utc -or
          [DateTimeOffset]$result.collector_completed_utc -gt [DateTimeOffset]$result.freshness_check_utc -or
          [DateTimeOffset]$result.freshness_check_utc -gt [DateTimeOffset]$result.start_return_utc -or
          $result.age_at_check_ms -gt 30000 -or $result.age_at_process_creation_ms -gt 30000) {
        throw 'Final capture/confirmation/freshness/start/native ordering failed.'
      }
    } elseif ($null -ne $result.start_utc -or $null -ne $result.native_exit -or
        $null -ne $result.workload_identity -or !$result.failure -or !$result.failure_id) {
      throw "$($case.name): no-start/raw-error contract failed."
    }
    if ($RiskAccepted -and ($null -ne $result.admission_basis -or $null -ne $result.confirmation)) {
      throw 'Optional records were fabricated as capacity confirmation.'
    }
    if ($case.name -eq 'error' -and $result.collector_native_exit -ne 13) { throw 'Collector exit lost.' }
    if ($case.name -eq 'normal') {
      $root = Join-Path $OutputDirectory 'normal'
      foreach ($path in @('workload.stdout.log', 'workload.stderr.log', 'collector.stdout.log', 'collector.stderr.log',
          'final-admission/host-synthetic.json', 'observation/sample-1/host-synthetic.json',
          'observation/observer-1.stdout.log', 'observation/observer-1.stderr.log')) {
        if (!(Test-Path (Join-Path $root $path))) { throw "Relative Prepared root lost $path." }
      }
      if ($result.final_sample_path -ne (Join-Path $root 'final-admission/host-synthetic.json') -or
          !$result.supervision.samples[0].resource.synthetic -or $result.supervision.native_exit -ne 7 -or
          $result.supervision.samples[0].raw_path -ne (Join-Path $root 'observation/sample-1/host-synthetic.json') -or
          (Test-Path (Join-Path ([Environment]::CurrentDirectory) 'normal'))) { throw 'Prepared/Owned root lost.' }
    }
    if ($case.name -eq 'null') {
      $raw = Get-Content -LiteralPath $result.final_sample_path -Raw | ConvertFrom-Json
      if ($null -ne $raw.available_memory_bytes -or !$raw.unavailable_reason) { throw 'Raw null/reason lost.' }
    }
    Write-Output "$($case.name): passed"
  }
} finally { [Environment]::CurrentDirectory = $nativeLocation; Pop-Location }
Write-Output ("Prepared-launch mocks passed; elapsed_ms={0:F3}; no live samples/product." -f
  $clock.Elapsed.TotalMilliseconds)
