# Called only by the existing external pilot heartbeat. Dry-run is the default.
param([switch]$Apply, [string]$CleanupSession = '', [string]$FixtureRoot = '', [string]$FixtureEndpoint = '',
  [switch]$WorkerTempOnly)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'cleanup-paths.ps1')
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
  $json = & python (Join-Path $PSScriptRoot 'cleanup-state.py') --state $state `
    --endpoint $endpoint --cleanup-session $CleanupSession
  if ($LASTEXITCODE -ne 0) { throw 'Read-only AO liveness query failed; no deletion.' }
  $current = $json | ConvertFrom-Json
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
if (!$WorkerTempOnly) {
  Invoke-CleanupRetention -Roots $roots `
    -GetSnapshot $snapshot -Apply:$Apply | ForEach-Object { $_ | ConvertTo-Json -Compress }
}
$admission = {
  param($path, $current)
  $proof = $current | ConvertTo-Json -Depth 30 -Compress |
    & python (Join-Path $PSScriptRoot 'cleanup-evidence.py') --state $state --candidate $path
  if ($LASTEXITCODE -ne 0) { throw 'Closed-owner/open-evidence proof unavailable; no Temp deletion.' }
  return $proof | ConvertFrom-Json
}
Invoke-CleanupRetention -Roots @($tempRoot) -GetSnapshot $snapshot -GetAdmission $admission `
  -Apply:$Apply | ForEach-Object { $_ | ConvertTo-Json -Compress }
