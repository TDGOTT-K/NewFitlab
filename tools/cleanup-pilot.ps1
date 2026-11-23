# Called only by the existing external pilot heartbeat. Dry-run is the default.
param([switch]$Apply, [string]$CleanupSession = '', [string]$FixtureRoot = '', [string]$FixtureEndpoint = '')
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'cleanup-paths.ps1')
$state = 'D:/AI/Workspaces/OrchestratorPilot/newfitlab/state'
$roots = @('C:/ci-diag', (Join-Path $state 'validation'))
$ciRoots = @('D:/AO-Scratch-NewFitlab/engine/diagnostics', 'D:/AO-Scratch-NewFitlab/engine/temp')
$ciRoots += @('D:/AO-Scratch-NewFitlab-CI/engine/diagnostics', 'D:/AO-Scratch-NewFitlab-CI/engine/temp')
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
  $ciRoots = @('engine/diagnostics', 'engine/temp', 'next/engine/diagnostics', 'next/engine/temp') |
    ForEach-Object { Join-Path $fixture $_ }
} elseif ($FixtureEndpoint) { throw 'Fixture endpoint requires confined fixture root.' }
$provider = @{}
$providerArgs = @()
if ($FixtureRoot) { $providerArgs += @('--fixture-root', $fixture) }
$contextArgs = foreach ($root in $ciRoots) { '--ci-root'; $root }

function Get-CiProviderInventory {
  $paths = foreach ($root in $ciRoots) {
    try { $null = Assert-CleanupPath $root (Join-Path $root '_cleanup_root_check') }
    catch { continue } # Retention reports missing or linked roots separately.
    Get-CleanupCandidates $root -CiRuns | ForEach-Object FullName
  }
  $json = ConvertTo-Json -InputObject @($paths) -Compress |
    & python (Join-Path $PSScriptRoot 'cleanup-ci-evidence.py') @providerArgs
  if ($LASTEXITCODE -ne 0) { throw 'CI provider inventory incomplete; no deletion.' }
  return ConvertFrom-Json -InputObject $json -AsHashtable
}

$snapshot = {
  param([string]$Candidate, [bool]$Refresh)
  $ciArguments = @()
  $ciRun = $Candidate -match '[/\\]engine[/\\](diagnostics|temp)[/\\]ci-[a-zA-Z0-9_-]+[/\\][1-9][0-9]*-[1-9][0-9]*$'
  if ($ciRun) {
    $ciArguments = @('--ci-path', $Candidate) + $contextArgs + $providerArgs
    if (!$Refresh) {
      # Share discovery across roots. Unreadable run statuses are held and shared evidence failures stop the pass.
      if (!$provider.ContainsKey('Inventory') -and !$provider.ContainsKey('Failure')) {
        try { $provider.Inventory = Get-CiProviderInventory }
        catch { $provider.Failure = $_.Exception.Message }
      }
      if ($provider.Failure) { throw $provider.Failure }
      if (!$provider.Inventory.Contains($Candidate)) { throw 'CI candidate absent from provider inventory.' }
      $ciArguments += '--ci-context-only'
    }
  }
  $json = & python (Join-Path $PSScriptRoot 'cleanup-state.py') --state $state `
    --endpoint $endpoint --cleanup-session $CleanupSession @ciArguments
  if ($LASTEXITCODE -ne 0) { throw 'Read-only AO liveness query failed; no deletion.' }
  $current = $json | ConvertFrom-Json
  if ($ciRun -and !$Refresh) {
    $evidence = $provider.Inventory[$Candidate]
    $current | Add-Member -NotePropertyName CiRunCompleted -NotePropertyValue ($evidence.CiRunCompleted -eq $true)
    $current.ProtectedPaths += @($evidence.ProtectedPaths)
  }
  $worktrees = & git -C (Split-Path $PSScriptRoot) worktree list --porcelain
  if ($LASTEXITCODE -ne 0) { throw 'Registered Git worktree mapping unavailable; no deletion.' }
  $current.ProtectedPaths += @($worktrees | Where-Object { $_.StartsWith('worktree ') } |
    ForEach-Object { $_.Substring(9) })
  foreach ($process in Get-CimInstance Win32_Process -ErrorAction Stop | Where-Object ProcessId -ne $PID) {
    if (!$process.CommandLine) { continue }
    foreach ($match in [regex]::Matches($process.CommandLine, '(?i)(?<![a-z0-9:])[a-z]:[/\\][^\s"<>|]+')) {
      $current.ProtectedPaths += $match.Value.TrimEnd('.', ',', ';', ')', ']', '}')
      $current.ReferencePrefixes += $match.Value.TrimEnd('.', ',', ';', ')', ']', '}')
    }
  }
  return $current
}
Invoke-CleanupRetention -Roots $roots -CiRunRoots $ciRoots `
  -GetSnapshot $snapshot -Apply:$Apply | ForEach-Object { $_ | ConvertTo-Json -Compress }
