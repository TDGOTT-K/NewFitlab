param([string]$Directory)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../../tools/cleanup-paths.ps1')
$root = Assert-CleanupPath ([IO.Path]::GetTempPath()) $Directory
$dump = Join-Path $root 'dumps'
$external = Join-Path $root 'external'
$null = New-Item -ItemType Directory -Path $dump, $external
[IO.File]::WriteAllText((Join-Path $external 'sentinel'), 'keep')
$script:protected = @($external)
$script:sessions = @()
function State {
  return @{ Available=$true; ProtectedPaths=$script:protected; Sessions=$script:sessions }
}
function Assert([bool]$Value, [string]$Message) { if (!$Value) { throw $Message } }
function Invoke-FixtureLink([string]$Path, [scriptblock]$Body) {
  $path = Assert-CleanupPath $root $Path
  $owned = $null
  try {
    $owned = New-Item -ItemType $type -Path $path -Target $external
    $created = $owned.CreationTimeUtc.Ticks
    & $Body
  } finally {
    if ($owned) {
      $parent = [IO.Path]::GetDirectoryName($path)
      if ($parent -ne $root) { $null = Assert-CleanupPath $root $parent }
      $parentItem = Get-Item -LiteralPath $parent -Force -ErrorAction SilentlyContinue
      if ($parentItem) {
        Assert (!($parentItem.Attributes -band [IO.FileAttributes]::ReparsePoint)) 'Fixture parent became linked'
        $null = Assert-CleanupPath $root $path
        $item = Get-Item -LiteralPath $path -Force -ErrorAction SilentlyContinue
        if ($item) {
          Assert ([bool]($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) 'Fixture link identity changed'
          Assert ($item.CreationTimeUtc.Ticks -eq $created -and $item.LinkType -eq $type -and
            (Get-CleanupAbsolutePath @($item.Target)[0]) -eq $external) 'Fixture link target/identity changed'
          # Only the fresh exact link is removed, never its target or a recursive parent.
          Remove-Item -LiteralPath $path -Force
        }
      }
    }
    Assert (([IO.File]::ReadAllText((Join-Path $external 'sentinel'))) -eq 'keep') 'Fixture target changed'
  }
}
function Fixture([string]$Name, [int]$Days=4) {
  $path = Join-Path $dump $Name
  $null = New-Item -ItemType Directory -Path $path
  [IO.File]::WriteAllText((Join-Path $path 'dump.txt'), 'old')
  foreach ($item in (Get-CleanupTree $dump $path).Items) {
    $item.CreationTimeUtc = [datetime]::UtcNow.AddDays(-$Days)
    $item.LastWriteTimeUtc = [datetime]::UtcNow.AddDays(-$Days)
  }
  $script:sessions += @{ id=$Name; isTerminated=$true; prs=@() }
  return $path
}
$old = Fixture 'newfitlab-1'
$fresh = Fixture 'newfitlab-2' 0
$childFresh = Fixture 'newfitlab-3'
(Get-Item -LiteralPath (Join-Path $childFresh 'dump.txt')).LastWriteTimeUtc = [datetime]::UtcNow
$copied = Fixture 'newfitlab-4'
(Get-Item -LiteralPath (Join-Path $copied 'dump.txt')).CreationTimeUtc = [datetime]::UtcNow
$live = Fixture 'newfitlab-5'
$script:sessions[-1].isTerminated = $false
$dependency = Fixture 'newfitlab-6'
$script:protected += Join-Path $dependency 'dump.txt'
$unknown = Fixture 'unknown'
$script:sessions = @($script:sessions | Where-Object id -ne 'unknown')
$source = Fixture 'newfitlab-7'
[IO.File]::WriteAllText((Join-Path $source '.git'), 'gitdir: retained')
(Get-Item -LiteralPath (Join-Path $source '.git')).CreationTimeUtc = [datetime]::UtcNow.AddDays(-4)
(Get-Item -LiteralPath (Join-Path $source '.git')).LastWriteTimeUtc = [datetime]::UtcNow.AddDays(-4)
(Get-Item -LiteralPath $source).LastWriteTimeUtc = [datetime]::UtcNow.AddDays(-4)
$open = Fixture 'newfitlab-8'
$script:sessions[-1].prs = @(@{ state='open' })
$null = Invoke-CleanupRetention @($dump) ${function:State}
Assert (Test-Path -LiteralPath $old) 'Dry-run removed old dump'
$null = Invoke-CleanupRetention @($dump) ${function:State} -Apply
Assert (!(Test-Path -LiteralPath $old)) 'Old dump retained'
foreach ($keep in @($fresh,$childFresh,$copied,$live,$dependency,$unknown,$source,$open)) {
  Assert (Test-Path -LiteralPath $keep) "Protected/fresh/unknown input removed: $keep"
}
$refresh = Fixture 'newfitlab-9'
$script:calls = 0
$null = Remove-CleanupTree $dump $refresh {
  $script:calls++
  if ($script:calls -gt 1) { return @{Available=$true; ProtectedPaths=@($refresh)} }
  State
} -Apply
Assert (Test-Path -LiteralPath $refresh) 'Liveness was not refreshed before deletion'
$script:calls = 0
$null = Remove-CleanupTree $dump $refresh {
  $script:calls++
  $state = State
  if ($script:calls -gt 1) { $state.Sessions = @(@{id='newfitlab-9'; isTerminated=$false}) }
  return $state
} -Apply
Assert (Test-Path -LiteralPath $refresh) 'Restored owner was not protected immediately before deletion'
$script:calls = 0
$result = Remove-CleanupTree $dump $refresh ${function:State} -Apply -GetAdmission {
  param($path, $snapshot)
  $script:calls++
  @{ State=if ($script:calls -eq 1) {'closed-owner'} else {'protected'} }
}
Assert ($result.State -eq 'protected' -and (Test-Path -LiteralPath $refresh)) 'Provider proof was not refreshed'
$result = Remove-CleanupTree $dump $refresh ${function:State} -Apply `
  -OlderThanUtc ([datetime]::UtcNow.AddDays(-3)) -GetAdmission {
    [IO.File]::WriteAllText((Join-Path $refresh 'dump.txt'), 'new write during provider read')
    @{ State='closed-owner' }
  }
Assert ($result.State -eq 'fresh' -and (Test-Path -LiteralPath $refresh)) 'Provider-time write was removed'
$result = Remove-CleanupTree $dump $refresh ${function:State} -Apply -GetAdmission {
  $null = New-Item -ItemType Directory -Path (Join-Path $refresh 'raw') -Force
  @{ State='closed-owner' }
}
Assert ($result.State -eq 'retained-source-cache') 'Provider-time retained evidence was removed'
$emptyProof = Join-Path $dump 'newfitlab-15'
$null = New-Item -ItemType Directory -Path $emptyProof
$script:proofReads831 = 0
$result = Remove-CleanupTree $dump $emptyProof ${function:State} -Apply -GetAdmission {
  $script:proofReads831++
  if ($script:proofReads831 -eq 2) {
    [IO.File]::WriteAllText((Join-Path $emptyProof 'run.log'), 'sole evidence created during provider read')
  }
  @{ State='closed-owner' }
}
Assert ($result.State -eq 'retained-unclassified' -and
  [IO.File]::ReadAllText((Join-Path $emptyProof 'run.log')) -eq
  'sole evidence created during provider read') 'Empty proof survived new sole evidence'
$failed = $false
try { $null = Remove-CleanupTree $dump $refresh { throw 'AO unavailable' } -Apply } catch { $failed=$true }
Assert ($failed -and (Test-Path -LiteralPath $refresh)) 'Unavailable AO did not fail closed'
$linked = Fixture 'newfitlab-10'
$link = Join-Path $linked 'outside'
$type = if ($IsWindows) { 'Junction' } else { 'SymbolicLink' }
Invoke-FixtureLink $link {
  $tree = Get-CleanupTree $dump $linked
  Assert ($tree.Bytes -eq 3) 'Inventory followed external link'
  $failed = $false
  try { $null = Remove-CleanupTree $dump (Join-Path $link 'sentinel') ${function:State} -Apply }
  catch { $failed=$true }
  Assert $failed 'Deletion accepted a reparse ancestor'
  $null = Remove-CleanupTree $dump $linked ${function:State} -Apply
  Assert (!(Test-Path -LiteralPath $linked)) 'Linked dump not removed'
}
Assert (([IO.File]::ReadAllText((Join-Path $external 'sentinel'))) -eq 'keep') 'External target modified'
$linkedRoot = Join-Path $root 'linked-root'
Invoke-FixtureLink $linkedRoot {
  $null = Invoke-CleanupRetention @($linkedRoot) ${function:State} -Apply `
    -WarningVariable skipped -WarningAction SilentlyContinue
  Assert ($skipped.Count -gt 0) 'Linked cleanup root was not rejected before enumeration'
}
$failed = $false
try { Invoke-FixtureLink $linkedRoot { throw 'Synthetic assertion failure after link creation' } }
catch { $failed=$true }
Assert ($failed -and !(Test-Path -LiteralPath $linkedRoot)) 'Failed fixture left a shared reparse point'
$failed = $false
try { $null = Remove-CleanupTree $dump $dump ${function:State} -Apply } catch { $failed=$true }
Assert $failed 'Authorized root itself accepted for deletion'
$validation = Join-Path $root 'validation'
$oldValidation = Join-Path $validation 'newfitlab-11'
$null = New-Item -ItemType Directory -Path $oldValidation
(Get-Item -LiteralPath $oldValidation).CreationTimeUtc = [datetime]::UtcNow.AddDays(-4)
(Get-Item -LiteralPath $oldValidation).LastWriteTimeUtc = [datetime]::UtcNow.AddDays(-4)
$script:sessions += @{ id='newfitlab-11'; isTerminated=$true; prs=@() }
$null = Invoke-CleanupRetention @($dump, $validation) ${function:State} -Apply
Assert (!(Test-Path -LiteralPath $oldValidation)) 'Second retention root was omitted'
$prefixSnapshot = State
$prefixSnapshot.ReferencePrefixes = @((Join-Path $dump 'newfitlab-'))
Assert (Test-CleanupProtected $refresh $prefixSnapshot) 'Ambiguous context prefix was not protected'
$rootDependency = State
$rootDependency.ProtectedPaths = @($dump)
$rootDependency.ReferencePrefixes = @()
Assert (Test-CleanupProtected $refresh $rootDependency) 'True root workspace/dependency lost blanket protection'
$descendantDependency = State
$descendantDependency.ProtectedPaths = @((Join-Path $refresh 'dump.txt'))
$descendantDependency.ReferencePrefixes = @()
Assert (Test-CleanupProtected $refresh $descendantDependency) 'Descendant retained evidence lost protection'
$nestedSource = Fixture 'newfitlab-14'
$null = New-Item -ItemType Directory -Path (Join-Path $nestedSource 'nested')
[IO.File]::WriteAllText((Join-Path $nestedSource 'nested/retained.ps1'), '# keep')
foreach ($item in (Get-CleanupTree $dump $nestedSource).Items) {
  $item.CreationTimeUtc = [datetime]::UtcNow.AddDays(-4)
  $item.LastWriteTimeUtc = [datetime]::UtcNow.AddDays(-4)
}
$decision = Invoke-CleanupRetention @($dump) ${function:State} -Apply | Where-Object Path -eq $nestedSource
Assert ($decision.State -eq 'retained-source-cache') 'Nested source veto lost retention protection'
$evidence = Fixture 'newfitlab-13'
$null = New-Item -ItemType Directory -Path (Join-Path $evidence 'raw')
[IO.File]::WriteAllText((Join-Path $evidence 'raw/original.json'), '{}')
$result = Remove-CleanupTree $dump $evidence ${function:State} -BuildOutput -Apply
Assert ($result.State -eq 'retained-evidence') 'Build pruning admitted raw evidence'
$result = Remove-CleanupTree $dump $source ${function:State} -Apply
Assert ($result.State -eq 'retained-evidence') 'Explicit deletion admitted a nested Git worktree'
. (Join-Path $PSScriptRoot '../../tools/cleanup-worktree-inventory.ps1')
$worktrees = Join-Path $root 'worktrees'
$workspace = Join-Path $worktrees 'closed'
$project = Join-Path $workspace 'src/Engine'
$null = New-Item -ItemType Directory -Path (Join-Path $project 'bin'), (Join-Path $project 'obj')
[IO.File]::WriteAllText((Join-Path $project 'Engine.csproj'), '<Project/>')
$native = Join-Path $workspace 'tools/capture/native'
$null = New-Item -ItemType Directory -Path (Join-Path $native 'bin')
[IO.File]::WriteAllText((Join-Path $native 'Frozen.csproj'), '<Project/>')
Invoke-FixtureLink (Join-Path $workspace 'cache-link') {
  $inventory = @(Get-CleanupWorktreeInventory $worktrees)
  Assert ($inventory[0].BuildOutputs.Count -eq 2) 'Inventory admitted non-Engine build/cache output'
  Assert ($inventory[0].Links.Count -eq 1) 'Inventory followed junction'
}
# Budget regressions use a separate confined child and the same production deletion functions.
$dump = Join-Path $root 'bounded'
$null = New-Item -ItemType Directory -Path $dump
function ExpectBudget([scriptblock]$Action) {
  $caught = $false
  try { & $Action } catch [OperationCanceledException] { $caught = $true }
  Assert ($caught -and $script:CleanupBudget831.Reason) 'Budget did not stop with a readable reason'
}
Assert (Test-CleanupSpaceTrigger (15GB - 1)) 'Low-space trigger lost'
Assert (!(Test-CleanupSpaceTrigger 15GB)) 'Recovery ran above trigger'
$script:fixtureFree831 = 29GB
function Get-CleanupDriveFreeBytes { return $script:fixtureFree831 }
$script:CleanupBudget831 = New-CleanupBudget
$script:CleanupBudget831.SpaceRecovery = $true
Assert (!(Test-CleanupSpaceTarget)) 'Recovery stopped before target'
$script:fixtureFree831 = 30GB
Assert (Test-CleanupSpaceTarget) 'Recovery did not stop at target'
$script:CleanupBudget831 = $null
$one = Fixture 'newfitlab-201'
$two = Fixture 'newfitlab-202'
$script:CleanupBudget831 = New-CleanupBudget -Seconds 0
ExpectBudget { Assert-CleanupBudget }
Assert (Test-Path -LiteralPath $one) 'Expired pass removed data'
$script:CleanupBudget831 = New-CleanupBudget -Entries 1
ExpectBudget { Get-CleanupTree $dump $one }
Assert ($script:CleanupBudget831.Entries -eq 1) 'Entry limit exceeded'
$script:CleanupBudget831 = New-CleanupBudget -Candidates 1
$null = Invoke-CleanupRetention @($dump) ${function:State} -Apply
Assert ($script:CleanupBudget831.Candidates -eq 1) 'Candidate limit exceeded'
Assert (@(Get-ChildItem -LiteralPath $dump).Count -eq 1) 'Candidate batch not bounded'
$remaining = @(Get-ChildItem -LiteralPath $dump)[0].FullName
$script:CleanupBudget831 = New-CleanupBudget -Deletes 1
ExpectBudget { Remove-CleanupTree $dump $remaining ${function:State} -Apply }
Assert ($script:CleanupBudget831.DeletedEntries -eq 1 -and
  $script:CleanupBudget831.RemovedBytes -eq 3) 'Partial deletion accounting is not truthful'
Assert (Test-Path -LiteralPath $remaining) 'Delete-attempt budget exceeded'
$script:CleanupBudget831 = New-CleanupBudget
$null = Remove-CleanupTree $dump $remaining ${function:State} -Apply
Assert ($script:CleanupBudget831.RemovedBytes -eq 0) 'Repeated apply double-counted deleted bytes'
$null = Invoke-CleanupRetention @($dump) ${function:State} -Apply
Assert (@(Get-ChildItem -LiteralPath $dump).Count -eq 0) 'Repeated apply was not idempotent'
$script:CleanupBudget831 = $null
$bytes = Fixture 'newfitlab-203'
$script:CleanupBudget831 = New-CleanupBudget -Bytes 2
ExpectBudget { Remove-CleanupTree $dump $bytes ${function:State} -Apply }
Assert ($script:CleanupBudget831.DeletedEntries -eq 0 -and
  (Test-Path -LiteralPath (Join-Path $bytes 'dump.txt'))) 'Byte limit deleted an oversized entry'
$script:CleanupBudget831 = $null
$denied = Join-Path $bytes 'previously-denied'
$record = Join-Path $root 'excluded.json'
[IO.File]::WriteAllText($record, (@($denied) | ConvertTo-Json -AsArray))
$hash = (Get-FileHash -LiteralPath $record -Algorithm SHA256).Hash
$script:CleanupDeniedPaths831 = @(Read-CleanupExclusions $record -ExpectedHash $hash -ExpectedCount 1)
foreach ($path in @($bytes, $denied, (Join-Path $denied 'child'))) {
  Assert (Test-CleanupProtected $path (State)) 'Denied target/ancestor/descendant was admitted'
}
$result = Remove-CleanupTree $dump $bytes ${function:State} -Apply
Assert ($result.State -eq 'protected') 'Parent deletion retried a denied target'
$failed = $false
try { $null = Read-CleanupExclusions $record -ExpectedHash ('0' * 64) -ExpectedCount 1 } catch { $failed=$true }
Assert $failed 'Changed exclusion record did not fail closed'
$failed = $false
try { $null = Read-CleanupExclusions ($record + '.missing') } catch { $failed=$true }
Assert $failed 'Missing exclusion record did not fail closed'
$script:CleanupDeniedPaths831 = @()
$trace = Fixture 'newfitlab-204'
[IO.File]::WriteAllText((Join-Path $trace 'old.nettrace'), 'retained')
foreach ($item in (Get-CleanupTree $dump $trace).Items) {
  $item.CreationTimeUtc = [datetime]::UtcNow.AddDays(-4)
  $item.LastWriteTimeUtc = [datetime]::UtcNow.AddDays(-4)
}
$result = Remove-CleanupTree $dump $trace ${function:State} -Apply
Assert ($result.State -eq 'retained-source-cache') 'Unknown old nettrace batch was retried'
$script:identityReads831 = 0
$failed = $false
try {
  $null = Remove-CleanupTree $dump $bytes {
    $script:identityReads831++
    if ($script:identityReads831 -eq 2) { [IO.File]::WriteAllText((Join-Path $bytes 'dump.txt'), 'changed') }
    State
  } -Apply
} catch { $failed=$true }
Assert ($failed -and (Test-Path -LiteralPath $bytes)) 'Changed candidate identity was deleted'
$new = Join-Path $root 'next-run'
$null = New-Item -ItemType Directory -Path $new
[IO.File]::WriteAllText((Join-Path $new 'output.txt'), 'new run may write after bounded recovery')
Assert (Test-Path -LiteralPath $new) 'Next-run write failed after recovery'
# Named mutex must reject a different process, not merely a reentrant same-thread acquisition.
$lock = Enter-CleanupPass $root
try {
  $helper = (Resolve-Path (Join-Path $PSScriptRoot '../../tools/cleanup-budget.ps1')).Path
  $command = ". '$helper'; `$m=Enter-CleanupPass '$root'; if (`$m) { `$m.ReleaseMutex(); `$m.Dispose(); exit 1 }"
  & pwsh -NoProfile -Command $command
  Assert ($LASTEXITCODE -eq 0) 'Concurrent cleanup pass acquired the same mutex'
} finally { $lock.ReleaseMutex(); $lock.Dispose() }
$lock = Enter-CleanupPass $root
Assert ($null -ne $lock) 'Mutex not reusable after pass completion'
$lock.ReleaseMutex()
$lock.Dispose()
$orderRoot = Join-Path $root 'ordered'
$null = New-Item -ItemType Directory -Path $orderRoot
$dump = $orderRoot
$small = Fixture 'newfitlab-301'
$large = Fixture 'newfitlab-302'
[IO.File]::WriteAllText((Join-Path $large 'dump.txt'), 'larger')
$sameAge = [datetime]::UtcNow.AddDays(-4)
foreach ($path in @($small, $large)) {
  foreach ($item in (Get-CleanupTree $dump $path).Items) {
    $item.CreationTimeUtc = $sameAge
    $item.LastWriteTimeUtc = $sameAge
  }
}
$script:CleanupBudget831 = New-CleanupBudget
$ordered = @(Invoke-CleanupRetention @($dump) ${function:State} | Where-Object State -eq 'eligible')
Assert ($ordered[0].Path -eq $large) 'Equal-age candidates were not ordered largest first'
(Get-Item -LiteralPath $small).LastWriteTimeUtc = $sameAge.AddDays(-1)
(Get-Item -LiteralPath (Join-Path $small 'dump.txt')).LastWriteTimeUtc = $sameAge.AddDays(-1)
(Get-Item -LiteralPath $small).CreationTimeUtc = $sameAge.AddDays(-1)
(Get-Item -LiteralPath (Join-Path $small 'dump.txt')).CreationTimeUtc = $sameAge.AddDays(-1)
$ordered = @(Invoke-CleanupRetention @($dump) ${function:State} | Where-Object State -eq 'eligible')
Assert ($ordered[0].Path -eq $small) 'Older candidate was not preferred over a larger newer one'
$script:CleanupBudget831 = New-CleanupBudget -Entries 1
$stopped = @(Invoke-CleanupRetention @($dump) ${function:State} -Apply)
Assert (@($stopped | Where-Object State -eq 'budget-exhausted').Count -eq 1) 'Root scan was unbounded'
Assert ((Test-Path -LiteralPath $small) -and (Test-Path -LiteralPath $large)) 'Exhausted scan deleted data'
$script:CleanupBudget831 = $null
$script:CleanupBudget831 = New-CleanupBudget -Seconds 15
$roundtrip = Invoke-CleanupReadProcess python @('-c', 'import sys; print(sys.stdin.read().strip())') `
  -InputText 'fixture-路径'
Assert ($roundtrip.Trim() -eq 'fixture-路径') 'Read-only subprocess encoding/input changed identity'
$script:CleanupBudget831 = New-CleanupBudget -Seconds 0.05
$failed = $false
try {
  $null = Invoke-CleanupReadProcess python @('-c', 'import time; time.sleep(5)')
} catch { $failed = $true }
Assert ($failed -and $script:CleanupBudget831.Clock.Elapsed.TotalSeconds -lt 10) 'Child deadline was unbounded'
$script:CleanupBudget831 = $null
Write-Output 'Retention safety regressions passed (old/fresh/live/refresh/unknown/source/junction).'
