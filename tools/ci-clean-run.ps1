# Only the successful GitHub job calls this entrypoint. Never run it from an agent tool call.
param([Parameter(Mandatory)][string]$JobStatus, [string]$FixtureRoot = '')
$ErrorActionPreference = 'Stop'
if ($JobStatus -ne 'success') { Write-Output 'Retained unsuccessful/cancelled run evidence.'; return }
. (Join-Path $PSScriptRoot 'cleanup-paths.ps1')
. (Join-Path $PSScriptRoot 'ci-output-paths.ps1')
$root = if (!$FixtureRoot) { Get-CiScratchRoot }
if ($FixtureRoot) {
  $root = Assert-CleanupPath ([IO.Path]::GetTempPath()) $FixtureRoot
  if ([IO.Path]::GetDirectoryName($root) -ne [IO.Path]::GetTempPath().TrimEnd('\', '/') -or
    [IO.Path]::GetFileName($root) -notlike 'cleanup720-*') { throw 'Expected a private temp fixture.' }
} elseif ($env:GITHUB_ACTIONS -ne 'true' -or
  (Get-CleanupAbsolutePath $env:NENGINE_CI_SCRATCH_ROOT) -ne (Get-CleanupAbsolutePath $root)) {
  throw 'Successful job cleanup requires the original GitHub engine scratch root.'
}
if ($env:GITHUB_JOB -notmatch '^[a-zA-Z0-9_-]+$' -or
  $env:GITHUB_RUN_ID -notmatch '^[1-9][0-9]*$' -or
  $env:GITHUB_RUN_ATTEMPT -notmatch '^[1-9][0-9]*$') { throw 'Missing/invalid exact run identity.' }
$run = "$env:GITHUB_RUN_ID-$env:GITHUB_RUN_ATTEMPT"
$paths = @('temp', 'diagnostics') | ForEach-Object {
  Assert-CleanupPath $root (Join-Path $root "engine/$_/ci-$env:GITHUB_JOB/$run")
}
# Preflight both trees before deleting either. Do not follow or unlink even an internal reparse point.
foreach ($path in $paths) {
  if (!(Test-Path -LiteralPath $path)) { continue }
  $tree = Get-CleanupTree $root $path
  if (@($tree.Items | Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint }).Count) {
    throw "Retain linked run evidence: $path"
  }
  if (@($tree.Items | Where-Object Name -eq '.git').Count) { throw "Retain registered source: $path" }
}
if (Test-Path -LiteralPath (Join-Path $paths[0] 'VBCSCompiler')) {
  . (Join-Path $PSScriptRoot 'ci-compiler.ps1')
  Stop-CiRunCompiler $paths[0]
}
if ($env:FITLAB_JOB_ROOT -and !$FixtureRoot) { Write-Output "Sealing completed CI scratch for manual reclaim"; return }
$snapshot = { @{ Available=$true; ProtectedPaths=@((Join-Path $root '_not_a_run')) } }
foreach ($path in $paths) {
  if (!(Test-Path -LiteralPath $path)) { continue }
  $result = Remove-CleanupTree $root $path $snapshot -Apply -RejectReparse
  if ($result.State -ne 'removed') { throw "Run output was retained: $path ($($result.State))" }
  Write-Output "Cleaned exact successful run output: $path"
}
