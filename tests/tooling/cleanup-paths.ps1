param([string]$Directory)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../../tools/cleanup-paths.ps1')
$root = Get-CleanupAbsolutePath $Directory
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
$failed = $false
try { $null = Remove-CleanupTree $dump $refresh { throw 'AO unavailable' } -Apply } catch { $failed=$true }
Assert ($failed -and (Test-Path -LiteralPath $refresh)) 'Unavailable AO did not fail closed'
$linked = Fixture 'newfitlab-10'
$link = Join-Path $linked 'outside'
$type = if ($IsWindows) { 'Junction' } else { 'SymbolicLink' }
$null = New-Item -ItemType $type -Path $link -Target $external
$tree = Get-CleanupTree $dump $linked
Assert ($tree.Bytes -eq 3) 'Inventory followed external link'
$failed = $false
try { $null = Remove-CleanupTree $dump (Join-Path $link 'sentinel') ${function:State} -Apply }
catch { $failed=$true }
Assert $failed 'Deletion accepted a reparse ancestor'
$null = Remove-CleanupTree $dump $linked ${function:State} -Apply
Assert (!(Test-Path -LiteralPath $linked)) 'Linked dump not removed'
Assert (([IO.File]::ReadAllText((Join-Path $external 'sentinel'))) -eq 'keep') 'External target modified'
$linkedRoot = Join-Path $root 'linked-root'
$null = New-Item -ItemType $type -Path $linkedRoot -Target $external
$null = Invoke-CleanupRetention @($linkedRoot) ${function:State} -Apply `
  -WarningVariable skipped -WarningAction SilentlyContinue
Remove-Item -LiteralPath $linkedRoot -Force
Assert ($skipped.Count -gt 0) 'Linked cleanup root was not rejected before enumeration'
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
$null = New-Item -ItemType $type -Path (Join-Path $workspace 'cache-link') -Target $external
$inventory = @(Get-CleanupWorktreeInventory $worktrees)
Assert ($inventory[0].BuildOutputs.Count -eq 2) 'Inventory admitted non-Engine build/cache output'
Assert ($inventory[0].Links.Count -eq 1) 'Inventory followed junction'
# Unlink fixture before Python's temporary-directory teardown as well.
Remove-Item -LiteralPath (Join-Path $workspace 'cache-link') -Force
Write-Output 'Retention safety regressions passed (old/fresh/live/refresh/unknown/source/junction).'
