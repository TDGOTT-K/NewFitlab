# Called only by the existing external pilot heartbeat. Dry-run is the default.
param([switch]$Apply, [string]$CleanupSession = '', [string]$FixtureRoot = '', [string]$FixtureEndpoint = '',
  [switch]$WorkerTempOnly)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'cleanup-paths.ps1')
. (Join-Path $PSScriptRoot 'cleanup-gui.ps1')
$state = 'D:/AI/Workspaces/OrchestratorPilot/newfitlab/state'
$roots = @('C:/ci-diag', (Join-Path $state 'validation'))
$tempRoot = 'D:/AI/Temp'
$endpoint = 'http://127.0.0.1:43172'
# Confined integration fixtures exercise this exact entrypoint without production data or a second hook.
if ($FixtureRoot) {
  $fixture = Assert-CleanupPath ([IO.Path]::GetTempPath()) $FixtureRoot
  if ([IO.Path]::GetDirectoryName($fixture) -ne [IO.Path]::GetTempPath().TrimEnd('\', '/') -or
    [IO.Path]::GetFileName($fixture) -notlike 'cleanup720-*') { throw 'Fixture must be a private temp child.' }
  $null = Assert-CleanupPath $fixture (Join-Path $fixture '_fixture_check')
  $uri = [uri]$FixtureEndpoint
  if ($uri.Scheme -ne 'http' -or $uri.Host -ne '127.0.0.1') { throw 'Fixture endpoint must be loopback HTTP.' }
  $endpoint = $FixtureEndpoint
  $state = Join-Path $fixture 'state'
  $roots = @((Join-Path $fixture 'diagnostics'), (Join-Path $state 'validation'))
  $tempRoot = Join-Path $fixture 'worker-temp'
} elseif ($FixtureEndpoint) { throw 'Fixture endpoint requires confined fixture root.' }
$snapshot = {
  Assert-CleanupBudget
  $json = Invoke-CleanupReadProcess python @((Join-Path $PSScriptRoot 'cleanup-state.py'), '--state', $state,
    '--endpoint', $endpoint, '--cleanup-session', $CleanupSession,
    '--deadline-seconds', (Get-CleanupRemainingSeconds).ToString([cultureinfo]::InvariantCulture))
  $current = $json | ConvertFrom-Json
  $worktrees = Get-CleanupGitWorktrees (Split-Path $PSScriptRoot)
  $current.ProtectedPaths += @($worktrees | Where-Object { $_.StartsWith('worktree ') } |
    ForEach-Object { $_.Substring(9) })
  foreach ($process in Get-CimInstance Win32_Process -ErrorAction Stop `
    -OperationTimeoutSec ([Math]::Max(1, [Math]::Floor((Get-CleanupRemainingSeconds)))) |
    Where-Object ProcessId -ne $PID) {
    Assert-CleanupBudget
    if (!$process.CommandLine) { continue }
    foreach ($match in [regex]::Matches($process.CommandLine, '(?i)(?<![a-z0-9:])[a-z]:[/\\][^\s"<>|]+')) {
      $current.ProtectedPaths += $match.Value.TrimEnd('.', ',', ';', ')', ']', '}')
      $current.ReferencePrefixes += $match.Value.TrimEnd('.', ',', ';', ')', ']', '}')
    }
  }
  return $current
}
$admission = {
  param($path, $current)
  Assert-CleanupBudget
  $proof = Invoke-CleanupReadProcess python @((Join-Path $PSScriptRoot 'cleanup-evidence.py'), '--state', $state,
    '--candidate', $path, '--deadline-seconds',
    (Get-CleanupRemainingSeconds).ToString([cultureinfo]::InvariantCulture)) `
    -InputText ($current | ConvertTo-Json -Depth 30 -Compress)
  return $proof | ConvertFrom-Json
}
$mutex = Enter-CleanupPass $FixtureRoot
if (!$mutex) {
  @{ State='cleanup-busy'; Path=$PSCommandPath } | ConvertTo-Json -Compress
  return
}
$script:CleanupBudget831 = New-CleanupBudget
$progress = $null
$cursorPath = Join-Path $state 'cleanup-retention-cursor-v1.json'
try {
  # Immutable historical platform exclusions are additional holds, never deletion candidates.
  $script:CleanupDeniedPaths831 = if ($FixtureRoot) {
    $exclusions = Join-Path $fixture 'exclusions.json'
    if (Test-Path -LiteralPath $exclusions) {
      foreach ($path in (Get-Content -LiteralPath $exclusions -Raw | ConvertFrom-Json)) {
        Assert-CleanupPath $fixture $path
      }
    }
  } else { @(Read-CleanupExclusions) }
  if (!$FixtureRoot) {
    $free = Get-CleanupDriveFreeBytes
    @{ State='space-admission'; Path=$PSCommandPath; DFreeBytes=$free; TriggerBytes=15GB; TargetBytes=30GB;
      Roots=@($roots + $tempRoot); Apply=[bool]$Apply } | ConvertTo-Json -Compress
    if (!(Test-CleanupSpaceTrigger $free)) {
      $script:CleanupBudget831.Reason = 'D free >=15GiB; recovery not triggered.'
      return
    }
    $script:CleanupBudget831.SpaceRecovery = $true
  }
  $allRoots = @($tempRoot) + $roots
  $progress = Read-CleanupProgress $cursorPath $allRoots
  if (!$FixtureRoot) {
    try { Invoke-CleanupGuiRetention -Apply:$Apply | ConvertTo-Json -Depth 6 -Compress } catch {
      Write-Warning "GUI component retained: $_"
      @{ State='gui-stopped'; Detail="$_" } | ConvertTo-Json -Compress
    }
  }
  $selectedRoots = if ($WorkerTempOnly) { @($tempRoot) } else { $allRoots }
  Invoke-CleanupRetention -Roots $selectedRoots -GetSnapshot $snapshot -GetAdmission $admission `
    -AdmissionRoot $tempRoot -Progress $progress -Apply:$Apply |
    ForEach-Object { $_ | ConvertTo-Json -Compress }
} finally {
  try {
    if ($Apply -and $progress) { Save-CleanupProgress $cursorPath $progress }
    @{ State='pass-summary'; Path=$PSCommandPath; ElapsedMs=$script:CleanupBudget831.Clock.ElapsedMilliseconds;
      Entries=$script:CleanupBudget831.Entries; Candidates=$script:CleanupBudget831.Candidates;
      DeleteAttempts=$script:CleanupBudget831.Deletes; DeletedEntries=$script:CleanupBudget831.DeletedEntries;
      RemovedLogicalBytes=$script:CleanupBudget831.RemovedBytes;
      ReadBytes=$script:CleanupBudget831.ReadBytes;
      StopReason=$(if ($script:CleanupBudget831.Reason) { $script:CleanupBudget831.Reason } else {
        'Bounded pass complete; cursor coverage continues, not proof of inventory exhaustion.' }) } |
      ConvertTo-Json -Compress
  } finally {
    $script:CleanupBudget831 = $null
    $script:CleanupDeniedPaths831 = @()
    $mutex.ReleaseMutex()
    $mutex.Dispose()
  }
}
