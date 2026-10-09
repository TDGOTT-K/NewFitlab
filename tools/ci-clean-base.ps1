# Only the job's exact RUNNER_TEMP/base scratch worktree belongs to CI cleanup.
param([string]$RunnerTemp=$env:RUNNER_TEMP)
$ErrorActionPreference='Stop'
if (!$RunnerTemp -or ![IO.Path]::IsPathFullyQualified($RunnerTemp)) {
  throw 'RUNNER_TEMP must be an absolute directory.'
}
$tempPath=[IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath($RunnerTemp))
$basePath=[IO.Path]::GetFullPath((Join-Path $tempPath 'base'))
$repoPath=[IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath($pwd.Path))
if ($tempPath -eq [IO.Path]::GetPathRoot($tempPath) -or
    [IO.Path]::GetDirectoryName($basePath) -ne $tempPath -or
    $repoPath -eq $basePath -or $repoPath.StartsWith($basePath+[IO.Path]::DirectorySeparatorChar,
      [StringComparison]::OrdinalIgnoreCase)) {
  throw "Refusing unsafe base worktree target: $basePath"
}
if (Test-Path -LiteralPath $basePath) {
  $item=Get-Item -LiteralPath $basePath -Force
  if (!$item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
    throw "Refusing non-directory or reparse-point target: $basePath"
  }
}
$worktrees=@(git -c core.quotePath=false worktree list --porcelain)
if ($LASTEXITCODE -ne 0) { throw 'Cannot enumerate worktrees.' }
$registered=$false
foreach ($line in $worktrees) {
  if ($line.StartsWith('worktree ') -and [IO.Path]::GetFullPath($line.Substring(9)) -eq $basePath) {
    $registered=$true
  }
}
if ($registered) {
  # remove --force also unregisters a worktree whose directory was already erased by the runner.
  git worktree remove --force -- $basePath
  if ($LASTEXITCODE -ne 0) { throw "Cannot remove registered base worktree: $basePath" }
} elseif (Test-Path -LiteralPath $basePath) {
  # An interrupted add can leave an unregistered directory. Never delete any other temp child.
  Remove-Item -LiteralPath $basePath -Recurse -Force
}
$remaining=@(git -c core.quotePath=false worktree list --porcelain)
if ($LASTEXITCODE -ne 0) { throw 'Cannot verify worktree cleanup.' }
foreach ($line in $remaining) {
  if ($line.StartsWith('worktree ') -and [IO.Path]::GetFullPath($line.Substring(9)) -eq $basePath) {
    throw "Base worktree registration remains: $basePath"
  }
}
if (Test-Path -LiteralPath $basePath) { throw "Base worktree directory remains: $basePath" }
Write-Output "Cleaned exact base worktree: $basePath"
