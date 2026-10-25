param([string]$Directory)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../../tools/cleanup-paths.ps1')
function Assert([bool]$Value, [string]$Message) { if (!$Value) { throw $Message } }
$base = Get-CleanupAbsolutePath $Directory
$script:sessions = @()
$script:protected = @((Join-Path $base 'external-keep'))
function State { return @{ Available=$true; ProtectedPaths=$script:protected; Sessions=$script:sessions } }
function Fixture([string]$Root, [string]$Name) {
  $path = Join-Path $Root $Name
  $null = New-Item -ItemType Directory -Path $path -Force
  [IO.File]::WriteAllText((Join-Path $path 'dump.txt'), 'fixture')
  $stamp = [datetime]::UtcNow.AddDays(-4)
  foreach ($item in (Get-CleanupTree $Root $path).Items) {
    $item.CreationTimeUtc = $stamp
    $item.LastWriteTimeUtc = $stamp
  }
  $script:sessions += @{ id=$Name; isTerminated=$true; prs=@() }
  return $path
}
$root = Join-Path $base 'large'
$null = New-Item -ItemType Directory -Path $root
foreach ($number in 1..85) { $null = Fixture $root ('worker-{0:D3}' -f $number) }
$children = @([IO.Directory]::EnumerateDirectories($root))
foreach ($index in 0..79) {
  if ($index % 2) { $script:protected += $children[$index] } else {
    (Get-Item -LiteralPath $children[$index]).LastWriteTimeUtc = [datetime]::UtcNow
  }
}
$progress = New-CleanupProgress
$cursor = Join-Path $base 'cursor.json'
$script:CleanupBudget831 = New-CleanupBudget
$first = @(Invoke-CleanupRetention @($root) ${function:State} -Progress $progress -Apply)
Assert ($script:CleanupBudget831.Candidates -eq 80) 'First pass exceeded/changed the80candidate cap'
Assert (@($first | Where-Object State -eq 'removed').Count -eq 0) 'Protected/fresh prefix was removed'
Save-CleanupProgress $cursor $progress
$progress = Read-CleanupProgress $cursor @($root)
$script:CleanupBudget831 = New-CleanupBudget
$second = @(Invoke-CleanupRetention @($root) ${function:State} -Progress $progress -Apply)
Assert (@($second | Where-Object State -eq 'removed').Count -eq 5) 'Later eligible page was starved'
Assert ($script:CleanupBudget831.Candidates -le 80) 'Continuation expanded the candidate budget'
foreach ($path in $children[0..79]) { Assert (Test-Path -LiteralPath $path) 'Prefix protection changed' }
# Removed cursor entry wraps safely; it cannot become deletion authority.
$progress.After[(Get-CleanupAbsolutePath $root)] = [IO.Path]::GetFileName($children[84])
$script:CleanupBudget831 = New-CleanupBudget
$again = @(Invoke-CleanupRetention @($root) ${function:State} -Progress $progress -Apply)
Assert (@($again | Where-Object State -eq 'removed').Count -eq 0) 'Wrap removed a retained prefix'
Assert ($script:CleanupBudget831.Candidates -eq 80) 'Missing cursor omitted the bounded wrap page'
$script:CleanupBudget831 = $null
$roots = @('one', 'two', 'three') | ForEach-Object { Join-Path $base $_ }
foreach ($item in $roots) {
  $null = New-Item -ItemType Directory -Path $item
  foreach ($number in 1..90) {
    $path = Join-Path $item ('protected-{0:D3}' -f $number)
    $null = New-Item -ItemType Directory -Path $path
    $script:protected += $path
  }
}
$progress = New-CleanupProgress
$seen = @()
foreach ($pass in 1..2) {
  $script:CleanupBudget831 = New-CleanupBudget
  $rows = @(Invoke-CleanupRetention $roots ${function:State} -Progress $progress -Apply)
  Assert ($script:CleanupBudget831.Candidates -eq 80) 'Fair roots expanded the80candidate budget'
  $summaries = @($rows | Where-Object State -eq 'summary')
  Assert ($summaries.Count -eq 3) 'An existing root received no turn'
  Assert ($summaries[0].Path -eq $roots[$pass - 1]) 'Root starting position did not rotate'
  foreach ($item in $roots) {
    $summary = $summaries | Where-Object Path -eq $item
    Assert ($summary.Candidates -gt 0) 'A root was starved by protected children in the first root'
  }
  $paths = @($rows | Where-Object State -eq 'protected' | ForEach-Object Path)
  if ($pass -eq 2) { Assert (@($paths | Where-Object { $_ -in $seen }).Count -eq 0) 'Roots repeated a prefix' }
  $seen += $paths
  Save-CleanupProgress $cursor $progress
  $progress = Read-CleanupProgress $cursor $roots
}
$script:CleanupBudget831 = $null
$busyRoot = Join-Path $base 'scan-heavy'
$otherRoot = Join-Path $base 'later-root'
$null = New-Item -ItemType Directory -Path $busyRoot, $otherRoot
$busy = Fixture $busyRoot 'worker-901'
foreach ($number in 1..30) { [IO.File]::WriteAllText((Join-Path $busy "extra-$number.txt"), 'fixture') }
foreach ($item in (Get-CleanupTree $busyRoot $busy).Items) {
  $item.CreationTimeUtc = [datetime]::UtcNow.AddDays(-4)
  $item.LastWriteTimeUtc = [datetime]::UtcNow.AddDays(-4)
}
$later = Fixture $otherRoot 'worker-902'
$script:CleanupBudget831 = New-CleanupBudget -Entries 20
$rows = @(Invoke-CleanupRetention @($busyRoot, $otherRoot) ${function:State} -Apply)
Assert ($script:CleanupBudget831.Entries -le 20) 'Root slicing expanded the global scan budget'
Assert (Test-Path -LiteralPath $busy) 'Scan-heavy incomplete candidate was deleted'
Assert (!(Test-Path -LiteralPath $later)) 'Scan-heavy first root consumed the later root scan budget'
$script:CleanupBudget831 = $null
# A saved name beyond the scan slice must not require an uncharged/unbounded prefix seek.
$shortRoot = Join-Path $base 'short-slice'
$null = New-Item -ItemType Directory -Path $shortRoot
foreach ($number in 1..25) {
  $path = Join-Path $shortRoot ('slot-{0:D2}' -f $number)
  $null = New-Item -ItemType Directory -Path $path
  $script:protected += $path
}
foreach ($initial in @('', 'slot-24')) {
  $progress = New-CleanupProgress
  $progress.After[(Get-CleanupAbsolutePath $shortRoot)] = $initial
  $seen = @()
  foreach ($pass in 1..160) {
    $script:CleanupBudget831 = New-CleanupBudget -Entries 20 -Candidates 80
    $rows = @(Invoke-CleanupRetention @($shortRoot) ${function:State} -Progress $progress -Apply)
    Assert ($script:CleanupBudget831.Entries -le 20) 'Discovery raised the20entry scan cap'
    Assert ($script:CleanupBudget831.Candidates -le 80) 'Discovery raised the80candidate cap'
    Assert (@($rows | Where-Object State -eq 'removed').Count -eq 0) 'Scheduling changed protection'
    $seen += @($rows | Where-Object State -eq 'protected' | ForEach-Object Path)
    Save-CleanupProgress $cursor $progress
    $progress = Read-CleanupProgress $cursor @($shortRoot)
    if (@($seen | Sort-Object -Unique).Count -eq 25) { break }
  }
  Assert (@($seen | Sort-Object -Unique).Count -eq 25) 'Small scan slices froze a buffered page/cursor seek'
}
$script:CleanupBudget831 = $null
# Malformed/torn cursor cannot authorize or silently reset deletion coverage.
[IO.File]::WriteAllText(($cursor + '.pending'), 'torn')
$failed = $false
try { $null = Read-CleanupProgress $cursor $roots } catch { $failed=$true }
Assert $failed 'Unresolved cursor write did not fail closed'
Write-Output 'Bounded continuation/root fairness regressions passed.'
