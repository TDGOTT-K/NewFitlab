# Pure in-process mocks. No real mutex, scratch write, subprocess store or cleanup pass.
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '../../tools/artifact-run.ps1')
function Assert($Value, [string]$Message) { if (!$Value) { throw $Message } }
$locked = ${function:Invoke-ArtifactRetentionLocked}
$complete = ${function:Complete-ArtifactProducer}
$shared = ${function:Invoke-ArtifactSharedCleanup}
$originalExit = $LASTEXITCODE
$originalTemp=$env:TEMP
$originalTmp=$env:TMP
$originalRoot=$env:NENGINE_CI_SCRATCH_ROOT
$originalMode=$env:NENGINE_CI_PATH_MODE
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

  $script:events = [Collections.Generic.List[string]]::new()
  function Invoke-ArtifactSharedCleanup { $events.Add('cleanup'); $global:LASTEXITCODE=81 }
  function Invoke-ArtifactRetentionLocked { $null }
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
  Invoke-ArtifactRunEnd -Handle @{} -Success $true 3>$null
  Assert ($events.Count -eq 0 -and $LASTEXITCODE -eq 7) 'Busy close started cleanup or changed exit.'

  function Invoke-ArtifactRetentionLocked { param($Request)
    $events.Add($Request.operation); $script:lastRequest=$Request; @{state='closed'} }
  $handle = @{path='E:/mock-only'; writer=@{lease='mock-lease'}}
  $null = & $complete -Handle $handle -Success $false
  Assert ($lastRequest.outcome -eq 'failed' -and !$lastRequest.ContainsKey('reference')) 'Close dropped refs.'
  $events.Clear()
  Invoke-ArtifactRunEnd -Handle $handle -Success $true
  Assert (($events -join ',') -eq 'close,cleanup' -and $LASTEXITCODE -eq 7) 'Run-end order/count/exit changed.'
  $events.Clear()
  function Invoke-ArtifactSharedCleanup { $events.Add('cleanup'); throw 'Mock cleanup failure' }
  Invoke-ArtifactRunEnd -Handle $handle -Success $false 3>$null
  Assert (($events -join ',') -eq 'close,cleanup' -and $LASTEXITCODE -eq 7) 'Cleanup failure changed command.'
  function Invoke-ArtifactRetentionLocked { throw 'Mock close failure' }
  $events.Clear()
  Invoke-ArtifactRunEnd -Handle $handle -Success $true 3>$null
  Assert ($events.Count -eq 0 -and $LASTEXITCODE -eq 7) 'Close failure called cleanup.'

  $script:sharedBudgetAvailable=$false
  function Test-Path { param($LiteralPath, $PathType)
    Assert ($LiteralPath.Replace('\','/') -eq 'D:/AI/Workspaces/NewFitlab/tools/cleanup-budget.ps1') 'Local gate.'
    Assert ($PathType -eq 'Leaf') 'Shared entry capability type lost.'
    $script:sharedBudgetAvailable }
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
  $script:sharedBudgetAvailable=$true
  $null = & $shared
  Assert ($stableEntryCalls -eq 1) 'Shared entry not called exactly once.'
  Remove-Item Function:Test-Path
  function Invoke-ArtifactRetentionLocked { param($Request)
    $script:lastRequest=$Request
    @{path=$Request.registration.path; writer=$Request.registration.writer} }
  function git { $global:LASTEXITCODE=0; '1234567890123456789012345678901234567890' }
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
  Assert ($finally.IndexOf('Invoke-ArtifactRunEnd') -lt $finally.IndexOf('$env:TEMP=$priorTemp')) 'Restore moved.'
  'Artifact bridge mocks passed: short-lock, reader, close, once-only entry, exit, source pin; no physical I/O.'
} finally {
  $global:LASTEXITCODE=$originalExit
  $env:TEMP=$originalTemp; $env:TMP=$originalTmp
  $env:NENGINE_CI_SCRATCH_ROOT=$originalRoot; $env:NENGINE_CI_PATH_MODE=$originalMode
}
