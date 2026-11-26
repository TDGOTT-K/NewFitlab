param([switch]$Initialize)

# Future-job output routing only. Existing workspace/runtime/tool-cache locations are not relocated.
function Get-CiScratchRoot {
  if ($env:FITLAB_JOB_ROOT) {
    $expected="D:/FitLabData/active/NewFitlab-$env:GITHUB_RUN_ID-$env:GITHUB_RUN_ATTEMPT"
    if ([IO.Path]::GetFullPath($expected) -ne [IO.Path]::GetFullPath($env:FITLAB_JOB_ROOT)) {
      throw 'Invalid operator-assigned job root.'
    }
    return $expected
  }
  return 'D:/AO-Scratch-NewFitlab-CI'
}

function Get-CiPerformanceDirectory([string]$ScratchRoot, [string]$Run) {
  if ($env:FITLAB_JOB_ROOT) { return Join-Path $ScratchRoot "engine/diagnostics/performance/$Run" }
  return Join-Path $env:RUNNER_TEMP "newfitlab-performance/$Run"
}

function Invoke-CiStorageCheck {
  param([string]$Stage, [string[]]$StorageArguments = @())
  # Completion records describe process return, not admission; callers still enforce the native exit code.
  $timingId=[guid]::NewGuid().ToString('N')
  $timer=[Diagnostics.Stopwatch]::StartNew()
  $nativeExit=$null
  $completed=$false
  $record=[ordered]@{kind='storage_timing';phase='caller';event='begin';stage=$Stage
    invocation=$timingId;pid=$PID;captured_utc=[DateTime]::UtcNow.ToString('O')}
  $record | ConvertTo-Json -Compress
  try {
    & python "$PSScriptRoot/check_storage.py" --stage $Stage --timing-id $timingId @StorageArguments
    $nativeExit=$LASTEXITCODE
    $completed=$true
  } finally {
    $timer.Stop()
    $record.event='end'
    $record.captured_utc=[DateTime]::UtcNow.ToString('O')
    $record['wall_ms']=$timer.Elapsed.TotalMilliseconds
    $record['completed']=$completed
    $record['exit_code']=$nativeExit
    $record | ConvertTo-Json -Compress
    if ($completed) { $global:LASTEXITCODE=$nativeExit }
  }
}

function Assert-CiScratchStorage {
  if (!$env:NENGINE_CI_SCRATCH_ROOT) { return }
  Invoke-CiStorageCheck -Stage ci-output-paths -StorageArguments @('--scratch-root', $env:NENGINE_CI_SCRATCH_ROOT)
  if ($LASTEXITCODE -ne 0) { throw 'CI scratch admission failed; no fallback.' }
}

function Set-CiPerformancePaths {
  if (!$env:NENGINE_CI_SCRATCH_ROOT) { return }
  foreach ($key in @('NENGINE_CI_ORIGINAL_TEMP', 'NENGINE_CI_ORIGINAL_TMP', 'NENGINE_CI_PERFORMANCE_DIR')) {
    if (![Environment]::GetEnvironmentVariable($key)) { throw "Missing original performance path: $key" }
  }
  $env:TEMP=$env:NENGINE_CI_ORIGINAL_TEMP
  $env:TMP=$env:NENGINE_CI_ORIGINAL_TMP
  $env:NENGINE_DIAGNOSTICS_DIR=$env:NENGINE_CI_PERFORMANCE_DIR
  $env:NENGINE_CI_PATH_MODE='performance'
  Write-Output "Performance paths: TEMP=$env:TEMP TMP=$env:TMP diagnostics=$env:NENGINE_DIAGNOSTICS_DIR"
}

function Get-CiFitTestFilter {
  param([string]$Filter = '', [switch]$Functional)
  $names=@('CompilingAFitIsFast', 'FirstFitCompilationMeetsStartupLimit')
  $operator=if ($Functional) { '!=' } else { '=' }
  $join=if ($Functional) { '&' } else { '|' }
  $selection=($names | ForEach-Object { "FullyQualifiedName${operator}NEngine.Engine.Tests.FitTests.$_" }) -join $join
  if ($Filter) { return "($Filter)&($selection)" }
  return $selection
}

function Set-CiRunPerformancePaths {
  if (!$env:NENGINE_CI_SCRATCH_ROOT) { return }
  # This is the existing transition, now before ALL measured gates, including the fit-only test process.
  Stop-RunMonitor
  Set-CiPerformancePaths
  Set-RunStorageArguments
  Assert-RunStorage 'before-performance-paths'
  if (!$priorMonitor) { Start-RunMonitor }
}

function Invoke-CiFitGateTests {
  param([string]$Dotnet, [string]$Results, [string]$Filter = '', [string[]]$CrashOptions = @())
  $selection=Get-CiFitTestFilter -Filter $Filter
  $fitResults=Join-Path $Results 'fit-performance'
  Assert-RunStorage 'before-fit-performance'
  # Runtime diagnostics sets startup EventPipe before xUnit AND its fresh FitBench child are created.
  Invoke-RuntimeDiagnostics 'fit-performance' {
    & $Dotnet test tests/NEngine.Engine.Tests/NEngine.Engine.Tests.csproj -c Release --no-build --nologo `
      -v:minimal --logger trx --results-directory $fitResults --filter $selection @CrashOptions
  }
  if ($LASTEXITCODE -eq 0) { Assert-RunStorage 'after-fit-performance' }
}

if ($Initialize) {
  $ErrorActionPreference='Stop'
  foreach ($key in @('GITHUB_RUN_ID', 'GITHUB_RUN_ATTEMPT', 'GITHUB_JOB')) {
    if ([Environment]::GetEnvironmentVariable($key) -notmatch '^[a-zA-Z0-9_-]+$') {
      throw "Missing/invalid job identity: $key"
    }
  }
  $env:NENGINE_CI_SCRATCH_ROOT=Get-CiScratchRoot
  Assert-CiScratchStorage
  Invoke-CiStorageCheck -Stage ci-launch -StorageArguments @('--ci-workspace', '--workspace', $env:GITHUB_WORKSPACE,
    '--temporary', $env:TEMP)
  if ($LASTEXITCODE -ne 0) { throw 'Original workspace/temporary admission failed.' }
  $job="ci-$env:GITHUB_JOB"
  $run="$env:GITHUB_RUN_ID-$env:GITHUB_RUN_ATTEMPT"
  $diagnostics=Join-Path $env:NENGINE_CI_SCRATCH_ROOT "engine/diagnostics/$job/$run"
  $temporary=Join-Path $env:NENGINE_CI_SCRATCH_ROOT "engine/temp/$job/$run"
  $performance=Get-CiPerformanceDirectory $env:NENGINE_CI_SCRATCH_ROOT $run
  foreach ($path in @($diagnostics, $temporary, $performance)) {
    if (Test-Path -LiteralPath $path) { throw "Preserve existing output; path is not fresh: $path" }
  }
  [IO.Directory]::CreateDirectory($diagnostics) | Out-Null
  [IO.Directory]::CreateDirectory($temporary) | Out-Null
  $settings=[ordered]@{
    NENGINE_CI_SCRATCH_ROOT=$env:NENGINE_CI_SCRATCH_ROOT
    NENGINE_CI_ORIGINAL_TEMP=$env:TEMP
    NENGINE_CI_ORIGINAL_TMP=$env:TMP
    NENGINE_CI_PERFORMANCE_DIR=$performance
    NENGINE_CI_PATH_MODE='nonperformance'
    NENGINE_DIAGNOSTICS_DIR=$diagnostics
    TEMP=$temporary
    TMP=$temporary
    PYTHONDONTWRITEBYTECODE='1'
  }
  foreach ($key in $settings.Keys) { [Environment]::SetEnvironmentVariable($key, $settings[$key]) }
  $dotnetTemp=(& pwsh -NoProfile -Command '[IO.Path]::GetTempPath()').Trim()
  if ($LASTEXITCODE -ne 0) { throw 'Child temporary path query failed.' }
  $pythonTemp=(& python -c 'import tempfile; print(tempfile.gettempdir())').Trim()
  if ($LASTEXITCODE -ne 0) { throw 'Python temporary path query failed.' }
  foreach ($actual in @($dotnetTemp, $pythonTemp)) {
    if ([IO.Path]::GetFullPath($actual).TrimEnd('/','\') -ne $temporary.Replace('/','\').TrimEnd('\')) {
      throw "Child temporary path did not inherit E: $actual"
    }
  }
  Write-Output "CI paths: diagnostics=$diagnostics results=$diagnostics/tests TEMP=$dotnetTemp Python=$pythonTemp"
  foreach ($key in $settings.Keys) { "$key=$($settings[$key])" | Add-Content -LiteralPath $env:GITHUB_ENV }
}
