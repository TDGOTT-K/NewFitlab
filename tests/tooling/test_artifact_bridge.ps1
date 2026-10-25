# Pure in-process mocks. No real mutex, scratch write, subprocess store or cleanup pass.
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '../../tools/artifact-run.ps1')
function Assert($Value, [string]$Message) { if (!$Value) { throw $Message } }
$locked = ${function:Invoke-ArtifactRetentionLocked}
$complete = ${function:Complete-ArtifactProducer}
$shared = ${function:Invoke-ArtifactSharedCleanup}
$resolve = ${function:Resolve-ArtifactCleanupDependency}
$update = ${function:Invoke-ArtifactProducerUpdate}
$originalExit = $LASTEXITCODE
$originalTemp=$env:TEMP
$originalTmp=$env:TMP
$originalRoot=$env:NENGINE_CI_SCRATCH_ROOT
$originalMode=$env:NENGINE_CI_PATH_MODE
$originalDiagnostics=$env:NENGINE_DIAGNOSTICS_DIR
$originalMonitor=$env:NENGINE_DIAGNOSTICS_MONITOR
try {
  $script:lock = [pscustomobject]@{ Acquired=$false; Waits=0; Released=0; Disposed=0 }
  $lock | Add-Member ScriptMethod WaitOne { param($Timeout)
    if ($Timeout -ne 0) { throw 'Lock must not wait.' }; $this.Waits++; return $this.Acquired }
  $lock | Add-Member ScriptMethod ReleaseMutex { $this.Released++ }
  $lock | Add-Member ScriptMethod Dispose { $this.Disposed++ }
  function New-ArtifactRetentionMutex { $script:lock }
  $script:calls=0
  function Invoke-ArtifactStore { param($Request, $Seconds)
    Assert ($Seconds -gt 0 -and $Seconds -le 0.5) 'Parent remaining time reset.'
    $script:calls++; @{candidate=$false} }
  $result = & $locked -Request @{operation='decide'} -RemainingSeconds 0.5
  Assert ($null -eq $result -and $calls -eq 0 -and $lock.Disposed -eq 1) 'Busy lock did I/O.'
  Assert ($lock.Released -eq 0 -and $lock.Waits -eq 1) 'Busy lock retried or released unowned mutex.'
  $lock.Acquired=$true
  $null = & $locked -Request @{operation='decide'} -RemainingSeconds 0.5
  Assert ($calls -eq 1 -and $lock.Released -eq 1 -and $lock.Disposed -eq 2) 'Short lock was not released.'
  function Invoke-ArtifactStore { throw 'Mock persistence failure' }
  try { $null = & $locked -Request @{} -RemainingSeconds 0.5; throw 'Failure hidden' }
  catch { Assert ($_.ToString() -like '*Mock persistence failure*') 'Store failure changed.' }
  Assert ($lock.Released -eq 2 -and $lock.Disposed -eq 3) 'Failure leaked short mutex.'
  function Invoke-ArtifactStore { $null }
  try { $null = & $locked -Request @{} -RemainingSeconds 0.5; throw 'Null response treated as busy' }
  catch { Assert ($_.ToString() -like '*Missing store response*') 'Lost response refunded as busy.' }

  $script:producerWrites=0
  function Invoke-ArtifactStore { param($Request, $Seconds)
    $script:producerWrites++; if ($script:producerThrows) { throw 'Mock producer write failure' }; @{state='active'} }
  $producerAdmission=@{Enter={ if ($lock.Acquired) { $lock } };
    Assert={ param($Root,$Path) $script:assertedProducerPath=$Path; $Path }}
  $request=@{operation='create';registration=@{path='E:/mock-only/new-artifact'}}
  $beforeRelease=$lock.Released; $lock.Acquired=$false
  Assert ($null -eq (& $update -Request $request -Admission $producerAdmission)) 'Busy producer did I/O.'
  Assert ($producerWrites -eq 0 -and $lock.Released -eq $beforeRelease) 'Producer released unowned mutex.'
  $lock.Acquired=$true
  $null=& $update -Request $request -Admission $producerAdmission
  Assert ($assertedProducerPath -eq $request.registration.path -and $producerWrites -eq 1) '834 assert skipped.'
  $script:producerThrows=$true
  try { $null=& $update -Request $request -Admission $producerAdmission; throw 'Failure hidden' }
  catch { Assert ($_.ToString() -like '*Mock producer write failure*') 'Producer failure changed.' }
  Assert ($lock.Released -eq $beforeRelease+2) 'Producer update retained its short lock.'

  $script:events = [Collections.Generic.List[string]]::new()
  function Invoke-ArtifactProducerUpdate { param($Request,$Admission) Invoke-ArtifactRetentionLocked -Request $Request }
  function Invoke-ArtifactSharedCleanup { $events.Add('cleanup'); $global:LASTEXITCODE=81 }
  function Invoke-ArtifactRetentionLocked { $null }
  $script:dependencyReady=$true
  function Resolve-ArtifactCleanupDependency {
    if ($script:dependencyReady) { @{Entry='D:/AI/Workspaces/NewFitlab/tools/cleanup-pilot.ps1'} } }
  function New-MockReaderContext { @{remainingSeconds=[double]1; remainingScans=100L; remainingReadBytes=20000L} }
  $context=New-MockReaderContext
  $candidate = Get-ArtifactRetentionCandidate -Path 'E:/mock-only' -Context $context
  Assert (!$candidate.candidate -and !$candidate.deletionAuthority -and $events.Count -eq 0) 'Reader did cleanup.'
  Assert ($candidate.Count -eq 6 -and $null -eq $candidate.artifactId) 'Decide shape changed.'
  Assert ($context.usage.scans -eq 0 -and $context.remainingScans -eq 100) 'Busy operation lost exact refund.'
  $decision=@{schemaVersion='artifact-retention-v1'; artifactId='mock-id'; path='E:/mock-only';
    candidate=$true; reason='closed-unreferenced-expired-regenerable'; deletionAuthority=$false}
  $script:receipt=@{result=$decision; usage=@{scans=19L; readBytes=512L; seconds=[double]0}}
  function Invoke-ArtifactRetentionLocked { param($Request)
    $events.Add('reader'); $script:lastRequest=$Request; $script:receipt }
  $context=New-MockReaderContext
  $candidate=Get-ArtifactRetentionCandidate -Path 'E:/mock-only' -Context $context
  Assert ($candidate.candidate -and $context.remainingScans -eq 81) 'Exact scan usage not reconciled.'
  Assert ($context.usage.readBytes -eq 512 -and $context.remainingReadBytes -eq 19488) 'Read usage lost.'
  Assert ($lastRequest.remaining.scans -eq 32 -and $lastRequest.remaining.readBytes -eq 16385) 'Slice reset.'
  foreach ($field in @('remainingSeconds','remainingScans','remainingReadBytes')) {
    $context=New-MockReaderContext; $context[$field]=0; $events.Clear()
    $candidate=Get-ArtifactRetentionCandidate -Path 'E:/mock-only' -Context $context
    Assert (!$candidate.candidate -and $events.Count -eq 0 -and $context.usage.scans -eq 0) 'Zero budget did I/O.'
  }
  $context=@{remainingSeconds=[double]1; remainingScans=1L; remainingReadBytes=2L}
  $script:receipt=@{result=$decision; usage=@{scans=1L; readBytes=2L; seconds=[double]0}}
  $candidate=Get-ArtifactRetentionCandidate -Path 'E:/mock-only' -Context $context
  Assert ($lastRequest.remaining.scans -eq 1 -and $lastRequest.remaining.readBytes -eq 2) 'Tiny parent increased.'
  Assert ($context.remainingScans -eq 0 -and $context.remainingReadBytes -eq 0) 'Boundary debit lost.'
  foreach ($receipt in @(@{result=$decision}, @{result=$decision;usage=@{scans=33L;readBytes=0L;seconds=0}})) {
    $script:receipt=$receipt; $context=New-MockReaderContext
    $candidate=Get-ArtifactRetentionCandidate -Path 'E:/mock-only' -Context $context 3>$null
    Assert (!$candidate.candidate -and $context.stopPass) 'Lost/invalid usage did not stop parent pass.'
    Assert ($context.usage.scans -eq 32 -and $context.usage.readBytes -eq 16385) 'Lost receipt refunded I/O.'
    $before=$events.Count
    $candidate=Get-ArtifactRetentionCandidate -Path 'E:/mock-only' -Context $context
    Assert ($events.Count -eq $before -and !$candidate.candidate) 'Stopped pass reused remaining allowance.'
  }
  foreach ($failure in @('Mock timeout','Mock process exception')) {
    function Invoke-ArtifactRetentionLocked { throw $failure }
    $context=New-MockReaderContext
    $candidate=Get-ArtifactRetentionCandidate -Path 'E:/mock-only' -Context $context 3>$null
    Assert (!$candidate.candidate -and $context.stopPass -and $context.usage.scans -eq 32) 'Failure lost debit.'
    Assert ($context.remainingReadBytes -eq 3615) 'Failure reused reserved read bytes.'
  }
  function Invoke-ArtifactRetentionLocked { $null }
  $events.Clear()
  $global:LASTEXITCODE=7
  Invoke-ArtifactRunEnd -Handle @{} -Success $true -WritersQuiescent $true 3>$null
  Assert ($events.Count -eq 0 -and $LASTEXITCODE -eq 7) 'Busy close started cleanup or changed exit.'

  function Invoke-ArtifactRetentionLocked { param($Request)
    $events.Add($Request.operation); $script:lastRequest=$Request; @{state='closed'} }
  $handle = @{path='E:/mock-only'; writer=@{lease='mock-lease'}}
  $null = & $complete -Handle $handle -Success $false
  Assert ($lastRequest.outcome -eq 'failed' -and !$lastRequest.ContainsKey('reference')) 'Close dropped refs.'
  $events.Clear()
  Invoke-ArtifactRunEnd -Handle $handle -Success $true -WritersQuiescent $true
  Assert (($events -join ',') -eq 'close,cleanup' -and $LASTEXITCODE -eq 7) 'Run-end order/count/exit changed.'
  $events.Clear()
  function Invoke-ArtifactSharedCleanup { $events.Add('cleanup'); throw 'Mock cleanup failure' }
  Invoke-ArtifactRunEnd -Handle $handle -Success $false -WritersQuiescent $true 3>$null
  Assert (($events -join ',') -eq 'close,cleanup' -and $LASTEXITCODE -eq 7) 'Cleanup failure changed command.'
  function Invoke-ArtifactRetentionLocked { throw 'Mock close failure' }
  $events.Clear()
  Invoke-ArtifactRunEnd -Handle $handle -Success $true -WritersQuiescent $true 3>$null
  Assert ($events.Count -eq 0 -and $LASTEXITCODE -eq 7) 'Close failure called cleanup.'
  $script:holdCloseAttempts=0
  function Invoke-ArtifactRetentionLocked { $script:holdCloseAttempts++; throw 'Must not close held lease' }
  Invoke-ArtifactRunEnd -Handle $handle -Success $true 3>$null
  $script:dependencyReady=$false
  Invoke-ArtifactRunEnd -Handle $handle -Success $true -WritersQuiescent $true 3>$null
  $unregistered=Start-ArtifactProducer -Temporary 'E:/AO-Scratch-NewFitlab/engine/temp/mock/run' `
    -Repository 'D:/must-not-query' -Command test 3>$null
  $notClosed=& $complete -Handle $handle -Success $true 3>$null
  Assert ($null -eq $unregistered -and $null -eq $notClosed) 'Missing dependency registered or closed.'
  $priorWarningPreference=$WarningPreference
  try {
    $WarningPreference='Stop'
    Invoke-ArtifactRunEnd -Handle $handle -Success $true 3>$null
  } finally { $WarningPreference=$priorWarningPreference }
  Assert ($holdCloseAttempts -eq 0 -and $LASTEXITCODE -eq 7) 'Unknown writer/dependency closed lease.'

  $pins=@{commit=('a'*40); entryBlob=('b'*40); budgetBlob=('c'*40)}
  $script:dependencyMode='valid'
  function git {
    $global:LASTEXITCODE=0
    if ($args[2] -eq 'diff') { if ($dependencyMode -eq 'dirty') { $global:LASTEXITCODE=1 }; return }
    if ($args[-1] -eq 'HEAD') { if ($dependencyMode -eq 'old') { return 'd'*40 }; return $pins.commit }
    if ($dependencyMode -eq 'missing' -and $args[-1] -eq 'HEAD:tools/cleanup-budget.ps1') {
      $global:LASTEXITCODE=1; return }
    $value=if ($args[-1] -like '*cleanup-budget.ps1') { $pins.budgetBlob } else { $pins.entryBlob }
    if ($dependencyMode -eq 'changed' -and $args[2] -eq 'hash-object') { return 'd'*40 }
    return $value
  }
  Assert ($null -eq (& $resolve)) 'Missing pins were inferred from stable disk.'
  foreach ($mode in @('old','dirty','changed','missing')) {
    $script:dependencyMode=$mode
    Assert ($null -eq (& $resolve -ReviewedDependency $pins)) 'Unreviewed/changed dependency accepted.'
  }
  $script:dependencyMode='valid'
  $admission=& $resolve -ReviewedDependency $pins
  Assert ($admission.Commit -eq $pins.commit -and $LASTEXITCODE -eq 7) 'Dependency pin/exit changed.'
  Assert ($null -eq (& $resolve -ReviewedDependency $pins -Producer)) 'Producer inferred missing paths pin.'
  $pins.pathsBlob=$pins.entryBlob
  Assert ($null -eq (& $resolve -ReviewedDependency $pins -Producer)) 'Absent/stale producer exports accepted.'
  function Get-Content { param($LiteralPath, [switch]$Raw)
    if ($LiteralPath -like '*cleanup-budget.ps1') { 'function Enter-CleanupPass { return $null }' }
    else { 'function Assert-CleanupPath { return $null }' } }
  function Get-Command { param($Name,$CommandType,$ErrorAction)
    $file=if ($Name -eq 'Enter-CleanupPass') { 'cleanup-budget.ps1' } else { 'cleanup-paths.ps1' }
    $path="D:/AI/Workspaces/NewFitlab/tools/$file"
    if ($script:exportMode -eq 'wrong-path') { $path="D:/unreviewed/$file" }
    $body=if ($script:exportMode -eq 'stale') { '{ return 1 }' } else { '{ return $null }' }
    $tokens=$null; $errors=$null
    $ast=[Management.Automation.Language.Parser]::ParseInput("function $Name $body", $path,
      [ref]$tokens, [ref]$errors)
    @{ScriptBlock=$ast.EndBlock.Statements[0].Body.GetScriptBlock()} }
  foreach ($mode in @('wrong-path','stale','valid')) {
    $script:exportMode=$mode
    $exports=& $resolve -ReviewedDependency $pins -Producer
    Assert (($null -ne $exports) -eq ($mode -eq 'valid')) 'Producer accepted unreviewed/stale export definition.'
  }
  $script:stableEntryCalls=0
  $sameThread=[Threading.Thread]::CurrentThread.ManagedThreadId
  function Invoke-ArtifactStableEntry { param($Entry)
    Assert ($Entry -eq 'D:/AI/Workspaces/NewFitlab/tools/cleanup-pilot.ps1') 'Not the real stable entry.'
    Assert ([Threading.Thread]::CurrentThread.ManagedThreadId -eq $sameThread) 'Spawned component thread.'
    $script:stableEntryCalls++ }
  $pending = & $shared
  Assert ($pending.State -eq 'run-end-cleanup-pending-shipped-834') 'Called old cleanup fallback.'
  Assert ($pending.Path -eq 'D:/AI/Workspaces/NewFitlab/tools/cleanup-pilot.ps1') 'Pending path is not stable.'
  Assert ($stableEntryCalls -eq 0) 'Pending bridge invoked old entry.'
  $null = & $shared -Admission $admission
  Assert ($stableEntryCalls -eq 1) 'Shared entry not called exactly once.'
  function Invoke-ArtifactRetentionLocked { param($Request)
    $script:lastRequest=$Request
    @{path=$Request.registration.path; writer=$Request.registration.writer} }
  function git { $global:LASTEXITCODE=0; '1234567890123456789012345678901234567890' }
  $script:dependencyReady=$true
  $beforeTemp=$env:TEMP
  $started = Start-ArtifactProducer -Temporary 'E:/AO-Scratch-NewFitlab/engine/temp/mock/run' `
    -Repository 'D:/source-only' -Command test -References @('PR890')
  Assert ($env:TEMP -eq $beforeTemp -and $LASTEXITCODE -eq 7) 'Bridge changed environment/exit.'
  Assert ($lastRequest.registration.references[0] -eq 'PR890') 'Explicit registration ref lost.'
  Assert ($lastRequest.registration.regeneration -like '*1234567890123456789012345678901234567890*') 'Not pinned.'
  Assert ($started.path -like 'E:/AO-Scratch-NewFitlab/engine/temp/mock/run/ne-test-*') 'Path not exclusive-new.'
  $parseErrors=$null; $tokens=$null
  $ast=[Management.Automation.Language.Parser]::ParseFile(
    (Join-Path $PSScriptRoot '../../ne.ps1'), [ref]$tokens, [ref]$parseErrors)
  Assert (!$parseErrors) 'ne.ps1 did not parse.'
  $mainTry=$ast.EndBlock.Statements | Where-Object { $_ -is [Management.Automation.Language.TryStatementAst] }
  $producer=$mainTry.Body.Statements | Where-Object {
    $_ -is [Management.Automation.Language.IfStatementAst] -and $_.Extent.Text -match '\$storageAdmitted -and' }
  $producerBlock=[scriptblock]::Create($producer.Extent.Text)
  function Start-ArtifactProducer { $events.Add('register'); @{path='E:/mock-only/registered'} }
  function Set-RunStorageArguments { $events.Add('refresh-storage') }
  $env:NENGINE_CI_SCRATCH_ROOT='E:/AO-Scratch-NewFitlab'
  foreach ($case in @(@($false,'nonperformance','ci',0), @($true,'performance','ci',0),
      @($true,'nonperformance','bench',0), @($true,'nonperformance','test',2))) {
    $storageAdmitted,$env:NENGINE_CI_PATH_MODE,$Command,$count=$case
    $events.Clear()
    . $producerBlock
    Assert ($events.Count -eq $count) 'Producer crossed preflight/performance boundary.'
  }
  Assert ($env:TEMP -eq 'E:/mock-only/registered' -and $env:TMP -eq $env:TEMP) 'Overrides not applied together.'
  $finally=$mainTry.Finally.Extent.Text
  Assert ($finally.IndexOf('Stop-RunMonitor') -lt $finally.IndexOf('Invoke-ArtifactRunEnd')) 'Monitor still active.'
  Assert ($finally.IndexOf('Invoke-ArtifactRunEnd') -gt $finally.IndexOf('Pop-Location')) 'Run-end precedes restore.'
  $monitorDefinition=$ast.EndBlock.Statements | Where-Object {
    $_ -is [Management.Automation.Language.FunctionDefinitionAst] -and $_.Name -eq 'Stop-RunMonitor' }
  . ([scriptblock]::Create($monitorDefinition.Extent.Text))
  function New-Item { $null }
  $env:NENGINE_DIAGNOSTICS_DIR='E:/mock-only'
  foreach ($sequence in @(@($true), @($false,$true), @($false,$false))) {
    $script:diagnosticMonitor=[pscustomobject]@{Waits=[Collections.Generic.Queue[bool]]::new(); Killed=$false}
    foreach ($value in $sequence) { $diagnosticMonitor.Waits.Enqueue($value) }
    $diagnosticMonitor | Add-Member ScriptMethod WaitForExit { param($Timeout) $this.Waits.Dequeue() }
    $diagnosticMonitor | Add-Member ScriptMethod Kill { $this.Killed=$true }
    $diagnosticMonitor | Add-Member ScriptMethod Dispose { }
    $script:artifactWritersQuiescent=$false
    try { Stop-RunMonitor } catch { Assert ($sequence[-1] -eq $false) 'Monitor exit failed unexpectedly.' }
    Assert ($artifactWritersQuiescent -eq $sequence[-1]) 'Unknown/killed writer treated as quiescent.'
  }
  function Stop-RunMonitor { throw 'Mock monitor warning/unknown' }
  $monitorIf=$mainTry.Finally.Statements | Where-Object {
    $_ -is [Management.Automation.Language.IfStatementAst] -and $_.Extent.Text -match '^if \(\$diagnosticMonitor\)' }
  $script:artifactWritersQuiescent=$true
  . ([scriptblock]::Create($monitorIf.Extent.Text)) 3>$null
  Assert (!$artifactWritersQuiescent) 'Finally warning failed to retain writer lease.'
  'Artifact bridge mocks passed: short-lock, reader, close, once-only entry, exit, source pin; no physical I/O.'
} finally {
  $global:LASTEXITCODE=$originalExit
  $env:TEMP=$originalTemp; $env:TMP=$originalTmp
  $env:NENGINE_CI_SCRATCH_ROOT=$originalRoot; $env:NENGINE_CI_PATH_MODE=$originalMode
  $env:NENGINE_DIAGNOSTICS_DIR=$originalDiagnostics; $env:NENGINE_DIAGNOSTICS_MONITOR=$originalMonitor
}
