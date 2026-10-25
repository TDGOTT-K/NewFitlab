# Write-free synthetic adapter proof only: no deployed hook, real identity read, lock or deletion is invoked.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../../tools/cleanup-paths.ps1')
. (Join-Path $PSScriptRoot '../../tools/cleanup-gui.ps1')
function Assert([bool]$Value, [string]$Message) { if (!$Value) { throw $Message } }
function Join-Path([string]$Path, [string]$ChildPath) { return [IO.Path]::Combine($Path, $ChildPath) }
$binding = @{Root='Z:\AO-gui-memory-only';Commit='synthetic';ManifestHash='synthetic-manifest'}
$manifest = @{format='newfitlab-gui-retention-deployment-v1';commit=$binding.Commit;
  entry='Invoke-GuiArtifactRetention.ps1';mutex='Global\AO-NewFitlab-ArtifactRetention-v1';files=@()}
$script:guiBuffers831 = @{}
foreach ($name in @('Invoke-GuiArtifactRetention.ps1','Clear-AoArchivedScreenshots.ps1',
  'Test-ArchivedScreenshots.ps1')) {
  $script:guiBuffers831[$name] = [Text.Encoding]::UTF8.GetBytes('Synthetic data, never executable.')
  $manifest.files += @{path=$name;sha256='synthetic';bytes=$script:guiBuffers831[$name].Length}
}
$script:guiBuffers831['deployment-manifest.json'] = [Text.Encoding]::UTF8.GetBytes(
  ($manifest | ConvertTo-Json -Depth 5 -Compress))
$identityBytes = ($script:guiBuffers831.Values | ForEach-Object Length | Measure-Object -Sum).Sum
function Read-CleanupGuiFile([string]$Root, [string]$Name, [string]$Hash, $Held) {
  if ($Root -ne $binding.Root -or !$script:guiBuffers831.Contains($Name)) { throw 'No physical read admitted' }
  Assert-CleanupBudget Entries
  Register-CleanupReadBytes $script:guiBuffers831[$Name].Length
  return ,$script:guiBuffers831[$Name]
}
$thread = [Threading.Thread]::CurrentThread.ManagedThreadId
$script:guiCalls831 = 0
$script:guiMode831 = 'normal'
function Invoke-CleanupGuiHook([string]$Path, [hashtable]$Options) {
  Assert ($Path -eq (Join-Path $binding.Root $manifest.entry)) 'Unexpected hook command'
  Assert ([Threading.Thread]::CurrentThread.ManagedThreadId -eq $thread) 'Not the adapter caller thread'
  $script:guiCalls831++
  if ($script:guiMode831 -eq 'error') { throw 'Synthetic missing ledger' }
  $scan=3; $read=11; $files=2; $bytes=13
  if (!$Options.RemainingSeconds -or !$Options.RemainingScanEntries -or !$Options.RemainingReadBytes -or
    !$Options.RemainingDeleteFiles -or !$Options.RemainingDeleteBytes) { $scan=0; $read=0; $files=0; $bytes=0 }
  if ($script:guiMode831 -eq 'overrun') { $scan=$Options.RemainingScanEntries+1 }
  return @{format='newfitlab-gui-retention-pass-v1';status=$script:guiMode831;scanEntries=$scan;
    readBytes=$read;deletedFiles=$files;deletedBytes=$bytes;received=$Options}
}
$script:CleanupBudget831 = New-CleanupBudget
$budget = $script:CleanupBudget831
$budget.Entries=7; $budget.Deletes=5; $budget.DeletedEntries=4; $budget.RemovedBytes=17; $budget.ReadBytes=19
$first = Invoke-CleanupGuiRetention -Binding $binding -Apply
$sent = $first.Result.received
Assert ($sent.RemainingSeconds -gt 0 -and $sent.RemainingSeconds -le 90) 'Elapsed allowance refreshed'
Assert ($sent.RemainingScanEntries -eq 9989 -and $sent.RemainingDeleteFiles -eq 1995) 'Counts refreshed'
Assert ($sent.RemainingReadBytes -eq 8GB-19-$identityBytes) 'Identity read allowance refreshed'
Assert ($sent.RemainingDeleteBytes -eq 4GB -and !$sent.AuditOnly) 'Wrong byte/apply grant'
Assert ($budget.Entries -eq 14 -and $budget.Deletes -eq 7) 'Actual counters lost'
Assert ($budget.DeletedEntries -eq 6 -and $budget.RemovedBytes -eq 30) 'Actual deletion ledger lost'
Assert ($budget.ReadBytes -eq 19+$identityBytes+11) 'Actual read ledger lost'
$second = Invoke-CleanupGuiRetention -Binding $binding
Assert ($second.Result.received.RemainingScanEntries -eq 9982) 'Repeated grant refreshed'
Assert $second.Result.received.AuditOnly 'Audit flag lost'
$budget.Deletes=$budget.MaxDeletes
$zero = Invoke-CleanupGuiRetention -Binding $binding -Apply
Assert ($zero.Result.received.RemainingDeleteFiles -eq 0 -and $zero.Result.deletedFiles -eq 0) 'Zero expanded'
foreach ($mode in @('overrun','error','stopped')) {
  $script:CleanupBudget831 = New-CleanupBudget
  $script:guiMode831=$mode
  $failed=$false
  try { $null=Invoke-CleanupGuiRetention -Binding $binding -Apply } catch { $failed=$true }
  Assert ([bool]$script:CleanupBudget831.Reason) 'Uncertain/stopped component reused remaining capacity'
  Assert ($failed -eq ($mode -ne 'stopped')) 'Stopped/result validation contract changed'
}
Assert ($script:guiCalls831 -eq 6) 'Unexpected number of synthetic command calls'
$script:CleanupBudget831=$null
Write-Output 'Write-free GUI ledger6/6 scenarios passed; real binding/lock/physical proof NOT performed.'
