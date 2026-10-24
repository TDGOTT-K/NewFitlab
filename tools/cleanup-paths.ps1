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

function Get-CleanupTree([string]$Root, [string]$Path, [switch]$RetentionAdmission) {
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
    # A retention veto is conclusive: do not enumerate the rest of a known-retained evidence tree.
    if ($RetentionAdmission -and (Test-CleanupRetainedName $item.Name)) {
      return @{ Path=$fullPath; Retained=$true }
    }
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

function Test-CleanupRetainedName([string]$Name) {
  return $Name -match '^(\.git|\.cache|\.tools|cache|static|oracle|native|sde|sdk|dotnet|src|source|cases)$' -or
    $Name -match '^(raw|evidence|retained)$' -or
    $Name -match '^source\.tar' -or
    $Name -match 'eve-online-static-data|\.(dll|exe|so|dylib|cs|csproj|slnx?|py|ps1)$'
}

function Remove-CleanupTree {
  param([string]$Root, [string]$Path, [scriptblock]$GetSnapshot,
    [datetime]$OlderThanUtc = [datetime]::MaxValue, [switch]$Apply, [switch]$BuildOutput,
    [scriptblock]$GetAdmission)
  $fullPath = Assert-CleanupPath $Root $Path
  $snapshot = & $GetSnapshot
  if (Test-CleanupProtected $fullPath $snapshot) { return @{ Path=$fullPath; State='protected' } }
  $tree = Get-CleanupTree $Root $fullPath
  $evidence = @($tree.Items | Where-Object {
    $_.Name -eq '.git' -or ($BuildOutput -and $_.Name -in @('cases', 'raw', 'src', 'source', '.cache', '.tools'))
  })
  if ($evidence.Count) { return @{ Path=$fullPath; State='retained-evidence' } }
  if ($tree.NewestUtc -ge $OlderThanUtc) { return @{ Path=$fullPath; State='fresh' } }
  if ($GetAdmission) {
    $proof = & $GetAdmission $fullPath $snapshot
    if ($proof.State -ne 'closed-owner') { return @{ Path=$fullPath; State=$proof.State } }
  }
  if (!$Apply) { return @{ Path=$fullPath; State='eligible'; Bytes=$tree.Bytes } }
  # Refresh authoritative liveness immediately before the first destructive operation, not once per pass.
  $snapshot = & $GetSnapshot
  if (Test-CleanupProtected $fullPath $snapshot) { return @{ Path=$fullPath; State='protected' } }
  if ($GetAdmission) {
    $proof = & $GetAdmission $fullPath $snapshot
    if ($proof.State -ne 'closed-owner') { return @{ Path=$fullPath; State=$proof.State } }
    # Provider pagination may take time; refresh local liveness once more after that read completes.
    if (Test-CleanupProtected $fullPath (& $GetSnapshot)) { return @{ Path=$fullPath; State='protected' } }
    # Never delete from the tree captured before the provider read; new evidence/writes veto admission.
    $tree = Get-CleanupTree $Root $fullPath -RetentionAdmission
    if ($tree.Retained) { return @{ Path=$fullPath; State='retained-source-cache' } }
    if ($tree.NewestUtc -ge $OlderThanUtc) { return @{ Path=$fullPath; State='fresh' } }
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

function Invoke-CleanupRetention {
  [CmdletBinding()]
  param([string[]]$Roots, [scriptblock]$GetSnapshot, [datetime]$NowUtc = [datetime]::UtcNow, [switch]$Apply,
    [scriptblock]$GetAdmission)
  foreach ($root in $Roots) {
    try {
      $null = Assert-CleanupPath $root (Join-Path $root '_cleanup_root_check')
    } catch {
      Write-Warning "Cleanup root unavailable or linked, skipped $root : $_"
      @{ Path=$root; State='root-unavailable'; Detail="$_" }
      continue
    }
    $decisions = [Collections.Generic.List[object]]::new()
    foreach ($candidate in Get-ChildItem -LiteralPath $root -Force -Directory -ErrorAction Stop) {
      $decision = @{ Path=$candidate.FullName; State='unknown-owner' }
      try {
        $snapshot = & $GetSnapshot
        if (Test-CleanupProtected $candidate.FullName $snapshot) {
          $decision.State = 'protected'
          continue
        }
        # Only exact direct children are retention candidates, never a nested path or linked root.
        $path = Assert-CleanupPath $root $candidate.FullName
        if ([IO.Path]::GetDirectoryName($path) -ne (Get-CleanupAbsolutePath $root)) {
          throw 'Retention target is not an exact direct child.'
        }
        # Unowned names, unresolved evidence and live sessions are deliberately not guessed disposable.
        $owner = @($snapshot.Sessions | Where-Object {
          $candidate.Name -eq $_.id -or $candidate.Name.StartsWith($_.id + '-', 'OrdinalIgnoreCase')
        } | Sort-Object { $_.id.Length } -Descending | Select-Object -First 1)
        if (!$owner.Count -or !$owner[0].isTerminated) { continue }
        if (@($owner[0].prs | Where-Object { $_.state -eq 'open' }).Count) {
          $decision.State = 'open-pr'
          continue
        }
        # A fresh directory already fails age admission; old roots still require every descendant timestamp.
        if ($candidate.CreationTimeUtc -ge $NowUtc.AddDays(-3) -or
          $candidate.LastWriteTimeUtc -ge $NowUtc.AddDays(-3)) {
          $decision.State = 'fresh'
          continue
        }
        $tree = Get-CleanupTree $root $candidate.FullName -RetentionAdmission
        if ($tree.Retained) {
          $decision.State = 'retained-source-cache'
          continue
        }
        $decision = Remove-CleanupTree $root $candidate.FullName $GetSnapshot $NowUtc.AddDays(-3) `
          -GetAdmission $GetAdmission -Apply:$Apply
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
    [long]$removedBytes = 0
    [long]$eligibleBytes = 0
    foreach ($decision in $decisions) {
      if ($decision.State -eq 'removed') { $removedBytes += $decision.Bytes }
      if ($decision.State -eq 'eligible') { $eligibleBytes += $decision.Bytes }
    }
    @{ Path=$root; State='summary'; Candidates=$decisions.Count; Counts=$counts; Apply=[bool]$Apply;
      RemovedBytes=$removedBytes; EligibleBytes=$eligibleBytes }
  }
}
