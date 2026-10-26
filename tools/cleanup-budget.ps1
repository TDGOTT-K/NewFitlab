# One bounded pass shared by heartbeat and run-end callers; no scheduler or storage-gate changes.
function New-CleanupBudget {
  param([int]$Seconds = 90, [int]$Entries = 10000, [int]$Candidates = 80, [int]$Deletes = 2000,
    [long]$Bytes = 8GB)
  return @{ Clock=[Diagnostics.Stopwatch]::StartNew(); Seconds=$Seconds; MaxEntries=$Entries;
    MaxCandidates=$Candidates; MaxDeletes=$Deletes; MaxBytes=$Bytes;
    Entries=0; Candidates=0; Deletes=0; DeletedEntries=0; RemovedBytes=[long]0;
    ReadBytes=[long]0; MaxReadBytes=8GB; Reason=$null;
    ProviderCalls=0; MaxProviderCalls=64; PassId=[guid]::NewGuid().ToString() }
}

function Register-CleanupReadBytes([long]$Bytes) {
  $budget = $script:CleanupBudget831
  if (!$budget) { return }
  Assert-CleanupBudget
  if ($Bytes -lt 0 -or $budget.ReadBytes + $Bytes -gt $budget.MaxReadBytes) {
    $budget.Reason='Cleanup read-byte budget exhausted.'
    throw [OperationCanceledException]::new($budget.Reason)
  }
  $budget.ReadBytes += $Bytes
}

function Get-CleanupRemainingSeconds {
  if (!$script:CleanupBudget831) { return 15 }
  $remaining = $script:CleanupBudget831.Seconds - $script:CleanupBudget831.Clock.Elapsed.TotalSeconds
  if ($remaining -le 0) {
    $script:CleanupBudget831.Reason = 'Cleanup elapsed-time budget exhausted.'
    throw [OperationCanceledException]::new($script:CleanupBudget831.Reason)
  }
  if ($script:CleanupBudget831.RootDeadline) {
    $remaining = [Math]::Min($remaining,
      $script:CleanupBudget831.RootDeadline - $script:CleanupBudget831.Clock.Elapsed.TotalSeconds)
    if ($remaining -le 0) {
      $script:CleanupBudget831.RootReason = 'Root time slice exhausted; continue with next root.'
      throw [OperationCanceledException]::new($script:CleanupBudget831.RootReason)
    }
  }
  return [Math]::Min(15, $remaining)
}

function Assert-CleanupBudget {
  param([ValidateSet('Check', 'Entries', 'Candidates', 'Deletes')][string]$Kind = 'Check', [long]$Bytes = 0)
  $budget = $script:CleanupBudget831
  if (!$budget) { return }
  $null = Get-CleanupRemainingSeconds
  if ($budget.Reason) { throw [OperationCanceledException]::new($budget.Reason) }
  if ($budget.RootReason) { throw [OperationCanceledException]::new($budget.RootReason) }
  if ($Kind -eq 'Entries' -and $budget.RootMaxEntries -and $budget.Entries -ge $budget.RootMaxEntries) {
    $budget.RootReason = 'Root scan slice exhausted; continue with next root.'
    throw [OperationCanceledException]::new($budget.RootReason)
  }
  if ($Kind -ne 'Check') {
    if ($budget[$Kind] -ge $budget["Max$Kind"]) {
      $budget.Reason = "Cleanup $Kind budget exhausted."
      throw [OperationCanceledException]::new($budget.Reason)
    }
    $budget[$Kind]++
  }
  if ($budget.RemovedBytes + $Bytes -gt $budget.MaxBytes) {
    $budget.Reason = 'Cleanup removed-byte budget exhausted.'
    throw [OperationCanceledException]::new($budget.Reason)
  }
}

function Get-CleanupDriveFreeBytes {
  return [IO.DriveInfo]::new('D:/').AvailableFreeSpace
}

function Test-CleanupSpaceTrigger([long]$FreeBytes) { return $FreeBytes -lt 15GB }

function Test-CleanupSpaceTarget {
  if ($script:CleanupBudget831 -and $script:CleanupBudget831.SpaceRecovery -and
    (Get-CleanupDriveFreeBytes) -ge 30GB) {
    $script:CleanupBudget831.Reason = 'Recovery target reached: D free >=30GiB.'
    return $true
  }
  return $false
}

function Read-CleanupExclusions {
  param([string]$Path = 'D:/AI/disk-audit/ao-safe-cleanup-20261026/excluded-previous-batch.json',
    [string]$ExpectedHash = '625A135A6516CAEBAB2D090211B943EAA12CC1B95545C305F70697B36A8BBD2E',
    [int]$ExpectedCount = 121)
  $null = Assert-CleanupPath ([IO.Path]::GetDirectoryName($Path)) $Path
  $item = Get-Item -LiteralPath $Path -Force -ErrorAction Stop
  if ($item.Length -gt 64KB -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
    throw 'Cleanup exclusion record is oversized or linked; no deletion.'
  }
  Register-CleanupReadBytes $item.Length
  $bytes = [IO.File]::ReadAllBytes($item.FullName)
  if ([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes)) -ne $ExpectedHash) {
    throw 'Cleanup exclusion record identity changed; no deletion.'
  }
  $paths = @([Text.Encoding]::UTF8.GetString($bytes).TrimStart([char]0xFEFF) | ConvertFrom-Json)
  if ($paths.Count -ne $ExpectedCount) { throw 'Cleanup exclusion count changed; no deletion.' }
  foreach ($path in $paths) { Get-CleanupAbsolutePath $path }
}

function Get-CleanupReadMilliseconds([double]$Deadline) {
  $remaining = $Deadline - [Diagnostics.Stopwatch]::GetTimestamp() / [Diagnostics.Stopwatch]::Frequency
  return [int][Math]::Max(0, [Math]::Floor(1000 * $remaining))
}

function Wait-CleanupReadTask($Task, [double]$Deadline) {
  $remaining = Get-CleanupReadMilliseconds $Deadline
  if ($remaining -eq 0 -or !$Task.Wait($remaining)) {
    throw [OperationCanceledException]::new('Cleanup read-only stream exceeded deadline; no deletion.')
  }
  # Wait completed successfully; GetResult cannot wait for an unfinished pipe here.
  return $Task.GetAwaiter().GetResult()
}

function Start-CleanupReadProcess([Diagnostics.ProcessStartInfo]$Start) {
  return [Diagnostics.Process]::Start($Start)
}

function Invoke-CleanupReadProcess {
  param([string]$File, [string[]]$Arguments, [string]$InputText = '')
  Assert-CleanupBudget
  # Confined entrypoint tests replace only the external command boundary.
  if ((Get-Command $File).CommandType -eq 'Function') {
    $output = if ($InputText) { $InputText | & $File @Arguments } else { & $File @Arguments }
    if ($LASTEXITCODE -ne 0) { throw 'Cleanup read-only fixture command failed; no deletion.' }
    return $output
  }
  # Freeze this caller's current allowance, including its root slice; never refresh it per wait or on stop.
  $deadline = [Diagnostics.Stopwatch]::GetTimestamp() / [Diagnostics.Stopwatch]::Frequency +
    (Get-CleanupRemainingSeconds)
  $start = [Diagnostics.ProcessStartInfo]::new($File)
  $start.UseShellExecute = $false
  $start.CreateNoWindow = $true
  $start.RedirectStandardOutput = $true
  $start.RedirectStandardError = $true
  $start.RedirectStandardInput = $true
  $start.StandardOutputEncoding = [Text.UTF8Encoding]::new($false)
  $start.StandardErrorEncoding = [Text.UTF8Encoding]::new($false)
  $start.StandardInputEncoding = [Text.UTF8Encoding]::new($false)
  $start.Environment['PYTHONUTF8'] = '1'
  foreach ($arg in $Arguments) { $start.ArgumentList.Add($arg) }
  $process = $null
  $complete = $false
  $exitObserved = $false
  $cancellation = [Threading.CancellationTokenSource]::new()
  try {
    if ((Get-CleanupReadMilliseconds $deadline) -eq 0) {
      throw [OperationCanceledException]::new('Cleanup read-only deadline expired before start; no deletion.')
    }
    $process = Start-CleanupReadProcess $start
    $output = $process.StandardOutput.ReadToEndAsync($cancellation.Token)
    $errors = $process.StandardError.ReadToEndAsync($cancellation.Token)
    if ($InputText) {
      # Write the pipe directly; buffered stdin disposal is separately awaited within the same deadline.
      $bytes = [Text.Encoding]::UTF8.GetBytes($InputText + [Environment]::NewLine)
      $inputWrite = $process.StandardInput.BaseStream.WriteAsync($bytes, 0, $bytes.Length, $cancellation.Token)
      $null = Wait-CleanupReadTask $inputWrite $deadline
    }
    $null = Wait-CleanupReadTask ($process.StandardInput.DisposeAsync().AsTask()) $deadline
    $remaining = Get-CleanupReadMilliseconds $deadline
    if ($remaining -eq 0 -or !$process.WaitForExit($remaining)) {
      throw [OperationCanceledException]::new('Cleanup read-only process exceeded deadline; no deletion.')
    }
    $exitObserved = $true
    $result = Wait-CleanupReadTask $output $deadline
    $errorText = Wait-CleanupReadTask $errors $deadline
    $exitCode = $process.ExitCode
    $complete = $true
  } finally {
    try {
      if ($process -and !$exitObserved) {
        if (!$process.HasExited) { $process.Kill($true) }
        # A zero-ms observation is allowed, but no grace period after the caller deadline.
        $exitObserved = $process.WaitForExit((Get-CleanupReadMilliseconds $deadline))
      }
    } catch { $exitObserved = $false } finally {
      if ((!$complete -or !$exitObserved) -and $script:CleanupBudget831) {
        $script:CleanupBudget831.Reason = 'Read-only helper exit or stream completion unconfirmed; stop parent pass.'
      }
      try {
        $cancellation.Cancel()
        if ($process) { $process.Dispose() }
      } catch {
        if ($script:CleanupBudget831) {
          $script:CleanupBudget831.Reason = 'Read-only helper disposal unconfirmed; stop parent pass.'
        }
        throw
      } finally { $cancellation.Dispose() }
    }
  }
  Assert-CleanupBudget
  if ($exitCode -ne 0) { throw "Cleanup read-only query failed: $errorText" }
  return $result
}

function Get-CleanupGitWorktrees {
  param([string]$Repository)
  (Invoke-CleanupReadProcess git @('-C', $Repository, 'worktree', 'list', '--porcelain')) -split '\r?\n'
}

function Invoke-CleanupProviderAdmission {
  param([string]$Path, $Snapshot, [string]$StatePath)
  $budget = $script:CleanupBudget831
  if (!$budget) { throw 'Provider admission requires the existing parent pass budget.' }
  $cursor = $null
  $step = 0
  do {
    Assert-CleanupBudget
    $entries = $budget.MaxEntries - $budget.Entries
    if ($budget.RootMaxEntries) { $entries = [Math]::Min($entries, $budget.RootMaxEntries-$budget.Entries) }
    $bytes = $budget.MaxReadBytes - $budget.ReadBytes
    if ($entries -le 0 -or $bytes -le 0 -or $budget.ProviderCalls -ge $budget.MaxProviderCalls) {
      $budget.Reason = 'Provider parent API/scan/read allowance exhausted; retain candidate.'
      throw [OperationCanceledException]::new($budget.Reason)
    }
    # The helper gets only a slice of CURRENT remaining allowance, never a new pass/budget.
    $seconds = Get-CleanupRemainingSeconds
    $request = @{ PassId=$budget.PassId; Candidate=$Path; Snapshot=$(if (!$cursor) {$Snapshot} else {$null});
      StatePath=$StatePath;
      Cursor=$cursor; Step=$step; MaxEntries=$entries; MaxReadBytes=$bytes;
      MaxCalls=($budget.MaxProviderCalls-$budget.ProviderCalls);
      DeadlineUtcMs=([DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds()+[Math]::Floor(1000*$seconds)) }
    $budget.Entries += $entries
    $budget.ReadBytes += $bytes
    $budget.ProviderCalls++
    $receipt = $null
    try {
      $json = Invoke-CleanupReadProcess python @('-B', (Join-Path $PSScriptRoot 'cleanup-evidence.py'), '--page') `
        -InputText ($request | ConvertTo-Json -Depth 60 -Compress)
      $receipt = $json | ConvertFrom-Json -AsHashtable -ErrorAction Stop
      if (!$receipt -or $receipt.StopParent -or !$receipt.Usage -or
        $receipt.PassId -ne $budget.PassId -or $receipt.Candidate -cne $Path -or $receipt.Step -ne $step -or
        $receipt.Complete -isnot [bool]) { throw 'Missing or invalid provider page/usage receipt.' }
      $limits = @{ApiCalls=1; Entries=$entries; ReadBytes=$bytes}
      foreach ($key in $limits.Keys) {
        [long]$count = 0
        if (![long]::TryParse([string]$receipt.Usage[$key], [ref]$count) -or
          $count -lt 0 -or $count -gt $limits[$key]) { throw "Invalid provider $key ledger." }
      }
      if (!$receipt.Complete -and ($receipt.State -ne 'pending' -or !$receipt.Cursor -or
        !$receipt.Cursor.Work.Count -or $receipt.Cursor.PassId -ne $budget.PassId -or
        $receipt.Cursor.Candidate -cne $Path -or $receipt.Usage.ApiCalls -ne 1)) {
        throw 'Missing provider continuation.'
      }
      if ($receipt.Complete -and ($receipt.Cursor -or $receipt.State -notin
        @('closed-owner','protected','unknown-owner','retained-evidence','open-issue'))) {
        throw 'Incomplete provider result cannot grant admission.'
      }
      if ($receipt.State -eq 'closed-owner' -and $receipt.Usage.ApiCalls -ne 1) {
        throw 'Final complete traversal requires a completed provider page.'
      }
    } catch {
      # Unknown receipt retains the full precharged slice; do not refund missing usage as zero.
      $budget.Reason = 'Provider helper receipt/accounting incomplete; stop parent pass.'
      throw
    }
    $budget.Entries -= $entries - [long]$receipt.Usage.Entries
    $budget.ReadBytes -= $bytes - [long]$receipt.Usage.ReadBytes
    $budget.ProviderCalls -= 1 - [long]$receipt.Usage.ApiCalls
    Assert-CleanupBudget
    if ($receipt.Complete) { return @{State=$receipt.State} }
    $cursor = $receipt.Cursor
    $step++
  } while ($true)
}

function Enter-CleanupPass {
  param([string]$FixtureRoot = '')
  $name = 'Global\AO-NewFitlab-ArtifactRetention-v1'
  if ($FixtureRoot) {
    $digest = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData(
      [Text.Encoding]::UTF8.GetBytes($FixtureRoot)))
    $name = "Local\AO-CleanupFixture-$digest"
  }
  $mutex = [Threading.Mutex]::new($false, $name)
  try {
    $acquired = $mutex.WaitOne(0)
  } catch [Threading.AbandonedMutexException] { $acquired = $true }
  if (!$acquired) { $mutex.Dispose(); return $null }
  return $mutex
}
