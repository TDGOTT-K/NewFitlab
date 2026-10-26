# Shared by the pilot retention hook and explicit, owner-scoped maintenance.
. (Join-Path $PSScriptRoot 'cleanup-budget.ps1')
. (Join-Path $PSScriptRoot 'cleanup-progress.ps1')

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
  Assert-CleanupBudget Entries
  $pending.Push($fullPath)
  $items = [Collections.Generic.List[object]]::new()
  [long]$bytes = 0
  $newest = [datetime]::MinValue
  while ($pending.Count) {
    Assert-CleanupBudget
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
      foreach ($child in [IO.Directory]::EnumerateFileSystemEntries($current)) {
        Assert-CleanupBudget Entries
        $pending.Push($child)
      }
    } else { $bytes += $item.Length }
  }
  return @{ Path = $fullPath; Bytes = $bytes; NewestUtc = $newest; Items = $items }
}

function Test-CleanupProtected([string]$Path, $Snapshot) {
  foreach ($denied in $script:CleanupDeniedPaths831) {
    if (Test-CleanupOverlap $Path $denied) { return $true }
  }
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
    $Name -match '^(bin|obj|node_modules|credentials|secrets|ao\.db(?:-wal|-shm)?)$' -or
    $Name -match 'nettrace|eve-online-static-data|\.(dll|exe|so|dylib|cs|csproj|slnx?|py|ps1|key|pem)$'
}

function Test-CleanupNonempty([string]$Path) {
  $entries = [IO.Directory]::EnumerateFileSystemEntries($Path).GetEnumerator()
  try { return $entries.MoveNext() } finally { $entries.Dispose() }
}

function Test-CleanupEmptyTempProof($Tree) {
  # Closed ownership is not disposal authority. No shipped producer/duplicate proof exists for
  # arbitrary Temp payloads: retain ALL files/nested trees, including sole TRX/log results.
  # Only a physically empty, ordinary root has positive proof that no payload is discarded.
  return $Tree.Items.Count -eq 1 -and $Tree.Items[0].PSIsContainer -and
    !($Tree.Items[0].Attributes -band [IO.FileAttributes]::ReparsePoint)
}

function Remove-CleanupTree {
  param([string]$Root, [string]$Path, [scriptblock]$GetSnapshot,
    [datetime]$OlderThanUtc = [datetime]::MaxValue, [switch]$Apply, [switch]$BuildOutput,
    [scriptblock]$GetAdmission)
  $fullPath = Assert-CleanupPath $Root $Path
  Assert-CleanupBudget
  $snapshot = & $GetSnapshot
  if (Test-CleanupProtected $fullPath $snapshot) { return @{ Path=$fullPath; State='protected' } }
  $tree = Get-CleanupTree $Root $fullPath
  $evidence = @($tree.Items | Where-Object {
    $_.Name -eq '.git' -or ($BuildOutput -and $_.Name -in @('cases', 'raw', 'src', 'source', '.cache', '.tools'))
  })
  if ($evidence.Count) { return @{ Path=$fullPath; State='retained-evidence' } }
  if (@($tree.Items | Where-Object { Test-CleanupRetainedName $_.Name }).Count) {
    return @{ Path=$fullPath; State='retained-source-cache' }
  }
  if ($tree.NewestUtc -ge $OlderThanUtc) { return @{ Path=$fullPath; State='fresh' } }
  if ($GetAdmission) {
    $proof = & $GetAdmission $fullPath $snapshot
    if ($proof.State -ne 'closed-owner') { return @{ Path=$fullPath; State=$proof.State } }
  }
  if (!$Apply) {
    if ($GetAdmission -and !(Test-CleanupEmptyTempProof $tree)) {
      return @{ Path=$fullPath; State='retained-unclassified'; Detail='No positive Temp payload disposal proof.' }
    }
    return @{ Path=$fullPath; State='eligible'; Bytes=$tree.Bytes }
  }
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
    if (!(Test-CleanupEmptyTempProof $tree)) {
      return @{ Path=$fullPath; State='retained-unclassified'; Detail='No positive Temp payload disposal proof.' }
    }
  }
  $links = @($tree.Items | Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint })
  foreach ($link in $links) {
    if (Test-CleanupSpaceTarget) { throw [OperationCanceledException]::new('Recovery target reached.') }
    Assert-CleanupBudget Deletes
    $null = Assert-CleanupPath $Root $link.FullName
    $current = Get-Item -LiteralPath $link.FullName -Force -ErrorAction Stop
    if (!($current.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
      $current.CreationTimeUtc -ne $link.CreationTimeUtc -or
      ($current.LinkTarget -join '|') -ne ($link.LinkTarget -join '|')) { throw 'Cleanup link identity changed.' }
    # No -Recurse: remove the entry itself, not its external target (including dangling links).
    Remove-Item -LiteralPath $link.FullName -Force -ErrorAction Stop
    if ($script:CleanupBudget831) { $script:CleanupBudget831.DeletedEntries++ }
    Write-Host "cleanup-delete link=$($link.FullName) target-not-traversed=true"
  }
  # No recursive delete at all. Validate each ancestor again; new children cause a failure, not traversal.
  foreach ($item in $tree.Items | Where-Object { $_ -notin $links } |
    Sort-Object { $_.FullName.Length } -Descending) {
    if (Test-CleanupSpaceTarget) { throw [OperationCanceledException]::new('Recovery target reached.') }
    Assert-CleanupBudget
    $null = Assert-CleanupPath $Root $item.FullName
    $current = Get-Item -LiteralPath $item.FullName -Force -ErrorAction Stop
    if ($current.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Tree changed during cleanup.' }
    if ($current.CreationTimeUtc -ne $item.CreationTimeUtc -or
      $current.PSIsContainer -ne $item.PSIsContainer -or
      (!$current.PSIsContainer -and ($current.Length -ne $item.Length -or
        $current.LastWriteTimeUtc -ne $item.LastWriteTimeUtc))) { throw 'Cleanup entry identity changed.' }
    if (!$current.PSIsContainer -and
      ($current.LastWriteTimeUtc -ge $OlderThanUtc -or $current.CreationTimeUtc -ge $OlderThanUtc)) {
      throw "File became fresh during cleanup: $($current.FullName)"
    }
    if ($current.PSIsContainer -and (Test-CleanupNonempty $current.FullName)) {
      throw "Nonempty directory changed during cleanup: $($current.FullName)"
    }
    $bytes = if ($current.PSIsContainer) { 0 } else { $current.Length }
    Assert-CleanupBudget Deletes -Bytes $bytes
    Remove-Item -LiteralPath $current.FullName -Force -ErrorAction Stop
    if ($script:CleanupBudget831) {
      $script:CleanupBudget831.RemovedBytes += $bytes
      $script:CleanupBudget831.DeletedEntries++
    }
    Write-Host "cleanup-delete path=$($current.FullName) logical_bytes=$bytes recovery=separate-backup-only"
  }
  return @{ Path=$fullPath; State='removed'; Bytes=$tree.Bytes }
}

function Invoke-CleanupRetention {
  [CmdletBinding()]
  param([string[]]$Roots, [scriptblock]$GetSnapshot, [datetime]$NowUtc = [datetime]::UtcNow, [switch]$Apply,
    [scriptblock]$GetAdmission, [string]$AdmissionRoot = '', $Progress = (New-CleanupProgress))
  $start = [int]$Progress.NextRoot % $Roots.Count
  $Progress.NextRoot = ($start + 1) % $Roots.Count
  for ($slot = 0; $slot -lt $Roots.Count; $slot++) {
    if ($script:CleanupBudget831.Reason) { break }
    $root = $Roots[($start + $slot) % $Roots.Count]
    Stop-CleanupRootSlice
    try {
      $limit = Start-CleanupRootSlice ($Roots.Count - $slot)
      $null = Assert-CleanupPath $root (Join-Path $root '_cleanup_root_check')
    } catch [OperationCanceledException] {
      @{ Path=$root; State='budget-exhausted'; Detail="$($_.Exception.Message)" }
      continue
    } catch {
      Write-Warning "Cleanup root unavailable or linked, skipped $root : $_"
      @{ Path=$root; State='root-unavailable'; Detail="$_" }
      continue
    }
    $decisions = [Collections.Generic.List[object]]::new()
    $plans = [Collections.Generic.List[object]]::new()
    $snapshot = $null
    try {
      $candidates = @(Get-CleanupCandidatePage $root $limit $Progress)
    } catch [OperationCanceledException] {
      @{ Path=$root; State='budget-exhausted'; Detail="$($_.Exception.Message)" }
      continue
    }
    foreach ($candidate in $candidates) {
      $decision = @{ Path=$candidate.FullName; State='unknown-owner' }
      try {
        Assert-CleanupBudget Candidates
        # Persist only a scheduling hint, including vetoed children; this never grants admission.
        $Progress.After[(Get-CleanupAbsolutePath $root)] = $candidate.Name
        $key = Get-CleanupAbsolutePath $root
        if ($Progress.Retry.Contains($key)) {
          $Progress.Retry[$key] = @($Progress.Retry[$key] | Where-Object { $_ -ne $candidate.Name })
        }
        if (Test-CleanupSpaceTarget) { break }
        if (!$snapshot) { $snapshot = & $GetSnapshot }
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
        $plans.Add(@{ Path=$candidate.FullName; NewestUtc=$tree.NewestUtc; Bytes=$tree.Bytes })
        $decision = $null
      } catch [OperationCanceledException] {
        $decision = @{ Path=$candidate.FullName; State='budget-exhausted'; Detail="$($_.Exception.Message)" }
        break
      } catch {
        $decision = @{ Path=$candidate.FullName; State='skipped-error'; Detail="$_" }
        Write-Warning "Cleanup skipped $($candidate.FullName): $_"
      } finally {
        if ($decision) { $decisions.Add($decision); $decision }
      }
    }
    # Oldest first, then largest within that age; only fully inspected candidates enter this batch.
    foreach ($plan in $plans | Sort-Object NewestUtc, @{Expression='Bytes'; Descending=$true}) {
      $before = if ($script:CleanupBudget831) { $script:CleanupBudget831.RemovedBytes } else { 0 }
      try {
        Assert-CleanupBudget
        if (Test-CleanupSpaceTarget) { break }
        $proof = if (!$AdmissionRoot -or (Get-CleanupAbsolutePath $AdmissionRoot) -eq
          (Get-CleanupAbsolutePath $root)) { $GetAdmission } else { $null }
        $decision = Remove-CleanupTree $root $plan.Path $GetSnapshot $NowUtc.AddDays(-3) `
          -GetAdmission $proof -Apply:$Apply
      } catch {
        $removed = if ($script:CleanupBudget831) { $script:CleanupBudget831.RemovedBytes - $before } else { 0 }
        $decision = @{ Path=$plan.Path; State='stopped'; RemovedBytes=$removed; Detail="$($_.Exception.Message)" }
      }
      $decisions.Add($decision)
      $decision
      if ($script:CleanupBudget831.Reason -or $script:CleanupBudget831.RootReason) { break }
    }
    $counts = @{}
    foreach ($group in $decisions | Group-Object State) { $counts[$group.Name] = $group.Count }
    [long]$removedBytes = 0
    [long]$eligibleBytes = 0
    foreach ($decision in $decisions) {
      if ($decision.State -eq 'removed') { $removedBytes += $decision.Bytes }
      if ($decision.State -eq 'stopped') { $removedBytes += $decision.RemovedBytes }
      if ($decision.State -eq 'eligible') { $eligibleBytes += $decision.Bytes }
    }
    @{ Path=$root; State='summary'; Candidates=$decisions.Count; Counts=$counts; Apply=[bool]$Apply;
      RemovedBytes=$removedBytes; EligibleBytes=$eligibleBytes;
      NextAfter=$Progress.After[(Get-CleanupAbsolutePath $root)]; SliceStop=$script:CleanupBudget831.RootReason }
  }
  Stop-CleanupRootSlice
}
