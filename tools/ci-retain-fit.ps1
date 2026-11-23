. (Join-Path $PSScriptRoot 'cleanup-paths.ps1')
. (Join-Path $PSScriptRoot 'ci-output-paths.ps1')

function Get-CiFitSourceDirectory([string]$Path) {
  try { $item = Get-Item -LiteralPath $Path -Force -ErrorAction Stop }
  catch [Management.Automation.ItemNotFoundException] { return }
  if (!$item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
    throw "Expected an ordinary performance directory: $Path"
  }
  return $item
}

function Save-CiFitDiagnostics {
  param([string]$OutputDirectory, [string]$ScratchRoot = 'D:/AO-Scratch-NewFitlab')

  if ($env:GITHUB_JOB -notmatch '^[a-zA-Z0-9_-]+$' -or $env:GITHUB_RUN_ID -notmatch '^[1-9][0-9]*$' -or
    $env:GITHUB_RUN_ATTEMPT -notmatch '^[1-9][0-9]*$') { throw 'Invalid CI run identity for performance retention.' }
  $run = "$env:GITHUB_RUN_ID-$env:GITHUB_RUN_ATTEMPT"
  $expectedOutput = Join-Path $ScratchRoot "engine/diagnostics/ci-$env:GITHUB_JOB/$run"
  if ((Get-CleanupAbsolutePath $env:NENGINE_CI_SCRATCH_ROOT) -ne (Get-CleanupAbsolutePath $ScratchRoot) -or
    (Get-CleanupAbsolutePath $OutputDirectory) -ne (Get-CleanupAbsolutePath $expectedOutput)) {
    throw 'Performance retention requires the current run diagnostics directory.'
  }
  # The default artifact glob excludes dot-directories; the existing performance upload remains the only upload.
  $destination = Assert-CleanupPath $ScratchRoot (Join-Path $expectedOutput '.retained-fit-performance')
  $runnerTemp = Get-CleanupAbsolutePath $env:RUNNER_TEMP
  $parent = Assert-CleanupPath $runnerTemp (Join-Path $env:RUNNER_TEMP 'newfitlab-performance')
  $source = Join-Path $parent $run
  if ((Get-CleanupAbsolutePath $env:NENGINE_CI_PERFORMANCE_DIR) -ne $source) {
    throw 'Performance retention requires the current run performance directory.'
  }

  $candidates = @()
  $hasSource = $false
  if (Get-CiFitSourceDirectory $parent) {
    $hasSource = [bool](Get-CiFitSourceDirectory $source)
    if ($hasSource) {
      $namePattern = '^(runtime-fit-performance-[0-9a-f]{32}(\.json|-[1-9][0-9]*\.nettrace)' +
        '|benchmark-[1-9][0-9]*\.log)$'
      $candidates = @(Get-ChildItem -LiteralPath $source -Force -ErrorAction Stop |
        Where-Object Name -Match $namePattern | Select-Object -First 65)
    }
  }
  if ($candidates.Count -gt 64) { throw 'Performance retention exceeds 64 candidate files.' }
  [long]$bytes = 0
  foreach ($item in $candidates) {
    if ($item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $item.LinkType) {
      throw "Performance retention refuses a linked or non-file entry: $($item.Name)"
    }
    $bytes += $item.Length
  }
  if ($bytes -gt 512MB) { throw 'Performance retention exceeds 512 MiB of candidate files.' }

  $manifest = @($candidates | Where-Object Extension -eq '.json')
  if ($manifest.Count -gt 1) { throw 'Found multiple fit-performance invocations in one run.' }
  $traces = @()
  if ($manifest.Count) {
    $traces = @($candidates | Where-Object Name -Like "$($manifest[0].BaseName)-*.nettrace")
  }
  $logs = @(foreach ($item in $candidates | Where-Object Extension -eq '.log') {
    $firstLine = Get-Content -LiteralPath $item.FullName -TotalCount 1 -ErrorAction Stop
    if ($firstLine -like 'diagnostic=phase gate=fit scenario=first *') { $item }
  })
  $missing = @(
    if (!$hasSource) { 'performance directory' }
    if (!$manifest.Count) { 'fit-performance manifest' }
    if (!$traces.Count) { 'fit-performance runtime traces' }
    if (!$logs.Count) { 'first-fit benchmark log' }
    foreach ($log in $logs) {
      $fitProcess = $log.BaseName.Substring('benchmark-'.Length)
      if (!($traces.Name -like "*-$fitProcess.nettrace")) { "fit-performance runtime trace for PID $fitProcess" }
    }
  )
  $files = @($manifest + $traces + $logs | Sort-Object Name)
  $copyBytes = ($files | Measure-Object -Property Length -Sum).Sum
  # Budget the copy plus a bounded allowance for its inventory.
  Invoke-CiStorageCheck -Stage retain-fit-performance -StorageArguments @('--scratch-root', $ScratchRoot,
    '--scratch-expected-bytes', ([string]([long]$copyBytes + 64KB)), '--diagnostics', $destination)
  if ($LASTEXITCODE -ne 0) { throw 'Storage admission refused performance retention.' }
  $null = New-Item -ItemType Directory -Path $destination -ErrorAction Stop
  foreach ($item in $files) {
    [IO.File]::Copy($item.FullName, (Join-Path $destination $item.Name), $false)
  }
  $inventory = [ordered]@{
    run = $run
    source = $source
    files = @($files | ForEach-Object { [ordered]@{ name = $_.Name; bytes = $_.Length } })
    missing = $missing
  }
  $inventory | ConvertTo-Json -Depth 4 |
    Out-File -LiteralPath (Join-Path $destination 'inventory.json') -NoClobber -Encoding utf8 -ErrorAction Stop
  Write-Output "Retained $($files.Count) fit-performance files at $destination"
}
