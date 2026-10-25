# Owned-helper and frozen reader boundary mocks only: no process launch, mutex or artifact writes.
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '../../tools/artifact-run.ps1')
function Assert($Value, [string]$Message) { if (!$Value) { throw $Message } }
function Start-ArtifactStoreProcess { param($StartInfo) $script:process }
foreach ($case in @('exited','terminated','unknown','kill-race','kill-denied')) {
  $script:process=[pscustomobject]@{HasExited=($case -eq 'exited'); ExitCode=0; Kills=0; Disposals=0;
    Waits=[Collections.Generic.List[int]]::new(); Mode=$case}
  $stream=[pscustomobject]@{}
  $stream | Add-Member ScriptMethod ReadToEndAsync { [Threading.Tasks.Task]::FromResult('{}') }
  $inputStream=[pscustomobject]@{}
  $inputStream | Add-Member ScriptMethod WriteLineAsync { param($Value) [Threading.Tasks.Task]::CompletedTask }
  $inputStream | Add-Member ScriptMethod Close { }
  $process | Add-Member NoteProperty StandardInput $inputStream
  $process | Add-Member NoteProperty StandardOutput $stream
  $process | Add-Member NoteProperty StandardError $stream
  $process | Add-Member ScriptMethod WaitForExit { param($Milliseconds)
    $this.Waits.Add($Milliseconds)
    $this.HasExited=($this.Mode -eq 'exited' -or ($this.Waits.Count -eq 2 -and
      $this.Mode -in @('terminated','kill-race')))
    return $this.HasExited }
  $process | Add-Member ScriptMethod Kill { param($Tree)
    Assert $Tree 'Not terminating only the owned helper tree.'; $this.Kills++
    if ($this.Mode -like 'kill-*') { throw 'Mock kill race or denial' } }
  $process | Add-Member ScriptMethod Dispose { $this.Disposals++ }
  $message=''
  try { $null=Invoke-ArtifactStore -Request @{operation='close'} -Seconds 0.5 }
  catch { $message=$_.ToString() }
  Assert ($process.Disposals -eq 1) 'Helper handle not disposed after bounded termination.'
  Assert (@($process.Waits | Where-Object { $_ -lt 0 -or $_ -gt 500 }).Count -eq 0) 'Unbounded/new timeout.'
  if ($case -eq 'exited') {
    Assert ($message -eq '' -and $process.Kills -eq 0 -and $process.Waits.Count -eq 1) 'Exited helper killed.'
  } else {
    Assert ($process.Kills -eq 1 -and $process.Waits.Count -eq 2) 'Kill lacked bounded exit confirmation.'
    $expected=if ($case -in @('unknown','kill-denied')) { '*exit unconfirmed*' } else { '*I/O deadline*' }
    Assert ($message -like $expected) 'Unknown helper exit was accepted or original timeout lost.'
  }
}
$clock=[Diagnostics.Stopwatch]::StartNew()
try { Stop-ArtifactStoreProcess -Process $process -Clock $clock -Seconds 0 } catch { }
Assert ($process.Waits[-1] -eq 0) 'Expired caller received a fresh termination allowance.'
$marker='E:\AO-Scratch-NewFitlab\engine\temp\mock\run\artifact\artifact-retention.v1.json'
$script:calls=0
function Invoke-ArtifactRetentionLocked { param($Request, $RemainingSeconds)
  $script:calls++; $script:lastRequest=$Request
  if ($script:failHelper) { throw 'Owned artifact helper exit unconfirmed' }
  $script:receipt }
$script:receipt=@{result=@{Status='record'; Record=@{schemaVersion='artifact-retention-v1';
  path=[IO.Path]::GetDirectoryName($marker)}; Detail='identity-bound-registration'};
  usage=@{scans=19L;readBytes=512L;seconds=[double]0}}
$argsForReader=@{LiteralPath=$marker;RemainingSeconds=1;RemainingScanEntries=32L;RemainingReadBytes=16385L}
$result=Get-ArtifactRetentionRecord @argsForReader
Assert ($result.Status -eq 'record' -and $result.Count -eq 5) 'Frozen reader result shape changed.'
Assert ($result.ScanEntries -eq 19 -and $result.ReadBytes -eq 512) 'Record I/O usage lost.'
Assert ($lastRequest.operation -eq 'record' -and $lastRequest.path -eq $marker) 'Literal marker not bound.'
foreach ($field in @('RemainingSeconds','RemainingScanEntries','RemainingReadBytes')) {
  $limited=$argsForReader.Clone(); $limited[$field]=0; $before=$calls
  $result=Get-ArtifactRetentionRecord @limited
  Assert ($calls -eq $before -and $result.ScanEntries -eq 0 -and $result.ReadBytes -eq 0) 'Zero budget did I/O.'
}
foreach ($status in @('missing','invalid','unknown')) {
  $receipt.result=@{Status=$status;Record=$null;Detail='retain'}
  $result=Get-ArtifactRetentionRecord @argsForReader
  Assert ($result.Status -eq $status -and $result.ScanEntries -eq 19) 'Retained status lost usage.'
}
foreach ($failure in @('missing-usage','unconfirmed-exit','bad-shape')) {
  $script:failHelper=($failure -eq 'unconfirmed-exit')
  if ($failure -eq 'missing-usage') { $receipt=@{result=@{Status='unknown';Record=$null;Detail='retain'}} }
  if ($failure -eq 'bad-shape') {
    $receipt=@{result=@{Status='record';Record=$null;Detail='invalid'};
      usage=@{scans=1L;readBytes=1L;seconds=[double]0}} }
  $result=Get-ArtifactRetentionRecord @argsForReader 3>$null
  Assert ($result.Status -eq 'unknown' -and $null -eq $result.Record) 'Uncertain record released.'
  Assert ($null -eq $result.ScanEntries -and $null -eq $result.ReadBytes -and
    $result.Detail -like '*stop-parent-pass*') 'Incomplete ledger reusable as zero consumption.'
}
$before=$calls
$result=Get-ArtifactRetentionRecord @argsForReader -LiteralPath 'relative/artifact-retention.v1.json'
Assert ($result.Status -eq 'invalid' -and $result.ScanEntries -eq 0 -and $calls -eq $before) 'Relative path read.'
'Frozen reader and owned-helper boundary mocks passed; no physical I/O.'
