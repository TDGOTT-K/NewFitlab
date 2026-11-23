# Deletion-bearing confined fixtures: executed by GitHub CI, never by agent tool calls.
param([string]$Directory)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../../tools/cleanup-paths.ps1')
function Assert([bool]$Value, [string]$Message) { if (!$Value) { throw $Message } }
Assert ($env:GITHUB_ACTIONS -ne 'true' -or $env:UseSharedCompilation -eq 'false') 'CI compiler default is shared'
$root = Get-CleanupAbsolutePath $Directory
$ciRoots = @((Join-Path $root 'engine/diagnostics'), (Join-Path $root 'engine/temp'))
$sentinel = Join-Path $root 'gui/keep'
$null = New-Item -ItemType Directory -Path (Split-Path $sentinel)
[IO.File]::WriteAllText($sentinel, 'keep')
$script:held = @($sentinel)
$script:complete = $true
function State {
  param($Candidate)
  @{ Available=$true; ProtectedPaths=$script:held; CiRunCompleted=$script:complete; Sessions=@() }
}
function Fixture([string]$Name, [int]$Days=4) {
  foreach ($category in $ciRoots) {
    $path = Join-Path $category "ci-ci/$Name"
    $null = New-Item -ItemType Directory -Path $path -Force
    [IO.File]::WriteAllText((Join-Path $path 'dump.txt'), 'fixture')
    foreach ($entry in (Get-CleanupTree $category $path).Items) {
      $entry.CreationTimeUtc = [datetime]::UtcNow.AddDays(-$Days)
      $entry.LastWriteTimeUtc = [datetime]::UtcNow.AddDays(-$Days)
    }
  }
}
Fixture '101-1'
Fixture '102-1' 0
Fixture '103-1'
foreach ($category in $ciRoots) { $script:held += Join-Path $category 'ci-ci/103-1/dump.txt' }
$dry = @(Invoke-CleanupRetention -Roots @() -CiRunRoots $ciRoots -GetSnapshot ${function:State})
Assert (@($dry | Where-Object State -eq 'eligible').Count -eq 2) 'Old failed outputs not eligible in dry-run'
Assert (@($dry | Where-Object State -eq 'fresh').Count -eq 2) 'Three-day boundary changed'
Assert (@($dry | Where-Object State -eq 'protected').Count -eq 2) 'Evidence holds ignored'
foreach ($category in $ciRoots) {
  Assert (Test-Path (Join-Path $category 'ci-ci/101-1/dump.txt')) 'Dry-run removed output'
}
$script:complete = $false
$active = @(Invoke-CleanupRetention -Roots @() -CiRunRoots $ciRoots -GetSnapshot ${function:State} -Apply)
Assert (@($active | Where-Object State -eq 'removed').Count -eq 0) 'Running/unknown run was removed'
$script:complete = $true
$failed = @(Invoke-CleanupRetention -Roots @() -CiRunRoots $ciRoots -GetSnapshot { throw 'AO/provider down' } `
  -Apply -WarningAction SilentlyContinue)
Assert (@($failed | Where-Object State -eq 'skipped-error').Count -eq 6) 'Missing liveness did not fail closed'
$changed = @(Invoke-CleanupRetention -Roots @() -CiRunRoots $ciRoots -GetSnapshot {
  param($Candidate, [bool]$Refresh)
  if ($Refresh -and $Candidate.Contains('101-1')) { throw 'Provider refresh failed' }
  State $Candidate
} -Apply -WarningAction SilentlyContinue)
Assert (@($changed | Where-Object State -eq 'skipped-error').Count -eq 2) 'Refresh failure did not fail closed'
$changed = @(Invoke-CleanupRetention -Roots @() -CiRunRoots $ciRoots -GetSnapshot {
  param($Candidate, [bool]$Refresh)
  $state = State $Candidate
  if ($Refresh) { $state.ProtectedPaths += $Candidate }
  $state
} -Apply)
Assert (@($changed | Where-Object State -eq 'removed').Count -eq 0) 'New evidence hold ignored at recheck'
$applied = @(Invoke-CleanupRetention -Roots @() -CiRunRoots $ciRoots -GetSnapshot ${function:State} -Apply)
Assert (@($applied | Where-Object State -eq 'removed').Count -eq 2) 'Both per-run roots were not retained/pruned'
foreach ($category in $ciRoots) {
  Assert (Test-Path (Join-Path $category 'ci-ci/102-1/dump.txt')) 'Fresh output removed'
  Assert (Test-Path (Join-Path $category 'ci-ci/103-1/dump.txt')) 'Referenced output removed'
}
Fixture '104-1'
$linked = Join-Path $ciRoots[0] 'ci-ci/104-1/outside'
$type = if ($IsWindows) { 'Junction' } else { 'SymbolicLink' }
$null = New-Item -ItemType $type -Path $linked -Target (Split-Path $sentinel)
$null = Invoke-CleanupRetention -Roots @() -CiRunRoots $ciRoots -GetSnapshot ${function:State} `
  -Apply -WarningAction SilentlyContinue
Assert (Test-Path $linked) 'Linked run was admitted'
$env:GITHUB_JOB='ci'
$env:GITHUB_RUN_ID='105'
$env:GITHUB_RUN_ATTEMPT='1'
Fixture '105-1'
$clean = Join-Path $PSScriptRoot '../../tools/ci-clean-run.ps1'
. (Join-Path $PSScriptRoot 'cleanup-compiler.ps1')
$ownTemp = Join-Path $ciRoots[1] 'ci-ci/105-1'
$ownCompiler = Start-FixtureCompiler $ownTemp
Assert ((Get-CiRunCompiler "$ownTemp-other").Pipe -ne $ownCompiler.Pipe) 'Different TEMP shares a compiler pipe'
$savedSdk = $env:NENGINE_DOTNET_ROOT
$env:NENGINE_DOTNET_ROOT = Join-Path $root 'other-sdk'
Assert ((Get-CiRunCompiler $ownTemp).Pipe -ne $ownCompiler.Pipe) 'Different SDK shares a compiler pipe'
$env:NENGINE_DOTNET_ROOT = $savedSdk
Fixture '107-1'
$env:GITHUB_RUN_ID='107'
$otherTemp = Join-Path $ciRoots[1] 'ci-ci/107-1'
$otherCompiler = Start-FixtureCompiler $otherTemp
Assert ($ownCompiler.Pipe -ne $otherCompiler.Pipe) 'Different runs share a compiler pipe'
$env:GITHUB_RUN_ID='105'
Assert (Test-FixtureCompilerLock $ownTemp) 'Fixture did not reproduce the locked analyzer'
foreach ($status in @('failure', 'cancelled')) {
  & $clean -JobStatus $status -FixtureRoot $root
  Assert (Test-Path (Join-Path $ciRoots[0] 'ci-ci/105-1/dump.txt')) 'Unsuccessful run evidence removed'
  Assert (Test-FixtureCompilerLock $ownTemp) 'Unsuccessful cleanup stopped its compiler'
}
& $clean -JobStatus success -FixtureRoot $root
foreach ($category in $ciRoots) {
  Assert (!(Test-Path (Join-Path $category 'ci-ci/105-1'))) 'Successful exact run was not removed'
  Assert (Test-Path (Join-Path $category 'ci-ci/103-1/dump.txt')) 'Another run was removed'
}
Assert (Test-FixtureCompilerLock $otherTemp) 'Success cleanup stopped another run compiler'
$env:GITHUB_RUN_ID='107'
& $clean -JobStatus success -FixtureRoot $root
Assert (!(Test-Path $otherTemp)) 'Second private compiler did not release its own TEMP'
Fixture '108-1'
$env:GITHUB_RUN_ID='108'
$null = New-Item -ItemType Directory -Path (Join-Path $ciRoots[1] 'ci-ci/108-1/VBCSCompiler')
$env:NENGINE_DOTNET_ROOT = Join-Path $root 'missing-sdk'
$rejected = $false
try { & $clean -JobStatus success -FixtureRoot $root } catch { $rejected=$true }
finally { $env:NENGINE_DOTNET_ROOT = $savedSdk }
Assert $rejected 'Compiler shutdown failure was swallowed'
foreach ($category in $ciRoots) {
  Assert (Test-Path (Join-Path $category 'ci-ci/108-1/dump.txt')) 'Shutdown failure removed run evidence'
}
$env:GITHUB_RUN_ID='104'
$rejected = $false
try { & $clean -JobStatus success -FixtureRoot $root } catch { $rejected=$true }
Assert $rejected 'Success cleanup followed a reparse point'
Assert (Test-Path $linked) 'Rejected link was removed'
Fixture '106-1'
$env:GITHUB_RUN_ID='../103'
$rejected = $false
try { & $clean -JobStatus success -FixtureRoot $root } catch { $rejected=$true }
Assert $rejected 'Traversal identity was admitted'
Assert (([IO.File]::ReadAllText($sentinel)) -eq 'keep') 'GUI/external target changed'
# Unlink only the fixture entry before Python removes its confined private directory.
Remove-Item -LiteralPath $linked -Force
Write-Output 'CI run cleanup and retention fixtures passed.'
