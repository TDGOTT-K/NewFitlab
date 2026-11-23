# Shared by the pilot retention hook and explicit, owner-scoped maintenance.
function Get-CleanupAbsolutePath([string]$Path) {
  if (![IO.Path]::IsPathFullyQualified($Path)) { throw "Cleanup requires an absolute path: $Path" }
  return [IO.Path]::GetFullPath($Path).TrimEnd([IO.Path]::DirectorySeparatorChar)
}

function Test-CleanupOverlap([string]$Left, [string]$Right) {
  $leftPath = Get-CleanupAbsolutePath $Left
  $rightPath = Get-CleanupAbsolutePath $Right
  return $leftPath.Equals($rightPath, [StringComparison]::OrdinalIgnoreCase) -or
    $leftPath.StartsWith($rightPath + [IO.Path]::DirectorySeparatorChar, 'OrdinalIgnoreCase') -or
    $rightPath.StartsWith($leftPath + [IO.Path]::DirectorySeparatorChar, 'OrdinalIgnoreCase')
}

function Assert-CleanupPath([string]$Root, [string]$Path) {
  $rootPath = Get-CleanupAbsolutePath $Root
  $fullPath = Get-CleanupAbsolutePath $Path
  if (!$fullPath.StartsWith($rootPath + [IO.Path]::DirectorySeparatorChar, 'OrdinalIgnoreCase')) {
    throw "Cleanup target is not strictly inside authorized root: $fullPath"
  }
  # Check every ancestor, including the authorized root; never resolve through a junction.
  $ancestors = [Collections.Generic.Stack[string]]::new()
  $ancestor = [IO.Directory]::GetParent($fullPath)
  while ($ancestor) {
    $ancestors.Push($ancestor.FullName)
    $ancestor = $ancestor.Parent
  }
  # Root-first: even metadata reads must not resolve through an unchecked ancestor link.
  while ($ancestors.Count) {
    $item = Get-Item -LiteralPath $ancestors.Pop() -Force -ErrorAction Stop
    if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) {
      throw "Reparse ancestor: $($item.FullName)"
    }
  }
  return $fullPath
}

function Get-CleanupTree([string]$Root, [string]$Path) {
  $fullPath = Assert-CleanupPath $Root $Path
  $pending = [Collections.Generic.Stack[string]]::new()
  $pending.Push($fullPath)
  $items = [Collections.Generic.List[object]]::new()
  [long]$bytes = 0
  $newest = [datetime]::MinValue
  while ($pending.Count) {
    $current = $pending.Pop()
    $null = Assert-CleanupPath $Root $current
    $item = Get-Item -LiteralPath $current -Force -ErrorAction Stop
    $items.Add($item)
    # Creation catches new children copied with old write timestamps. Access time changes on inventory.
    foreach ($stamp in @($item.LastWriteTimeUtc, $item.CreationTimeUtc)) {
      if ($stamp -gt $newest) { $newest = $stamp }
    }
    if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { continue }
    if ($item.PSIsContainer) {
      foreach ($child in Get-ChildItem -LiteralPath $current -Force -ErrorAction Stop) {
        $pending.Push($child.FullName)
      }
    } else { $bytes += $item.Length }
  }
  return @{ Path = $fullPath; Bytes = $bytes; NewestUtc = $newest; Items = $items }
}

function Test-CleanupProtected([string]$Path, $Snapshot) {
  if (!$Snapshot.Available -or !$Snapshot.ProtectedPaths) { throw 'Fresh AO exclusions unavailable.' }
  $fullPath = Get-CleanupAbsolutePath $Path
  # Context/command-line paths may be truncated at whitespace: ambiguous prefixes retain more, never less.
  foreach ($reference in $Snapshot.ReferencePrefixes) {
    if ($fullPath.StartsWith((Get-CleanupAbsolutePath $reference), 'OrdinalIgnoreCase')) { return $true }
  }
  $segments = (Get-CleanupAbsolutePath $Path).Replace('\', '/').Split('/')
  foreach ($session in $Snapshot.Sessions | Where-Object { !$_.isTerminated }) {
    foreach ($segment in $segments) {
      if ($segment -eq $session.id -or $segment.StartsWith($session.id + '-', 'OrdinalIgnoreCase')) {
        return $true
      }
    }
  }
  foreach ($protected in $Snapshot.ProtectedPaths) {
    if (Test-CleanupOverlap $Path $protected) { return $true }
  }
  return $false
}

function Remove-CleanupTree {
  param([string]$Root, [string]$Path, [scriptblock]$GetSnapshot,
    [datetime]$OlderThanUtc = [datetime]::MaxValue, [switch]$Apply, [switch]$BuildOutput,
    [switch]$RejectReparse)
  $fullPath = Assert-CleanupPath $Root $Path
  if (Test-CleanupProtected $fullPath (& $GetSnapshot $fullPath)) {
    return @{ Path=$fullPath; State='protected' }
  }
  $tree = Get-CleanupTree $Root $fullPath
  if ($RejectReparse -and
    @($tree.Items | Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint }).Count) {
    throw "Retain linked run evidence: $fullPath"
  }
  $evidence = @($tree.Items | Where-Object {
    $_.Name -eq '.git' -or ($BuildOutput -and $_.Name -in @('cases', 'raw', 'src', 'source', '.cache', '.tools'))
  })
  if ($evidence.Count) { return @{ Path=$fullPath; State='retained-evidence' } }
  if ($tree.NewestUtc -ge $OlderThanUtc) { return @{ Path=$fullPath; State='fresh' } }
  if (!$Apply) { return @{ Path=$fullPath; State='eligible'; Bytes=$tree.Bytes } }
  # Refresh authoritative liveness immediately before the first destructive operation, not once per pass.
  if (Test-CleanupProtected $fullPath (& $GetSnapshot $fullPath $true)) {
    return @{ Path=$fullPath; State='protected' }
  }
  $links = @($tree.Items | Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint })
  foreach ($link in $links) {
    $null = Assert-CleanupPath $Root $link.FullName
    # No -Recurse: remove the entry itself, not its external target (including dangling links).
    Remove-Item -LiteralPath $link.FullName -Force -ErrorAction Stop
  }
  # No recursive delete at all. Validate each ancestor again; new children cause a failure, not traversal.
  foreach ($item in $tree.Items | Where-Object { $_ -notin $links } |
    Sort-Object { $_.FullName.Length } -Descending) {
    $null = Assert-CleanupPath $Root $item.FullName
    $current = Get-Item -LiteralPath $item.FullName -Force -ErrorAction Stop
    if ($current.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Tree changed during cleanup.' }
    if (!$current.PSIsContainer -and
      ($current.LastWriteTimeUtc -ge $OlderThanUtc -or $current.CreationTimeUtc -ge $OlderThanUtc)) {
      throw "File became fresh during cleanup: $($current.FullName)"
    }
    if ($current.PSIsContainer -and @(Get-ChildItem -LiteralPath $current.FullName -Force).Count) {
      throw "Nonempty directory changed during cleanup: $($current.FullName)"
    }
    Remove-Item -LiteralPath $current.FullName -Force -ErrorAction Stop
  }
  return @{ Path=$fullPath; State='removed'; Bytes=$tree.Bytes }
}

function Get-CleanupCandidates([string]$Root, [switch]$CiRuns) {
  foreach ($child in Get-ChildItem -LiteralPath $Root -Force -Directory -ErrorAction Stop) {
    if (!$CiRuns) { $child; continue }
    # Only the output router's engine CI layout, never sibling AO evidence or GUI trees.
    if ($child.Name -notmatch '^ci-[a-zA-Z0-9_-]+$' -or
      $child.Attributes -band [IO.FileAttributes]::ReparsePoint) { continue }
    $null = Assert-CleanupPath $Root (Join-Path $child.FullName '_cleanup_job_check')
    foreach ($run in Get-ChildItem -LiteralPath $child.FullName -Force -Directory -ErrorAction Stop) {
      if ($run.Name -match '^[1-9][0-9]*-[1-9][0-9]*$' -and
        !($run.Attributes -band [IO.FileAttributes]::ReparsePoint)) { $run }
    }
  }
}

function Invoke-CleanupRetention {
  [CmdletBinding()]
  param([string[]]$Roots, [scriptblock]$GetSnapshot, [datetime]$NowUtc = [datetime]::UtcNow,
    [switch]$Apply, [string[]]$CiRunRoots = @())
  foreach ($root in @($Roots) + @($CiRunRoots)) {
    try {
      $null = Assert-CleanupPath $root (Join-Path $root '_cleanup_root_check')
    } catch {
      Write-Warning "Cleanup root unavailable or linked, skipped $root : $_"
      @{ Path=$root; State='root-unavailable'; Detail="$_" }
      continue
    }
    $decisions = [Collections.Generic.List[object]]::new()
    $ciRuns = $root -in $CiRunRoots
    foreach ($candidate in Get-CleanupCandidates $root -CiRuns:$ciRuns) {
      $decision = @{ Path=$candidate.FullName; State='unknown-owner' }
      try {
        $snapshot = & $GetSnapshot $candidate.FullName
        if (Test-CleanupProtected $candidate.FullName $snapshot) {
          $decision.State = 'protected'
          continue
        }
        if ($ciRuns) {
          if ($snapshot.CiRunCompleted -ne $true) { $decision.State = 'active-or-unknown-run'; continue }
        } else {
          # Unowned names, unresolved evidence and live sessions are deliberately not guessed disposable.
          $owner = @($snapshot.Sessions | Where-Object {
            $candidate.Name -eq $_.id -or $candidate.Name.StartsWith($_.id + '-', 'OrdinalIgnoreCase')
          } | Sort-Object { $_.id.Length } -Descending | Select-Object -First 1)
          if (!$owner.Count -or !$owner[0].isTerminated) { continue }
          if (@($owner[0].prs | Where-Object { $_.state -eq 'open' }).Count) {
            $decision.State = 'open-pr'
            continue
          }
        }
        $tree = Get-CleanupTree $root $candidate.FullName
        $retained = @($tree.Items | Where-Object {
          $_.Name -match '^(\.git|\.cache|\.tools|cache|static|sde|sdk|dotnet|src|source|cases|source\.tar.*)$' -or
          $_.Name -match 'eve-online-static-data|\.(dll|exe|so|dylib|cs|csproj|slnx?|py|ps1)$'
        })
        if ($retained.Count) {
          $decision.State = 'retained-source-cache'
          continue
        }
        $decision = Remove-CleanupTree $root $candidate.FullName $GetSnapshot $NowUtc.AddDays(-3) `
          -Apply:$Apply -RejectReparse:$ciRuns
      } catch {
        $decision = @{ Path=$candidate.FullName; State='skipped-error'; Detail="$_" }
        Write-Warning "Cleanup skipped $($candidate.FullName): $_"
      } finally {
        $decisions.Add($decision)
        $decision
      }
    }
    $counts = @{}
    foreach ($group in $decisions | Group-Object State) { $counts[$group.Name] = $group.Count }
    @{ Path=$root; State='summary'; Candidates=$decisions.Count; Counts=$counts; Apply=[bool]$Apply }
  }
}
