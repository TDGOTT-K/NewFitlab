# Producer/reader bridge only. No deletion or scheduler; cleanup-* remains the sole cleanup entry.
function Start-ArtifactStoreProcess {
  param($StartInfo)
  [Diagnostics.Process]::Start($StartInfo)
}

function Stop-ArtifactStoreProcess {
  param($Process, [Diagnostics.Stopwatch]$Clock, [double]$Seconds)
  if ($Process.HasExited) { return }
  # Only this invocation's owned helper. Kill is asynchronous; confirmation must also be bounded.
  try { $Process.Kill($true) } catch { } # A concurrent exit is confirmed by the wait below.
  $remaining = [int][Math]::Max(0, [Math]::Floor(1000 * ($Seconds - $Clock.Elapsed.TotalSeconds)))
  if (!$Process.WaitForExit($remaining)) {
    throw 'Owned artifact helper exit unconfirmed; retain state and stop parent pass.'
  }
}

function Invoke-ArtifactStore {
  param([hashtable]$Request, [double]$Seconds)
  if ($Seconds -le 0 -or $Seconds -gt 15) { throw 'Artifact operation budget unavailable.' }
  $clock = [Diagnostics.Stopwatch]::StartNew()
  # Leave a termination-confirmation slice INSIDE the caller's time allowance, never a fresh timeout.
  $operationSeconds = $Seconds - [Math]::Min([double]0.5, $Seconds / 4)
  if ($Request.operation -in @('decide','record')) { $Request.remaining.seconds=$operationSeconds }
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
  $process = Start-ArtifactStoreProcess -StartInfo $start
  try {
    $output = $process.StandardOutput.ReadToEndAsync()
    $errors = $process.StandardError.ReadToEndAsync()
    if ($clock.Elapsed.TotalSeconds -ge $operationSeconds) { throw 'Artifact deadline passed before request delivery.' }
    $written = $process.StandardInput.WriteLineAsync($payload)
    $remaining = [int][Math]::Max(0, [Math]::Floor(1000 * ($operationSeconds - $clock.Elapsed.TotalSeconds)))
    if (!$written.Wait($remaining)) { throw 'Artifact input deadline exceeded; retain incomplete registration.' }
    $process.StandardInput.Close()
    $remaining = [int][Math]::Max(0, [Math]::Floor(1000 * ($operationSeconds - $clock.Elapsed.TotalSeconds)))
    if (!$process.WaitForExit($remaining)) { throw 'Artifact I/O deadline exceeded; retain incomplete registration.' }
    foreach ($task in @($output,$errors)) {
      $remaining = [int][Math]::Max(0, [Math]::Floor(1000 * ($operationSeconds - $clock.Elapsed.TotalSeconds)))
      if (!$task.Wait($remaining)) { throw 'Artifact output deadline exceeded; retain incomplete registration.' }
    }
    if ($process.ExitCode) { throw "Artifact store rejected operation: $($errors.GetAwaiter().GetResult())" }
    $text = $output.GetAwaiter().GetResult()
    if ([Text.Encoding]::UTF8.GetByteCount($text) -gt 32768) { throw 'Oversized artifact response.' }
    return $text | ConvertFrom-Json -AsHashtable
  } finally {
    try { Stop-ArtifactStoreProcess -Process $process -Clock $clock -Seconds $Seconds }
    finally { $process.Dispose() }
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

function Invoke-ArtifactRetentionReader {
  # Context is a debit-only side ledger supplied by the parent pass, NOT a pass-budget factory.
  # Usage is cumulative for this context. Caller debits its DELTA (or uses one context per lookup).
  # stopPass forbids continuing on lost usage, even if other parent allowances remain.
  param([string]$Path, [Parameter(Mandatory)][hashtable]$Context,
    [ValidateSet('decide','record')][string]$Operation = 'decide')
  $retained = if ($Operation -eq 'decide') {
    @{ schemaVersion='artifact-retention-v1'; artifactId=$null; path=$Path;
      candidate=$false; reason='registration-unavailable-or-budget'; deletionAuthority=$false }
  } else { @{Status='unknown'; Record=$null; Detail='registration-unavailable-or-budget'} }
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
        operation=$Operation; path=$Path; nowUtc=[DateTimeOffset]::UtcNow.ToUnixTimeSeconds();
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
      $fields=if ($Operation -eq 'decide') {
        @('schemaVersion','artifactId','path','candidate','reason','deletionAuthority')
      } else { @('Status','Record','Detail') }
      if ($result -isnot [hashtable] -or $result.Count -ne $fields.Count -or
          @($fields | Where-Object { !$result.ContainsKey($_) }).Count -ne 0 -or
          ($Operation -eq 'decide' -and (
          $result.schemaVersion -ne 'artifact-retention-v1' -or $result.candidate -isnot [bool] -or
          $result.deletionAuthority -isnot [bool] -or $result.deletionAuthority -or
          [IO.Path]::GetFullPath($result.path) -ne [IO.Path]::GetFullPath($Path)))) {
        throw 'Invalid reader decision receipt.'
      }
      if ($Operation -eq 'record' -and ($result.Status -cnotin @('record','missing','invalid','unknown') -or
          $result.Detail -isnot [string] -or
          ($result.Status -ne 'record' -and $null -ne $result.Record) -or
          ($result.Status -eq 'record' -and ($result.Record -isnot [hashtable] -or
          $result.Record.schemaVersion -ne 'artifact-retention-v1' -or
          [IO.Path]::GetFullPath($result.Record.path) -ne [IO.Path]::GetDirectoryName($Path))))) {
        throw 'Invalid record reader receipt.'
      }
    }
    $refundScans=$reservedScans-$used.scans; $refundBytes=$reservedBytes-$used.readBytes
    $Context.remainingScans+=$refundScans; $Context.remainingReadBytes+=$refundBytes
    $Context.usage.scans-=$refundScans; $Context.usage.readBytes-=$refundBytes
    return $result
  } catch {
    $Context.stopPass=$true
    Write-Warning "Artifact retained; reserved I/O remains charged, stop parent pass: $_" -WarningAction Continue
  } finally {
    $elapsed=$clock.Elapsed.TotalSeconds
    if ($timeValidated) { $Context.remainingSeconds=[Math]::Max([double]0, $seconds-$elapsed) }
    $Context.usage.seconds+=$elapsed
  }
  return $retained
}

function Get-ArtifactRetentionCandidate {
  param([string]$Path, [Parameter(Mandatory)][hashtable]$Context)
  Invoke-ArtifactRetentionReader -Path $Path -Context $Context
}

function Get-ArtifactRetentionRecord {
  # No allowance defaults. Incomplete receipts deliberately return null counters: STOP the parent pass.
  param([Parameter(Mandatory)][string]$LiteralPath, [Parameter(Mandatory)][double]$RemainingSeconds,
    [Parameter(Mandatory)][long]$RemainingScanEntries, [Parameter(Mandatory)][long]$RemainingReadBytes)
  $invalid=@{Status='invalid'; Record=$null; Detail='expected-absolute-registration-file';
    ScanEntries=0L; ReadBytes=0L}
  if (![IO.Path]::IsPathFullyQualified($LiteralPath) -or
      [IO.Path]::GetFileName($LiteralPath) -ne 'artifact-retention.v1.json') { return $invalid }
  $context=@{remainingSeconds=$RemainingSeconds; remainingScans=$RemainingScanEntries;
    remainingReadBytes=$RemainingReadBytes}
  $result=Invoke-ArtifactRetentionReader -Path ([IO.Path]::GetFullPath($LiteralPath)) -Context $context `
    -Operation record
  if ($context.stopPass) {
    return @{Status='unknown'; Record=$null; Detail='incomplete-reader-ledger; stop-parent-pass';
      ScanEntries=$null; ReadBytes=$null}
  }
  return $result + @{ScanEntries=$context.usage.scans; ReadBytes=$context.usage.readBytes}
}

function Invoke-ArtifactProducerUpdate {
  param([hashtable]$Request, [hashtable]$Admission)
  if (!$Admission) { return $null }
  # Use the reviewed #834 export; never create a replacement producer mutex or cleanup budget.
  $mutex = & $Admission.Enter
  if (!$mutex) { return $null }
  try {
    $path=if ($Request.operation -eq 'create') { $Request.registration.path } else { $Request.path }
    $null = & $Admission.Assert 'E:/AO-Scratch-NewFitlab' $path
    $record=Invoke-ArtifactStore -Request $Request -Seconds 15
    if (!$record) { throw 'Missing producer update receipt; retain unknown registration.' }
    return $record
  } finally {
    $mutex.ReleaseMutex()
    $mutex.Dispose()
  }
}

function Start-ArtifactProducer {
  param([string]$Temporary, [string]$Repository, [string]$Command, [string[]]$References = @(),
    [hashtable]$ReviewedDependency)
  $root = 'E:/AO-Scratch-NewFitlab/engine/temp'
  $full = [IO.Path]::GetFullPath($Temporary).Replace('\', '/').TrimEnd('/')
  if (!$full.StartsWith($root + '/', 'OrdinalIgnoreCase')) { return $null }
  $admission=Resolve-ArtifactCleanupDependency -ReviewedDependency $ReviewedDependency -Producer
  if (!$admission) {
    Write-Warning 'Reviewed #834 producer exports unavailable; registration skipped (unregistered).' `
      -WarningAction Continue
    return $null
  }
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
  $record = Invoke-ArtifactProducerUpdate -Admission $admission -Request @{ operation='create'; registration=@{
    owner=$owner; run=$run; artifact_id=$id; path="$root/$owner/$run/$id"; category='temporary';
    regeneration="Process-local temporary files: $Repository at $revision; rerun ne.ps1 $Command.";
    created_utc=$now.ToUnixTimeSeconds(); retain_until_utc=$now.AddDays(1).ToUnixTimeSeconds();
    writer=$writer; references=@($References) } }
  if (!$record) {
    Write-Warning 'Artifact registration busy; preserve existing temporary path.' -WarningAction Continue
  }
  return $record
}

function Complete-ArtifactProducer {
  param([hashtable]$Handle, [bool]$Success, [hashtable]$ReviewedDependency)
  $admission=Resolve-ArtifactCleanupDependency -ReviewedDependency $ReviewedDependency -Producer
  if (!$admission) {
    Write-Warning 'Reviewed #834 producer exports unavailable; keep lease, close skipped.' -WarningAction Continue
    return $null
  }
  $outcome = if ($Success) { 'success' } else { 'failed' }
  Invoke-ArtifactProducerUpdate -Admission $admission -Request @{ operation='close'; path=$Handle.path;
    lease=$Handle.writer.lease; outcome=$outcome }
}

function Invoke-ArtifactStableEntry {
  param([string]$Entry)
  # Same-thread call, not a second scheduler or a locked-parent child process.
  & $Entry -Apply
}

function Resolve-ArtifactCleanupDependency {
  # Final #890 integration supplies REVIEWED commit/blob pins after #834 ships. Never infer them from disk.
  param([hashtable]$ReviewedDependency, [switch]$Producer)
  if (!$ReviewedDependency) { return $null }
  $fields=@('commit','entryBlob','budgetBlob')
  if ($Producer) { $fields+='pathsBlob' }
  foreach ($field in $fields) {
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
    $pairs=@(@('tools/cleanup-pilot.ps1','entryBlob'), @('tools/cleanup-budget.ps1','budgetBlob'))
    if ($Producer) { $pairs+=,@('tools/cleanup-paths.ps1','pathsBlob') }
    foreach ($pair in $pairs) {
      $blob=& git -C $repository rev-parse --verify "HEAD:$($pair[0])"
      if ($LASTEXITCODE -ne 0 -or $blob -ne $ReviewedDependency[$pair[1]]) { return $null }
      $actual=& git -C $repository hash-object -- $pair[0]
      if ($LASTEXITCODE -ne 0 -or $actual -ne $blob) { return $null }
    }
    $admission=@{Entry=$entry; Commit=$head}
    if ($Producer) {
      foreach ($export in @(@('Enter-CleanupPass','cleanup-budget.ps1','Enter'),
          @('Assert-CleanupPath','cleanup-paths.ps1','Assert'))) {
        $command=Get-Command $export[0] -CommandType Function -ErrorAction SilentlyContinue
        if (!$command -or !$command.ScriptBlock.File -or
            [IO.Path]::GetFullPath($command.ScriptBlock.File) -ne
            [IO.Path]::GetFullPath("$repository/tools/$($export[1])")) { return $null }
        # An older definition loaded from the same filename is not the reviewed deployed export.
        $tokens=$null; $errors=$null
        $source=Get-Content -LiteralPath $command.ScriptBlock.File -Raw
        $ast=[Management.Automation.Language.Parser]::ParseInput($source, [ref]$tokens, [ref]$errors)
        $definition=$ast.Find({param($node)
          $node -is [Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq $export[0]
        }, $false)
        if ($errors -or !$definition -or
            $definition.Body.Extent.Text -cne $command.ScriptBlock.Ast.Extent.Text) { return $null }
        $admission[$export[2]]=$command
      }
    }
    return $admission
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
    $closed = Complete-ArtifactProducer -Handle $Handle -Success $Success -ReviewedDependency $ReviewedDependency
    if (!$closed) {
      Write-Warning 'Artifact close busy; keep active lease and defer to existing heartbeat.' -WarningAction Continue
      return
    }
    # Close's short lock has been released. No producer budget, nested pass or automatic dereference.
    Invoke-ArtifactSharedCleanup -Admission $admission
  } catch { Write-Warning "Artifact run-end retained without cleanup: $_" -WarningAction Continue }
  finally { $global:LASTEXITCODE = $exitCode }
}
