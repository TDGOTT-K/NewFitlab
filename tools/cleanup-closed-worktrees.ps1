# Explicit issue-720 maintenance, NOT a scheduled whole-worktree cleanup. Dry-run by default.
param([switch]$Apply)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'cleanup-worktree-inventory.ps1')
$root = 'D:/AI/Workspaces/OrchestratorPilot/newfitlab/state/worktrees/newfitlab'
$script:pruneTarget = ''
function Get-PruneSnapshot {
  $json = & python (Join-Path $PSScriptRoot 'cleanup-state.py') `
    --state 'D:/AI/Workspaces/OrchestratorPilot/newfitlab/state' --cleanup-session $env:AO_SESSION_ID
  if ($LASTEXITCODE -ne 0) { throw 'Fresh AO workspace state unavailable.' }
  $current = $json | ConvertFrom-Json
  foreach ($process in Get-CimInstance Win32_Process -ErrorAction Stop | Where-Object ProcessId -ne $PID) {
    if ($script:pruneTarget -and $process.CommandLine -and
      $process.CommandLine.Replace('\', '/').IndexOf($script:pruneTarget.Replace('\', '/'),
        [StringComparison]::OrdinalIgnoreCase) -ge 0) {
      $current.ProtectedPaths += $script:pruneTarget
    }
  }
  return $current
}
$snapshot = Get-PruneSnapshot
$inventory = @(Get-CleanupWorktreeInventory $root)
foreach ($row in $inventory) {
  @{ Kind='inventory'; Path=$row.Path; Bytes=$row.Bytes; Links=$row.Links.Count } | ConvertTo-Json -Compress
}
foreach ($row in $inventory) {
  if (Test-CleanupProtected $row.Path $snapshot) { continue }
  $owner = @($snapshot.Workspaces | Where-Object {
    (Get-CleanupAbsolutePath $_.Path) -eq $row.Path
  } | Select-Object -First 1)
  $name = Split-Path $row.Path -Leaf
  $issue = ''
  if ($owner.Count) {
    $session = @($snapshot.Sessions | Where-Object id -eq $owner[0].id)[0]
    if (!$session.isTerminated) { continue }
    $issue = $session.issueId
  } elseif ($name -match '^(newfitlab-\d+)-issue-?(\d+)-source$') {
    $id = $Matches[1]
    $issue = $Matches[2]
    $session = @($snapshot.Sessions | Where-Object id -eq $id)
    if (!$session.Count -or !$session[0].isTerminated) { continue }
    $branch = & git -C $row.Path symbolic-ref --quiet --short HEAD
    if ($LASTEXITCODE -ne 0 -or !$branch.StartsWith("ao/$id/", 'OrdinalIgnoreCase')) { continue }
  } else { continue }
  if ($issue -notmatch '^\d+$') { continue }
  # Fresh provider evidence, not stale AO PR badges. Unknown/reopened issues are not cleanup authority.
  $proof = & gh issue view $issue -R TDGOTT-K/NewFitlab --json state,url
  if ($LASTEXITCODE -ne 0) { throw "Cannot confirm closure of issue $issue" }
  if (($proof | ConvertFrom-Json).state -ne 'CLOSED') { continue }
  [long]$removed = 0
  $paths = [Collections.Generic.List[string]]::new()
  foreach ($target in $row.BuildOutputs) {
    $relative = [IO.Path]::GetRelativePath($row.Path, $target).Replace('\', '/')
    $tracked = & git -C $row.Path ls-files -- $relative
    if ($LASTEXITCODE -ne 0 -or $tracked) { continue }
    $script:pruneTarget = Assert-CleanupPath $root $target
    try {
      $result = Remove-CleanupTree -Root $root -Path $target -GetSnapshot ${function:Get-PruneSnapshot} `
        -BuildOutput -Apply:$Apply
    } catch {
      Write-Warning "Skipped build output $target (remaining contents preserved): $_"
      continue
    }
    if ($result.State -in @('removed', 'eligible')) {
      $removed += $result.Bytes
      $paths.Add($relative)
    }
  }
  @{ Kind=if ($Apply) {'pruned'} else {'eligible'}; Path=$row.Path; Issue=$issue;
    Bytes=$removed; Outputs=@($paths) } | ConvertTo-Json -Compress -Depth 3
}
