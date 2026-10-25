param([string]$Directory)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../../tools/cleanup-paths.ps1')
. (Join-Path $PSScriptRoot '../../tools/cleanup-gui.ps1')
function Assert([bool]$Value, [string]$Message) { if (!$Value) { throw $Message } }
$root = Get-CleanupAbsolutePath $Directory
$thread = [Threading.Thread]::CurrentThread.ManagedThreadId
$mutexName = 'Local\AO-CleanupGuiFixture-' + [IO.Path]::GetFileName($root)
$scriptText = @'
param($RemainingSeconds,$RemainingScanEntries,$RemainingReadBytes,$RemainingDeleteFiles,$RemainingDeleteBytes,
  [switch]$AuditOnly)
if ([Threading.Thread]::CurrentThread.ManagedThreadId -ne __THREAD__) { throw 'Not the parent PS thread.' }
$mutex = [Threading.Mutex]::new($false, '__MUTEX__')
if (!$mutex.WaitOne(0)) { throw 'Same-thread fixture mutex was not reentrant.' }
try {
  $mode = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'mode.txt'))
  if ($mode -eq 'error') { throw 'Synthetic component failure' }
  $options = @{Seconds=$RemainingSeconds;Scan=$RemainingScanEntries;Read=$RemainingReadBytes;
    Files=$RemainingDeleteFiles;Bytes=$RemainingDeleteBytes;Audit=[bool]$AuditOnly}
  $scan=3; $read=11; $files=2; $bytes=13
  if (!$RemainingSeconds -or !$RemainingScanEntries -or !$RemainingReadBytes -or
    !$RemainingDeleteFiles -or !$RemainingDeleteBytes) { $scan=0; $read=0; $files=0; $bytes=0 }
  if ($mode -eq 'overrun') { $scan=$RemainingScanEntries+1 }
  # Clearly synthetic ledger data: this test component does not delete any file.
  [pscustomobject]@{format='newfitlab-gui-retention-pass-v1';status=$mode;scanEntries=$scan;readBytes=$read;
    deletedFiles=$files;deletedBytes=$bytes;received=$options}
} finally { $mutex.ReleaseMutex(); $mutex.Dispose() }
'@
$scriptText = $scriptText.Replace('__THREAD__', [string]$thread).Replace('__MUTEX__', $mutexName)
[IO.File]::WriteAllText((Join-Path $root 'Invoke-GuiArtifactRetention.ps1'), $scriptText)
foreach ($name in @('Clear-AoArchivedScreenshots.ps1','Test-ArchivedScreenshots.ps1')) {
  [IO.File]::WriteAllText((Join-Path $root $name), '# Isolated fixture, not the production GUI component.')
}
$files = foreach ($name in @('Invoke-GuiArtifactRetention.ps1','Clear-AoArchivedScreenshots.ps1',
  'Test-ArchivedScreenshots.ps1')) {
  $path = Join-Path $root $name
  @{path=$name;bytes=(Get-Item -LiteralPath $path).Length;sha256=(Get-FileHash -LiteralPath $path).Hash}
}
$manifest = @{format='newfitlab-gui-retention-deployment-v1';commit='fixture';
  entry='Invoke-GuiArtifactRetention.ps1';mutex='Global\AO-NewFitlab-ArtifactRetention-v1';files=@($files)}
$manifestPath = Join-Path $root 'deployment-manifest.json'
[IO.File]::WriteAllText($manifestPath, ($manifest | ConvertTo-Json -Depth 5))
$binding = @{Root=$root;Commit='fixture';ManifestHash=(Get-FileHash -LiteralPath $manifestPath).Hash}
$identityBytes = (Get-Item -LiteralPath $manifestPath).Length + ($files | Measure-Object bytes -Sum).Sum
$modePath = Join-Path $root 'mode.txt'
[IO.File]::WriteAllText($modePath, 'normal')
$script:CleanupBudget831 = New-CleanupBudget
$budget = $script:CleanupBudget831
$budget.Entries=7; $budget.Deletes=5; $budget.DeletedEntries=4; $budget.RemovedBytes=17; $budget.ReadBytes=19
$mutex = [Threading.Mutex]::new($false, $mutexName)
Assert ($mutex.WaitOne(0)) 'Could not hold the private fixture mutex'
try {
  $first = Invoke-CleanupGuiRetention -Binding $binding -Apply
  $sent = $first.Result.received
  Assert ($sent.Seconds -gt 0 -and $sent.Seconds -le 90) 'GUI time allowance was refreshed/invalid'
  Assert ($sent.Scan -eq 9989 -and $sent.Files -eq 1995 -and $sent.Bytes -eq 4GB) 'GUI grants were refreshed'
  Assert ($sent.Read -eq 8GB-19-$identityBytes) 'Identity reads did not consume shared read budget'
  Assert (!$sent.Audit) 'Apply was replaced with an audit'
  Assert ($budget.Entries -eq 14 -and $budget.Deletes -eq 7) 'GUI scan/delete counters were not deducted'
  Assert ($budget.DeletedEntries -eq 6 -and $budget.RemovedBytes -eq 30) 'GUI actual results were lost'
  Assert ($budget.ReadBytes -eq 19+$identityBytes+11) 'GUI actual read bytes were lost'
  $second = Invoke-CleanupGuiRetention -Binding $binding
  Assert ($second.Result.received.Scan -eq 9982 -and $second.Result.received.Files -eq 1993) 'Second call reset grants'
  Assert $second.Result.received.Audit 'Dry-run lost AuditOnly'
  $budget.Deletes=$budget.MaxDeletes
  $zero = Invoke-CleanupGuiRetention -Binding $binding -Apply
  Assert ($zero.Result.received.Files -eq 0 -and $zero.Result.deletedFiles -eq 0) 'Zero allowance was expanded'
  $script:CleanupBudget831 = New-CleanupBudget
  [IO.File]::WriteAllText($modePath, 'overrun')
  $failed = $false
  try { $null = Invoke-CleanupGuiRetention -Binding $binding -Apply } catch { $failed=$true }
  Assert ($failed -and $script:CleanupBudget831.Reason) 'Invalid returned ledger did not stop shared work'
  $script:CleanupBudget831 = New-CleanupBudget
  [IO.File]::WriteAllText($modePath, 'error')
  $failed = $false
  try { $null = Invoke-CleanupGuiRetention -Binding $binding -Apply } catch { $failed=$true }
  Assert ($failed -and $script:CleanupBudget831.Reason) 'Missing result silently reused unknown capacity'
  $script:CleanupBudget831 = New-CleanupBudget
  $binding.ManifestHash='0' * 64
  $failed = $false
  try { $null = Invoke-CleanupGuiRetention -Binding $binding -Apply } catch { $failed=$true }
  Assert ($failed -and !$script:CleanupBudget831.Reason) 'Changed identity entered GUI or halted unrelated roots'
} finally { $mutex.ReleaseMutex(); $mutex.Dispose(); $script:CleanupBudget831=$null }
Write-Output 'Pinned GUI same-thread/shared-budget fixture passed; no production GUI invocation/deletion.'
