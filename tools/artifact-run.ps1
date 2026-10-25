# Producer/reader bridge only. No deletion or scheduler; cleanup-* remains the sole cleanup entry.
function Invoke-ArtifactStore {
  param([hashtable]$Request, [double]$Seconds)
  if ($Seconds -le 0 -or $Seconds -gt 15) { throw 'Artifact operation budget unavailable.' }
  $clock = [Diagnostics.Stopwatch]::StartNew()
  if ($Request.operation -eq 'decide') { $Request.remaining.seconds=$Seconds }
  $payload = $Request | ConvertTo-Json -Depth 12 -Compress
  if ([Text.Encoding]::UTF8.GetByteCount($payload) -gt 32768) { throw 'Artifact request exceeds byte limit.' }
  $start = [Diagnostics.ProcessStartInfo]::new('python')
  $start.UseShellExecute = $false
  $start.CreateNoWindow = $true
  $start.RedirectStandardInput = $true
  $start.RedirectStandardOutput = $true
  $start.RedirectStandardError = $true
  $start.StandardInputEncoding = [Text.UTF8Encoding]::new($false)
  $start.StandardOutputEncoding = [Text.UTF8Encoding]::new($false)
  $start.StandardErrorEncoding = [Text.UTF8Encoding]::new($false)
  $start.Environment['PYTHONDONTWRITEBYTECODE'] = '1'
  $start.Environment['PYTHONUTF8'] = '1'
  $start.ArgumentList.Add('-B')
  $start.ArgumentList.Add((Join-Path $PSScriptRoot 'artifact-store.py'))
  $process = [Diagnostics.Process]::Start($start)
  try {
    $output = $process.StandardOutput.ReadToEndAsync()
    $errors = $process.StandardError.ReadToEndAsync()
    if ($clock.Elapsed.TotalSeconds -ge $Seconds) { throw 'Artifact deadline passed before request delivery.' }
    $written = $process.StandardInput.WriteLineAsync($payload)
    $remaining = [int][Math]::Max(0, [Math]::Floor(1000 * ($Seconds - $clock.Elapsed.TotalSeconds)))
    if (!$written.Wait($remaining)) { throw 'Artifact input deadline exceeded; retain incomplete registration.' }
    $process.StandardInput.Close()
    $remaining = [int][Math]::Max(0, [Math]::Floor(1000 * ($Seconds - $clock.Elapsed.TotalSeconds)))
    if (!$process.WaitForExit($remaining)) { throw 'Artifact I/O deadline exceeded; retain incomplete registration.' }
    if ($process.ExitCode) { throw "Artifact store rejected operation: $($errors.GetAwaiter().GetResult())" }
    $text = $output.GetAwaiter().GetResult()
    if ([Text.Encoding]::UTF8.GetByteCount($text) -gt 32768) { throw 'Oversized artifact response.' }
    return $text | ConvertFrom-Json -AsHashtable
  } finally {
    if (!$process.HasExited) { $process.Kill($true) }
    $process.Dispose()
  }
}

function New-ArtifactRetentionMutex {
  [Threading.Mutex]::new($false, 'Global\AO-NewFitlab-ArtifactRetention-v1')
}

function Invoke-ArtifactRetentionLocked {
  param([hashtable]$Request, [double]$RemainingSeconds = 15)
  if ($RemainingSeconds -le 0) { return $null }
  $clock = [Diagnostics.Stopwatch]::StartNew()
  # Same named mutex as the shared cleanup entry. Never held over a producer workload.
  $mutex = New-ArtifactRetentionMutex
  $acquired = $false
  try {
    try { $acquired = $mutex.WaitOne(0) } catch [Threading.AbandonedMutexException] { $acquired = $true }
    if (!$acquired) { return $null }
    $seconds = [Math]::Min([double]15, $RemainingSeconds - $clock.Elapsed.TotalSeconds)
    if ($seconds -le 0) { return $null }
    $result=Invoke-ArtifactStore -Request $Request -Seconds $seconds
    if ($null -eq $result) { throw 'Missing store response after acquiring reader/producer lock.' }
    return $result
  } finally {
    if ($acquired) { $mutex.ReleaseMutex() }
    $mutex.Dispose()
  }
}

function Get-ArtifactRetentionCandidate {
  # Context is a debit-only side ledger supplied by the parent pass, NOT a pass-budget factory.
  # Usage is cumulative for this context. Caller debits its DELTA (or uses one context per lookup).
  # stopPass forbids continuing on lost usage, even if other parent allowances remain.
  param([string]$Path, [Parameter(Mandatory)][hashtable]$Context)
  $retained = @{ schemaVersion='artifact-retention-v1'; artifactId=$null; path=$Path;
    candidate=$false; reason='registration-unavailable-or-budget'; deletionAuthority=$false }
  $clock = [Diagnostics.Stopwatch]::StartNew()
  if (!$Context.ContainsKey('usage')) { $Context.usage=@{scans=0L; readBytes=0L; seconds=[double]0} }
  $timeValidated=$false
  try {
    if ($Context.stopPass) { return $retained }
    foreach ($name in @('remainingScans','remainingReadBytes')) {
      if (($Context[$name] -isnot [int] -and $Context[$name] -isnot [long]) -or $Context[$name] -lt 0) {
        throw 'Missing/invalid parent scan/read allowance.'
      }
    }
    if (!$Context.ContainsKey('remainingSeconds')) { throw 'Missing parent remaining time.' }
    $seconds=[double]$Context.remainingSeconds
    if ([double]::IsNaN($seconds) -or [double]::IsInfinity($seconds) -or $seconds -lt 0) {
      throw 'Invalid parent remaining time.'
    }
    $timeValidated=$true
    if ($seconds -eq 0 -or $Context.remainingScans -eq 0 -or $Context.remainingReadBytes -eq 0) {
      return $retained
    }
    # Only reserve a slice of the ACTUAL remaining ledger. Lost subprocess receipts consume this slice.
    $reservedScans=[Math]::Min([long]32, [long]$Context.remainingScans)
    $reservedBytes=[Math]::Min([long]16385, [long]$Context.remainingReadBytes)
    $Context.remainingScans-=$reservedScans; $Context.remainingReadBytes-=$reservedBytes
    $Context.usage.scans+=$reservedScans; $Context.usage.readBytes+=$reservedBytes
    $available=[Math]::Max([double]0, $seconds-$clock.Elapsed.TotalSeconds)
    $response=$null
    if ($available -gt 0) {
      $deadline=[DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds()+[long][Math]::Floor(1000*$available)
      $response = Invoke-ArtifactRetentionLocked -RemainingSeconds $available -Request @{
        operation='decide'; path=$Path; nowUtc=[DateTimeOffset]::UtcNow.ToUnixTimeSeconds();
        remaining=@{seconds=[Math]::Min([double]15,$available); scans=$reservedScans;
          readBytes=$reservedBytes; deadlineUtcMilliseconds=$deadline} }
    }
    if ($null -eq $response) {
      $used=@{scans=0L; readBytes=0L} # Lock busy: no reader ran, so an exact zero-I/O receipt is known.
      $result=$retained
    } else {
      $used=$response.usage; $result=$response.result
      if ($used -isnot [hashtable] -or $used.Count -ne 3) { throw 'Missing reader usage receipt.' }
      foreach ($name in @('scans','readBytes')) {
        if (($used[$name] -isnot [int] -and $used[$name] -isnot [long]) -or $used[$name] -lt 0) {
          throw 'Invalid reader usage receipt.'
        }
      }
      if ($used.scans -gt $reservedScans -or $used.readBytes -gt $reservedBytes -or
          ($used.seconds -isnot [int] -and $used.seconds -isnot [long] -and $used.seconds -isnot [double]) -or
          $used.seconds -lt 0 -or
          [double]::IsNaN($used.seconds) -or [double]::IsInfinity($used.seconds)) {
        throw 'Reader usage exceeded its parent reservation.'
      }
      $fields=@('schemaVersion','artifactId','path','candidate','reason','deletionAuthority')
      if ($result -isnot [hashtable] -or $result.Count -ne 6 -or
          @($fields | Where-Object { !$result.ContainsKey($_) }).Count -ne 0 -or
          $result.schemaVersion -ne 'artifact-retention-v1' -or $result.candidate -isnot [bool] -or
          $result.deletionAuthority -isnot [bool] -or $result.deletionAuthority -or
          [IO.Path]::GetFullPath($result.path) -ne [IO.Path]::GetFullPath($Path)) {
        throw 'Invalid reader decision receipt.'
      }
    }
    $refundScans=$reservedScans-$used.scans; $refundBytes=$reservedBytes-$used.readBytes
    $Context.remainingScans+=$refundScans; $Context.remainingReadBytes+=$refundBytes
    $Context.usage.scans-=$refundScans; $Context.usage.readBytes-=$refundBytes
    return $result
  } catch {
    $Context.stopPass=$true
    Write-Warning "Artifact candidate retained; reserved I/O remains charged, stop parent pass: $_"
  } finally {
    $elapsed=$clock.Elapsed.TotalSeconds
    if ($timeValidated) { $Context.remainingSeconds=[Math]::Max([double]0, $seconds-$elapsed) }
    $Context.usage.seconds+=$elapsed
  }
  return $retained
}

function Start-ArtifactProducer {
  param([string]$Temporary, [string]$Repository, [string]$Command, [string[]]$References = @())
  $root = 'E:/AO-Scratch-NewFitlab/engine/temp'
  $full = [IO.Path]::GetFullPath($Temporary).Replace('\', '/').TrimEnd('/')
  if (!$full.StartsWith($root + '/', 'OrdinalIgnoreCase')) { return $null }
  $segments = $full.Substring($root.Length + 1).Split('/')
  if ($segments.Count -lt 2) { throw 'Artifact producer requires an existing owner/run temporary namespace.' }
  $owner = $segments[0]
  $run = $segments[1]
  $savedExitCode = $LASTEXITCODE
  try {
    $revision = & git -C $Repository rev-parse --verify HEAD
    if ($LASTEXITCODE -ne 0 -or $revision -notmatch '^[0-9a-f]{40}$') {
      throw 'Disposable producer source revision unavailable.'
    }
  } finally { $global:LASTEXITCODE = $savedExitCode }
  $id = 'ne-' + $Command + '-' + [guid]::NewGuid().ToString('N')
  $now = [DateTimeOffset]::UtcNow
  $writer = @{ lease=[guid]::NewGuid().ToString('N'); pid=$PID;
    startedUtcTicks=(Get-Process -Id $PID).StartTime.ToUniversalTime().Ticks }
  $record = Invoke-ArtifactRetentionLocked -Request @{ operation='create'; registration=@{
    owner=$owner; run=$run; artifact_id=$id; path="$root/$owner/$run/$id"; category='temporary';
    regeneration="Process-local temporary files: $Repository at $revision; rerun ne.ps1 $Command.";
    created_utc=$now.ToUnixTimeSeconds(); retain_until_utc=$now.AddDays(1).ToUnixTimeSeconds();
    writer=$writer; references=@($References) } }
  if (!$record) { Write-Warning 'Artifact registration busy; preserve existing temporary path.' }
  return $record
}

function Complete-ArtifactProducer {
  param([hashtable]$Handle, [bool]$Success)
  $outcome = if ($Success) { 'success' } else { 'failed' }
  Invoke-ArtifactRetentionLocked -Request @{ operation='close'; path=$Handle.path;
    lease=$Handle.writer.lease; outcome=$outcome }
}

function Invoke-ArtifactStableEntry {
  param([string]$Entry)
  # Same-thread call, not a second scheduler or a locked-parent child process.
  & $Entry -Apply
}

function Resolve-ArtifactCleanupDependency {
  # Final #890 integration supplies REVIEWED commit/blob pins after #834 ships. Never infer them from disk.
  param([hashtable]$ReviewedDependency)
  if (!$ReviewedDependency) { return $null }
  foreach ($field in @('commit','entryBlob','budgetBlob')) {
    if ($ReviewedDependency[$field] -notmatch '^[0-9a-f]{40}$') { return $null }
  }
  $repository='D:/AI/Workspaces/NewFitlab'
  $entry = 'D:/AI/Workspaces/NewFitlab/tools/cleanup-pilot.ps1'
  $savedExitCode=$LASTEXITCODE
  try {
    $head=& git -C $repository rev-parse --verify HEAD
    if ($LASTEXITCODE -ne 0 -or $head -ne $ReviewedDependency.commit) { return $null }
    & git -C $repository diff --quiet HEAD -- 'tools/cleanup-*'
    if ($LASTEXITCODE -ne 0) { return $null }
    foreach ($pair in @(@('tools/cleanup-pilot.ps1','entryBlob'), @('tools/cleanup-budget.ps1','budgetBlob'))) {
      $blob=& git -C $repository rev-parse --verify "HEAD:$($pair[0])"
      if ($LASTEXITCODE -ne 0 -or $blob -ne $ReviewedDependency[$pair[1]]) { return $null }
      $actual=& git -C $repository hash-object -- $pair[0]
      if ($LASTEXITCODE -ne 0 -or $actual -ne $blob) { return $null }
    }
    return @{Entry=$entry; Commit=$head}
  } catch { return $null }
  finally { $global:LASTEXITCODE=$savedExitCode }
}

function Invoke-ArtifactSharedCleanup {
  param([hashtable]$Admission)
  if (!$Admission) {
    $entry='D:/AI/Workspaces/NewFitlab/tools/cleanup-pilot.ps1'
    return @{ State='run-end-cleanup-pending-shipped-834'; Path=$entry }
  }
  # Same process/thread. This top-level entry acquires its lock and creates the ONE pass budget.
  Invoke-ArtifactStableEntry -Entry $Admission.Entry
}

function Invoke-ArtifactRunEnd {
  param([hashtable]$Handle, [bool]$Success, [bool]$WritersQuiescent = $false,
    [hashtable]$ReviewedDependency)
  $exitCode = $LASTEXITCODE
  try {
    if (!$WritersQuiescent) {
      Write-Warning 'Writers not confirmed quiescent; keep active lease, cleanup skipped.' -WarningAction Continue
      return
    }
    $admission=Resolve-ArtifactCleanupDependency -ReviewedDependency $ReviewedDependency
    if (!$admission) {
      Write-Warning 'Reviewed #834 dependency unavailable; keep active lease, cleanup skipped.' -WarningAction Continue
      return
    }
    $closed = Complete-ArtifactProducer -Handle $Handle -Success $Success
    if (!$closed) {
      Write-Warning 'Artifact close busy; keep active lease and defer to existing heartbeat.' -WarningAction Continue
      return
    }
    # Close's short lock has been released. No producer budget, nested pass or automatic dereference.
    Invoke-ArtifactSharedCleanup -Admission $admission
  } catch { Write-Warning "Artifact run-end retained without cleanup: $_" -WarningAction Continue }
  finally { $global:LASTEXITCODE = $exitCode }
}
