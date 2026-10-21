# Called only by the existing external pilot heartbeat. Dry-run is the default.
param([switch]$Apply, [string]$CleanupSession = '')
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'cleanup-paths.ps1')
$state = 'D:/AI/Workspaces/OrchestratorPilot/newfitlab/state'
$snapshot = {
  $json = & python (Join-Path $PSScriptRoot 'cleanup-state.py') --state $state --cleanup-session $CleanupSession
  if ($LASTEXITCODE -ne 0) { throw 'Read-only AO liveness query failed; no deletion.' }
  $current = $json | ConvertFrom-Json
  $worktrees = & git -C 'D:/AI/Workspaces/NewFitlab' worktree list --porcelain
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
Invoke-CleanupRetention -Roots @('C:/ci-diag', (Join-Path $state 'validation')) `
  -GetSnapshot $snapshot -Apply:$Apply | ForEach-Object { $_ | ConvertTo-Json -Compress }
