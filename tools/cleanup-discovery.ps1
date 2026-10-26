# Persist only selection hints. Prefix queries stay direct-child-only; no hint admits deletion.
function Get-CleanupDirectoryEntries([string]$Root, [string]$Pattern = '*') {
  return ,([IO.Directory]::EnumerateFileSystemEntries($Root, $Pattern))
}

function New-CleanupPrefixFrame([string]$Prefix, [string[]]$Names) {
  $known = @($Names | Where-Object Length -gt $Prefix.Length |
    ForEach-Object { [int][char]$_[$Prefix.Length] } | Sort-Object -Unique)
  return @{ Prefix=$Prefix; Known=$known; K=0; Next=1 }
}

function Get-CleanupNextPrefix($Frames) {
  while ($Frames.Count) {
    Assert-CleanupBudget
    # Round-robin partitions: an empty/large alphabet branch cannot starve sibling prefixes.
    $frame = $Frames[0]
    $Frames.RemoveAt(0)
    if ($frame.K -lt $frame.Known.Count) {
      $code = $frame.Known[$frame.K]
      $frame.K++
    } elseif ($frame.Next -le 65535) {
      $code = $frame.Next
      $frame.Next++
      if ($code -in $frame.Known) { $Frames.Add($frame); continue }
    } else { continue }
    $Frames.Add($frame)
    if ($code -lt 32 -or [char]$code -in [char[]]'\/:*?"<>|') { continue }
    return $frame.Prefix + [char]$code
  }
  return $null
}

function Get-CleanupDiscoveryAllowance {
  if (!$script:CleanupBudget831) { return [int]::MaxValue }
  $budget = $script:CleanupBudget831
  $maximum = [Math]::Min($budget.MaxEntries, $budget.RootMaxEntries)
  # Keep half the remaining scan allowance for fresh admission/tree checks, not a new budget.
  $allowance = [int][Math]::Floor(($maximum - $budget.Entries) / 2)
  if ($allowance -le 0) {
    $budget.RootReason = 'Root scan slice cannot fund discovery and fresh admission.'
    throw [OperationCanceledException]::new($budget.RootReason)
  }
  return $allowance
}

function Get-CleanupPartitionPage([string]$Root, [int]$Limit, $Progress) {
  $key = Get-CleanupAbsolutePath $Root
  $walk = $Progress.Walk[$key]
  $frames = [Collections.Generic.List[object]]::new()
  foreach ($frame in $walk.Frames) { $frames.Add($frame) }
  $walk.Frames = $frames
  $page = [Collections.Generic.List[object]]::new()
  $scanLimit = Get-CleanupDiscoveryAllowance
  $scanned = 0
  try {
    while ($page.Count -lt $Limit -and $scanned -lt $scanLimit) {
      if ($null -eq $walk.Current) { $walk.Current = Get-CleanupNextPrefix $frames }
      if ($null -eq $walk.Current) { $null = $Progress.Walk.Remove($key); break }
      $prefix = $walk.Current
      $names = [Collections.Generic.List[string]]::new()
      $complete = $true
      # Empty native prefix queries also spend scan slots. No hidden unbounded cursor seek.
      Assert-CleanupBudget Entries
      $scanned++
      $iterator = (Get-CleanupDirectoryEntries $Root ($prefix + '*')).GetEnumerator()
      try {
        while ($true) {
          if ($scanned -ge $scanLimit -or $page.Count -ge $Limit) { $complete=$false; break }
          Assert-CleanupBudget
          if (!$iterator.MoveNext()) { break }
          Assert-CleanupBudget Entries
          $scanned++
          $item = Get-Item -LiteralPath $iterator.Current -Force -ErrorAction Stop
          $names.Add($item.Name)
          if ($item.PSIsContainer -and $item.FullName -notin @($page | ForEach-Object FullName)) {
            $page.Add($item)
          }
        }
      } finally { $iterator.Dispose() }
      $walk.Current = $null
      if (!$complete) {
        $child = New-CleanupPrefixFrame $prefix $names.ToArray()
        if ($names.Count) { $frames.Add($child) } else { $walk.Current=$prefix; break }
      }
    }
  } catch [OperationCanceledException] {
    # A stopped prefix becomes smaller queries, not another permanently repeated full prefix.
    if ($names.Count) {
      $child = New-CleanupPrefixFrame $prefix $names.ToArray()
      $frames.Add($child)
      $walk.Current=$null
    }
  }
  $Progress.Retry[$key] = @($page | ForEach-Object Name)
  return $page
}

function Assert-CleanupDiscoveryProgress($Progress, [string[]]$Roots) {
  $allowed = @($Roots | ForEach-Object { Get-CleanupAbsolutePath $_ })
  foreach ($map in @($Progress.Walk, $Progress.Retry)) {
    if ($map -isnot [Collections.IDictionary]) { throw 'Malformed discovery cursor; no deletion.' }
    foreach ($key in $map.Keys) {
      if ($key -notin $allowed) { throw 'Discovery cursor root is not authorized; no deletion.' }
    }
  }
  $names = [Collections.Generic.List[object]]::new()
  foreach ($items in $Progress.Retry.Values) {
    if ($items.Count -gt 80) { throw 'Discovery retry page exceeds candidate cap.' }
    foreach ($name in $items) { $names.Add($name) }
  }
  foreach ($walk in $Progress.Walk.Values) {
    if ($walk.Frames.Count -gt 256) { throw 'Discovery partition cursor is oversized.' }
    if ($null -ne $walk.Current) { $names.Add($walk.Current) }
    foreach ($frame in $walk.Frames) {
      $names.Add($frame.Prefix)
      if ($frame.K -notmatch '^\d+$' -or $frame.K -gt $frame.Known.Count -or
        $frame.Next -notmatch '^\d+$' -or $frame.Next -gt 65536) { throw 'Invalid partition position.' }
      foreach ($code in $frame.Known) {
        if ($code -notmatch '^\d+$' -or $code -gt 65535) { throw 'Invalid partition character.' }
      }
    }
  }
  foreach ($name in $names) {
    if ($name -isnot [string] -or $name.Length -gt 255 -or
      $name -match '[\x00-\x1F/\\:*?"<>|]|^\.{1,2}$') {
      throw 'Discovery cursor is not a literal child-name prefix; no deletion.'
    }
  }
}

function Get-CleanupRetryPage([string]$Root, [int]$Limit, $Progress) {
  $key = Get-CleanupAbsolutePath $Root
  $page = [Collections.Generic.List[object]]::new()
  $allowance = Get-CleanupDiscoveryAllowance
  $scanned = 0
  try { foreach ($name in @($Progress.Retry[$key])) {
    if ($page.Count -ge $Limit -or $scanned -ge $allowance) { break }
    Assert-CleanupBudget Entries
    $scanned++
    $path = Assert-CleanupPath $Root (Join-Path $Root $name)
    if (!(Test-Path -LiteralPath $path)) {
      $Progress.Retry[$key] = @($Progress.Retry[$key] | Where-Object { $_ -ne $name })
      continue
    }
    $item = Get-Item -LiteralPath $path -Force -ErrorAction Stop
    if ($item.PSIsContainer) { $page.Add($item) } else {
      $Progress.Retry[$key] = @($Progress.Retry[$key] | Where-Object { $_ -ne $name })
    }
  } } catch [OperationCanceledException] { } # Return the buffered page; unadmitted retry names remain saved.
  return $page
}
