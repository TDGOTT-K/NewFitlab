# Scheduling hints only: every selected target still needs the original fresh safety proofs.
. (Join-Path $PSScriptRoot 'cleanup-discovery.ps1')
function New-CleanupProgress { return @{ Version=2; NextRoot=0; After=@{}; Walk=@{}; Retry=@{} } }

function Read-CleanupProgress([string]$Path, [string[]]$Roots) {
  $null = Assert-CleanupPath ([IO.Path]::GetDirectoryName($Path)) $Path
  if (Test-Path -LiteralPath ($Path + '.pending')) { throw 'Unresolved cleanup cursor write; retain pending record.' }
  if (!(Test-Path -LiteralPath $Path)) { return New-CleanupProgress }
  $item = Get-Item -LiteralPath $Path -Force -ErrorAction Stop
  if ($item.Length -gt 16KB -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
    throw 'Cleanup cursor is oversized or linked; no deletion.'
  }
  Register-CleanupReadBytes $item.Length
  $value = Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json -AsHashtable
  if ($value.Version -notin @(1, 2) -or $value.NextRoot -notmatch '^\d$' -or
    $value.NextRoot -ge $Roots.Count -or $value.After -isnot [Collections.IDictionary]) {
    throw 'Cleanup cursor format changed; no deletion.'
  }
  foreach ($root in $value.After.Keys) {
    if ($root -notin @($Roots | ForEach-Object { Get-CleanupAbsolutePath $_ }) -or
      $value.After[$root] -isnot [string] -or $value.After[$root] -match '[/\\:]|^\.{1,2}$') {
      throw 'Cleanup cursor is not an authorized-root child name; no deletion.'
    }
  }
  if ($value.Version -eq 1) { $value.Version=2; $value.Walk=@{}; $value.Retry=@{} }
  Assert-CleanupDiscoveryProgress $value $Roots
  return $value
}

function Save-CleanupProgress([string]$Path, $Progress) {
  $null = Assert-CleanupPath ([IO.Path]::GetDirectoryName($Path)) $Path
  foreach ($file in @($Path, ($Path + '.pending'))) {
    if (Test-Path -LiteralPath $file) {
      $item = Get-Item -LiteralPath $file -Force -ErrorAction Stop
      if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Linked cleanup cursor; retain it.' }
    }
  }
  # A torn/newly occupied pending file is retained, not overwritten or cleaned by another entrance.
  $bytes = [Text.Encoding]::UTF8.GetBytes(($Progress | ConvertTo-Json -Depth 8 -Compress))
  if ($bytes.Length -gt 16KB) { throw 'Cleanup cursor size bound exceeded.' }
  $stream = [IO.File]::Open(($Path + '.pending'), 'CreateNew', 'Write', 'None')
  try { $stream.Write($bytes); $stream.Flush($true) } finally { $stream.Dispose() }
  [IO.File]::Move(($Path + '.pending'), $Path, $true)
}

function Start-CleanupRootSlice([int]$RootsLeft) {
  $budget = $script:CleanupBudget831
  if (!$budget) { return [int]::MaxValue }
  Assert-CleanupBudget
  $seconds = $budget.Seconds - $budget.Clock.Elapsed.TotalSeconds
  $budget.RootDeadline = $budget.Clock.Elapsed.TotalSeconds + $seconds / $RootsLeft
  $budget.RootMaxEntries = $budget.Entries + [Math]::Floor(($budget.MaxEntries - $budget.Entries) / $RootsLeft)
  $budget.RootReason = $null
  return [int][Math]::Floor(($budget.MaxCandidates - $budget.Candidates) / $RootsLeft)
}

function Stop-CleanupRootSlice {
  if (!$script:CleanupBudget831) { return }
  foreach ($key in @('RootDeadline', 'RootMaxEntries', 'RootReason')) { $script:CleanupBudget831.Remove($key) }
}

function Get-CleanupCandidatePage([string]$Root, [int]$Limit, $Progress) {
  $key = Get-CleanupAbsolutePath $Root
  if ($Progress.Retry[$key].Count) { return Get-CleanupRetryPage $Root $Limit $Progress }
  if ($Progress.Walk.Contains($key)) { return Get-CleanupPartitionPage $Root $Limit $Progress }
  $after = $Progress.After[$key]
  $started = !$after
  $head = [Collections.Generic.List[object]]::new()
  $page = [Collections.Generic.List[object]]::new()
  $names = [Collections.Generic.List[string]]::new()
  $allowance = Get-CleanupDiscoveryAllowance
  $limited = $false
  if ($Limit -le 0) { return $page }
  $iterator = (Get-CleanupDirectoryEntries $Root).GetEnumerator()
  try { while ($true) {
    if ($names.Count -ge $allowance) { $limited=$true; break }
    Assert-CleanupBudget
    if (!$iterator.MoveNext()) { break }
    $entry = $iterator.Current
    Assert-CleanupBudget Entries
    $name = [IO.Path]::GetFileName($entry)
    $names.Add($name)
    if (!$started) {
      if ($name -eq $after) { $started=$true }
      # Bounded wrap fallback if the cursor child was removed/renamed since the previous pass.
      if ($head.Count -lt $Limit) {
        $item = Get-Item -LiteralPath $entry -Force -ErrorAction Stop
        if ($item.PSIsContainer) { $head.Add($item) }
      }
      continue
    }
    $item = Get-Item -LiteralPath $entry -Force -ErrorAction Stop
    if (!$item.PSIsContainer) { continue }
    $page.Add($item)
    if ($page.Count -ge $Limit) { break }
  } } catch [OperationCanceledException] { $limited=$true } finally { $iterator.Dispose() }
  foreach ($item in $head) {
    if ($page.Count -ge $Limit) { break }
    $page.Add($item)
  }
  if ($limited) {
    $Progress.Walk[$key] = @{ Frames=@((New-CleanupPrefixFrame '' $names.ToArray())); Current=$null }
    $Progress.Retry[$key] = @($page | ForEach-Object Name)
  }
  return $page
}
