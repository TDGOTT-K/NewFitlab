# Write-free selection-only regression. Virtual names/metadata, no physical fixture or deletion proof.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../../tools/cleanup-paths.ps1')
function Assert([bool]$Value, [string]$Message) { if (!$Value) { throw $Message } }
function Join-Path([string]$Path, [string]$ChildPath) { return [IO.Path]::Combine($Path, $ChildPath) }
$script:virtualRoot831 = 'Z:\AO-selection-memory-only'
$script:roots831 = @($script:virtualRoot831)
$script:names831 = @(1..25 | ForEach-Object { 'slot-{0:D2}' -f $_ })
$script:originalBudget831 = ${function:Assert-CleanupBudget}
function Assert-CleanupBudget {
  param([string]$Kind='Check', [long]$Bytes=0)
  if ($Kind -eq 'Entries' -and $script:interrupt831 -and $script:CleanupBudget831.Entries -ge 5) {
    $script:interrupt831=$false
    $script:CleanupBudget831.RootReason='Synthetic root-slice interruption'
    throw [OperationCanceledException]::new('Synthetic root-slice interruption')
  }
  & $script:originalBudget831 $Kind $Bytes
}
function Assert-CleanupPath([string]$Root, [string]$Path) {
  $full = Get-CleanupAbsolutePath $Path
  if ($Root -notin $script:roots831 -or
    !$full.StartsWith($Root + '\', 'OrdinalIgnoreCase')) { throw "Virtual boundary mismatch: $Root -> $full" }
  return $full
}
function Get-CleanupDirectoryEntries([string]$Root, [string]$Pattern='*') {
  if ($Root -notin $script:roots831) { throw 'No physical enumeration admitted by memory fixture' }
  $paths = [Collections.Generic.List[string]]::new()
  $prefix = $Pattern.Substring(0, $Pattern.Length - 1)
  foreach ($name in $script:names831) {
    if ($name.StartsWith($prefix, 'OrdinalIgnoreCase')) { $paths.Add((Join-Path $Root $name)) }
  }
  return ,$paths
}
function Get-Item {
  param([string]$LiteralPath, [switch]$Force, [string]$ErrorAction)
  $name = [IO.Path]::GetFileName($LiteralPath)
  if ($name -notin $script:names831 -or [IO.Path]::GetDirectoryName($LiteralPath) -notin $script:roots831) {
    throw 'No physical metadata admitted by memory fixture'
  }
  return [pscustomobject]@{Name=$name;FullName=$LiteralPath;PSIsContainer=$true}
}
function Test-Path {
  param([string]$LiteralPath)
  if ([IO.Path]::GetDirectoryName($LiteralPath) -notin $script:roots831) { throw 'Not a virtual path' }
  return [IO.Path]::GetFileName($LiteralPath) -in $script:names831
}
function Get-CleanupTree { throw 'No physical tree inspection admitted by selection-only fixture' }
function Remove-CleanupTree { throw 'No deletion admitted by selection-only fixture' }
function State {
  return @{Available=$true;ProtectedPaths=$script:roots831;Sessions=@()}
}
foreach ($initial in @('', 'slot-24', 'interrupt', 'interrupt-partition', 'missing-retry')) {
  $progress = New-CleanupProgress
  $progress.After[$script:virtualRoot831] = $(if ($initial -eq 'slot-24') { $initial } else { '' })
  if ($initial -eq 'missing-retry') {
    $progress.Retry[$script:virtualRoot831] = @('slot-01') + @(1..24 | ForEach-Object { "absent-$_" })
  }
  $script:interrupt831 = $initial -eq 'interrupt'
  $seen = @()
  foreach ($pass in 1..160) {
    $script:CleanupBudget831 = New-CleanupBudget -Entries 20 -Candidates 80
    if ($initial -eq 'interrupt-partition' -and $pass -eq 2) { $script:interrupt831=$true }
    $rows = @(Invoke-CleanupRetention @($script:virtualRoot831) ${function:State} -Progress $progress -Apply)
    Assert ($script:CleanupBudget831.Entries -le 20) 'Scan cap exceeded'
    Assert ($script:CleanupBudget831.Candidates -le 80) 'Candidate cap exceeded'
    Assert (@($rows | Where-Object State -eq 'removed').Count -eq 0) 'Unexpected destructive branch'
    $seen += @($rows | Where-Object State -eq 'protected' | ForEach-Object Path)
    $json = $progress | ConvertTo-Json -Depth 8 -Compress
    Assert ([Text.Encoding]::UTF8.GetByteCount($json) -le 16KB) 'Cursor size bound exceeded'
    $progress = $json | ConvertFrom-Json -AsHashtable
    Assert-CleanupDiscoveryProgress $progress @($script:virtualRoot831)
    if (@($seen | Sort-Object -Unique).Count -eq 25) { break }
  }
  Assert (@($seen | Sort-Object -Unique).Count -eq 25) "Selection froze: cursor=$initial, seen=$($seen.Count)"
  Write-Output "Write-free selection case '$initial' reached25/25 in$pass passes; physical proof NOT performed."
}
$script:names831 = @(1..85 | ForEach-Object { 'slot-{0:D2}' -f $_ })
$progress = New-CleanupProgress
$seen = @()
foreach ($pass in 1..2) {
  $script:CleanupBudget831 = New-CleanupBudget
  $rows = @(Invoke-CleanupRetention $script:roots831 ${function:State} -Progress $progress -Apply)
  Assert ($script:CleanupBudget831.Candidates -eq 80) 'The80candidate page cap changed'
  $seen += @($rows | Where-Object State -eq 'protected' | ForEach-Object Path)
  $progress = $progress | ConvertTo-Json -Depth 8 -Compress | ConvertFrom-Json -AsHashtable
  Assert-CleanupDiscoveryProgress $progress $script:roots831
}
Assert (@($seen | Sort-Object -Unique).Count -eq 85) 'Protected80child prefix hid the later5children'
$script:roots831 = @('one','two','three') | ForEach-Object { Join-Path $script:virtualRoot831 $_ }
$script:names831 = @(1..90 | ForEach-Object { 'slot-{0:D2}' -f $_ })
$progress = New-CleanupProgress
$seen = @()
foreach ($pass in 1..2) {
  $script:CleanupBudget831 = New-CleanupBudget
  $rows = @(Invoke-CleanupRetention $script:roots831 ${function:State} -Progress $progress -Apply)
  $summaries = @($rows | Where-Object State -eq 'summary')
  Assert ($script:CleanupBudget831.Candidates -eq 80) 'Root fairness expanded the shared cap'
  Assert ($summaries.Count -eq 3) 'An authorized virtual root was omitted'
  Assert ($summaries[0].Path -eq $script:roots831[$pass-1]) 'First root did not rotate'
  foreach ($root in $script:roots831) {
    Assert (($summaries | Where-Object Path -eq $root).Candidates -gt 0) 'Root starved'
  }
  $paths = @($rows | Where-Object State -eq 'protected' | ForEach-Object Path)
  Assert (@($paths | Where-Object { $_ -in $seen }).Count -eq 0) 'Fair roots repeated the retained prefix'
  $seen += $paths
  $progress = $progress | ConvertTo-Json -Depth 8 -Compress | ConvertFrom-Json -AsHashtable
  Assert-CleanupDiscoveryProgress $progress $script:roots831
}
Write-Output 'Write-free85child/two-pass and3root fairness passed; physical proof NOT performed.'
$script:CleanupBudget831=$null
