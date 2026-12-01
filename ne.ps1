# Build/test entry point. SDK and dependencies are pinned; tests must actually run.
param(
  [Parameter(Position=0)][string]$Command='build',
  [string]$Results,
  [Parameter(ValueFromRemainingArguments=$true)][string[]]$Rest
)
$ErrorActionPreference='Stop'
$sdk=Join-Path $PSScriptRoot '.tools/dotnet'
if ($env:NENGINE_DOTNET_ROOT) { $sdk=$env:NENGINE_DOTNET_ROOT }
if (!(Test-Path -LiteralPath (Join-Path $sdk 'dotnet.exe'))) {
  $sdk='D:/AI/GPT6/N号引擎-维护-0.201-r45/.tools/dotnet'
}
$exe=Join-Path $sdk 'dotnet.exe'
if (!(Test-Path -LiteralPath $exe)) { throw 'Set NENGINE_DOTNET_ROOT or run python scripts/bootstrap.py.' }
$env:DOTNET_ROOT=$sdk
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_NOLOGO='1'
$env:PATH="$sdk;$env:PATH"
Push-Location $PSScriptRoot
$priorApi=$env:NENGINE_UPDATE_API
$priorDiagnostics=$env:NENGINE_DIAGNOSTICS_DIR
$priorBenchmarkDiagnostics=$env:NENGINE_BENCHMARK_DIAGNOSTICS
$priorMonitor=$env:NENGINE_DIAGNOSTICS_MONITOR
$priorTemp=$env:TEMP
$priorTmp=$env:TMP
$priorCiMode=$env:NENGINE_CI_PATH_MODE
. (Join-Path $PSScriptRoot 'tools/ci-output-paths.ps1')
$diagnosticCommands=@('ci', 'test', 'bench', 'script-bench')
$commandFailed=$false
$diagnosticMonitor=$null
$storageAdmitted=$false
$storageArguments=@()
function Set-RunStorageArguments {
  $script:storageArguments=@('--workspace', $PSScriptRoot, '--temporary', [IO.Path]::GetTempPath())
  if ($Results) { $script:storageArguments+=@('--results', $Results) }
  if ($Command -in $diagnosticCommands -and $priorMonitor -ne 'disabled') {
    $script:storageArguments+=@('--diagnostics', $env:NENGINE_DIAGNOSTICS_DIR)
  }
  if ($env:NENGINE_CI_SCRATCH_ROOT) {
    $script:storageArguments+=@('--ci-workspace', '--scratch-root', $env:NENGINE_CI_SCRATCH_ROOT)
  }
}
function Start-RunMonitor {
  Assert-CiScratchStorage
  [IO.Directory]::CreateDirectory($env:NENGINE_DIAGNOSTICS_DIR) | Out-Null
  $monitorStart=[Diagnostics.ProcessStartInfo]::new((Get-Process -Id $PID).Path)
  $monitorStart.UseShellExecute=$false
  $monitorStart.CreateNoWindow=$true
  foreach ($argument in @('-NoProfile', '-File', "$PSScriptRoot/tools/ci-monitor.ps1", '-OutputDirectory',
    $env:NENGINE_DIAGNOSTICS_DIR, '-ParentProcessId', "$PID")) { $monitorStart.ArgumentList.Add($argument) }
  $script:diagnosticMonitor=[Diagnostics.Process]::Start($monitorStart)
  $env:NENGINE_DIAGNOSTICS_MONITOR="$($diagnosticMonitor.Id)"
}
function Stop-RunMonitor {
  if (!$diagnosticMonitor) { return }
  try {
    New-Item -ItemType File -Force -Path (Join-Path $env:NENGINE_DIAGNOSTICS_DIR "monitor-$PID.stop") | Out-Null
  } finally {
    if (!$diagnosticMonitor.WaitForExit(10000)) { $diagnosticMonitor.Kill() }
    $diagnosticMonitor.Dispose()
    $script:diagnosticMonitor=$null
    $env:NENGINE_DIAGNOSTICS_MONITOR=$priorMonitor
  }
}
function Assert-RunStorage {
  param([string]$Stage, [switch]$ReportOnly)
  $savedExitCode=$LASTEXITCODE
  try {
    $mode=@()
    if ($ReportOnly) { $mode=@('--report-only') }
    Invoke-CiStorageCheck -Stage $Stage -StorageArguments ($storageArguments + $mode)
    if ($LASTEXITCODE -ne 0 -and !$ReportOnly) { throw "Storage preflight failed at $Stage; see capacity above." }
  } finally { $global:LASTEXITCODE=$savedExitCode }
}
try {
  if ($env:NENGINE_CI_SCRATCH_ROOT -and
      ($Command -in @('bench', 'script-bench') -or $env:NENGINE_CI_PATH_MODE -eq 'performance')) {
    Set-CiPerformancePaths
  }
  if ($Command -in @('ci', 'test') -and !$Results) {
    $Results=Join-Path $PSScriptRoot ("artifacts/tests/"+[guid]::NewGuid().ToString('N'))
  }
  if ($Command -in $diagnosticCommands -and $priorMonitor -ne 'disabled' -and !$env:NENGINE_DIAGNOSTICS_DIR) {
    $env:NENGINE_DIAGNOSTICS_DIR=Join-Path $PSScriptRoot ("artifacts/diagnostics/"+[guid]::NewGuid().ToString('N'))
  }
  if ($Command -in ($diagnosticCommands + @('check'))) {
    Set-RunStorageArguments
    Assert-RunStorage 'preflight'
    $storageAdmitted=$true
  }
  if ($Command -in $diagnosticCommands -and $priorMonitor -ne 'disabled') {
    try {
      $env:NENGINE_BENCHMARK_DIAGNOSTICS='1'
      if (!$priorMonitor) {
        Start-RunMonitor
      }
    } catch {
      if ($env:NENGINE_CI_SCRATCH_ROOT) { throw }
      Write-Warning "Failure diagnostic startup failed: $_"
      $env:NENGINE_BENCHMARK_DIAGNOSTICS=$null
      $env:NENGINE_DIAGNOSTICS_MONITOR='disabled'
    }
  }
  $crashOptions=@()
  if ($Command -in @('ci', 'test') -and $env:NENGINE_CAPTURE_CRASH_DUMP -eq '1') {
    $crashOptions=@('--blame-crash', '--blame-crash-dump-type', 'mini')
  }
  if ((& $exe --version).Trim() -ne (Get-Content global.json | ConvertFrom-Json).sdk.version) {
    throw 'SDK does not match global.json.'
  }
  Remove-Item Env:NENGINE_UPDATE_API -ErrorAction SilentlyContinue
  . (Join-Path $PSScriptRoot 'tools/prepare-static.ps1')
  . (Join-Path $PSScriptRoot 'tools/runtime-diagnostics.ps1')
  if ($Command -in @('check', 'ci')) {
    Initialize-StaticData $PSScriptRoot $exe -RequireBuildCache:($Command -eq 'ci')
  }
  switch ($Command) {
    'build' {
      & python tools/check_source.py
      if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      & $exe build NEngine.slnx -c Release -m:1 --nologo -v:minimal `
        -p:RestoreLockedMode=true -p:UseSharedCompilation=false
    }
    'test' {
      $filter=@()
      $reportOptions=@()
      if ($Rest.Count -gt 0) { $filter=@('--filter',$Rest[0]); $reportOptions=@('--filtered') }
      if ($env:NENGINE_CI_SCRATCH_ROOT) {
        $requestedFilter=if ($Rest.Count -gt 0) { $Rest[0] } else { '' }
        $filter=@('--filter', (Get-CiFitTestFilter -Filter $requestedFilter -Functional))
      }
      Assert-RunStorage 'before-test'
      Invoke-RuntimeDiagnostics 'test' {
        & $exe test NEngine.slnx -c Release -m:1 --nologo -v:minimal -p:RestoreLockedMode=true `
          -p:UseSharedCompilation=false --logger trx --results-directory $Results @filter @crashOptions
      }
      if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      if ($env:NENGINE_CI_SCRATCH_ROOT) {
        Set-CiRunPerformancePaths
        Invoke-CiFitGateTests -Dotnet $exe -Results $Results -Filter $requestedFilter -CrashOptions $crashOptions
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      }
      & python tools/check_trx.py $Results @reportOptions
      if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      Assert-RunStorage 'after-test'
    }
    'ci' {
      # Everything that does not need the local frozen oracle (projects that reference NEngineOracleDir).
      & python tools/check_source.py
      if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      & python tools/catalog_golden.py
      if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      $projects=([xml](Get-Content NEngine.slnx)).SelectNodes('//Project') | ForEach-Object { $_.Path } |
        Where-Object { !(Select-String -LiteralPath $_ -Pattern 'NEngineOracleDir' -Quiet) }
      foreach ($project in $projects) {
        Assert-RunStorage "before-build:$project"
        & $exe build $project -c Release -m:1 --nologo -v:minimal -p:RestoreLockedMode=true `
          -p:UseSharedCompilation=false
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      }
      & python -B tests/tooling/test_scenario_open_rule_set.py --dotnet $exe --install-dependency
      if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      # FrozenBoundaryTests reads oracle/raw sources, so it stays with the local oracle suite.
      $ciFilter='FullyQualifiedName!~FrozenBoundaryTests'
      foreach ($project in $projects | Where-Object { $_ -like 'tests/*.Tests/*' }) {
        $projectFilter=$ciFilter
        if ($project -eq 'tests/NEngine.Engine.Tests/NEngine.Engine.Tests.csproj') {
          $projectFilter=Get-CiFitTestFilter -Filter $ciFilter -Functional
        }
        Assert-RunStorage "before-test:$project"
        Invoke-RuntimeDiagnostics 'ci-test' {
          & $exe test $project -c Release --no-build --nologo -v:minimal --logger trx --results-directory $Results `
            --filter $projectFilter @crashOptions
        }
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
        & python tools/check_trx.py $Results
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
        Assert-RunStorage "after-test:$project"
      }
      & $exe tools/NEngine.DataTool/bin/Release/net10.0/NEngine.DataTool.dll `
        coverage --check data/effects-coverage.json
      if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      Set-CiRunPerformancePaths
      Invoke-CiFitGateTests -Dotnet $exe -Results $Results -CrashOptions $crashOptions
      if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      & python tools/check_trx.py (Join-Path $Results 'fit-performance')
      if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      Assert-RunStorage 'before-static-load'
      Invoke-RuntimeDiagnostics 'static-load' {
        & $exe tools/NEngine.DataTool/bin/Release/net10.0/NEngine.DataTool.dll load-benchmark
      }
      if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      Assert-RunStorage 'after-static-load'
      & $PSCommandPath bench
      if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      & $PSCommandPath script-bench
    }
    'oracle' { & pwsh -NoProfile -File tools/build-oracle.ps1 @Rest }
    'api' {
      $env:NENGINE_UPDATE_API='1'
      & $exe test tests/NEngine.Architecture.Tests -c Release --nologo -v:minimal `
        --filter 'FullyQualifiedName~KernelApi' -p:RestoreLockedMode=true -p:UseSharedCompilation=false
    }
    'demo' { & $exe run --project src/NEngine.Cli -c Release --no-build -- foundation-demo }
    'serve' {
      if ($Rest.Count -ne 1 -or $Rest[0] -ne '--stdio') { throw 'Usage: ./ne.ps1 serve --stdio' }
      # Build diagnostics belong on stderr; stdout is exclusively newline-delimited JSON-RPC.
      & $exe build src/NEngine.Cli -c Release -m:1 --nologo -v:minimal `
        -p:RestoreLockedMode=true -p:UseSharedCompilation=false | ForEach-Object { [Console]::Error.WriteLine($_) }
      if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      & $exe src/NEngine.Cli/bin/Release/net10.0/NEngine.Cli.dll serve --stdio
    }
    'bench' {
      if ($Rest.Count -gt 1 -or ($Rest.Count -eq 1 -and $Rest[0] -ne '--smoke')) {
        throw 'Usage: ./ne.ps1 bench [--smoke]'
      }
      & $exe build src/NEngine.Cli -c Release -m:1 --nologo -v:minimal `
        -p:RestoreLockedMode=true -p:UseSharedCompilation=false
      if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      Write-Output "sdk=$((& $exe --version).Trim()) engine_commit=$((& git rev-parse HEAD).Trim())"
      Assert-RunStorage 'before-combat-benchmark'
      Invoke-RuntimeDiagnostics 'combat' {
        $benchmarkStart=[System.Diagnostics.ProcessStartInfo]::new($exe)
        $benchmarkStart.UseShellExecute=$false
        $benchmarkStart.CreateNoWindow=$true
        $benchmarkStart.RedirectStandardOutput=$true
        $benchmarkStart.RedirectStandardError=$true
        $benchmarkStart.ArgumentList.Add('src/NEngine.Cli/bin/Release/net10.0/NEngine.Cli.dll')
        $benchmarkStart.ArgumentList.Add('combat-benchmark')
        foreach ($argument in $Rest) { $benchmarkStart.ArgumentList.Add($argument) }
        # Benchmark-only: avoid background-GC counter tail artifacts; https://github.com/dotnet/runtime/issues/134724
        $benchmarkStart.Environment['DOTNET_gcConcurrent']='0'
        $benchmarkProcess=[System.Diagnostics.Process]::Start($benchmarkStart)
        $benchmarkOutput=$benchmarkProcess.StandardOutput.ReadToEndAsync()
        $benchmarkError=$benchmarkProcess.StandardError.ReadToEndAsync()
        $benchmarkProcess.WaitForExit()
        Write-Output $benchmarkOutput.GetAwaiter().GetResult()
        [Console]::Error.Write($benchmarkError.GetAwaiter().GetResult())
        $global:LASTEXITCODE=$benchmarkProcess.ExitCode
        $benchmarkProcess.Dispose()
      }
      if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      Assert-RunStorage 'after-combat-benchmark'
    }
    'check' {
      # Every case against the references; see docs/ARCHITECTURE.md section 9.
      & $exe build tools/NEngine.Check -c Release -v:q --nologo
      if ($LASTEXITCODE -eq 0) { & $exe tools/NEngine.Check/bin/Release/net10.0/NEngine.Check.dll @Rest }
    }
    'replay' {
      if ($Rest.Count -ne 2 -or $Rest[0] -ne 'verify') { throw 'Usage: ./ne.ps1 replay verify <file>' }
      & $exe build src/NEngine.Cli -c Release -m:1 --nologo -v:minimal `
        -p:RestoreLockedMode=true -p:UseSharedCompilation=false
      if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      & $exe src/NEngine.Cli/bin/Release/net10.0/NEngine.Cli.dll replay @Rest
    }
    'script-bench' {
      & $exe build tools/NEngine.ScriptBench -c Release -m:1 --nologo -v:minimal `
        -p:RestoreLockedMode=true -p:UseSharedCompilation=false
      if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      Assert-RunStorage 'before-script-benchmark'
      Invoke-RuntimeDiagnostics 'script' {
        & $exe tools/NEngine.ScriptBench/bin/Release/net10.0/NEngine.ScriptBench.dll @Rest
      }
      if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      Assert-RunStorage 'after-script-benchmark'
    }
    'data' {
      if ($Rest.Count -eq 1 -and $Rest[0] -eq '--ensure') {
        Initialize-StaticData $PSScriptRoot $exe -RequireBuildCache
        break
      }
      if ($Rest.Count -gt 0 -and $Rest[0] -eq 'coverage') {
        $coverageArgs=@($Rest | Select-Object -Skip 1)
        $coverageCheck=@()
        if ($coverageArgs.Count -gt 0 -and $coverageArgs[0] -eq '--check') {
          $coverageCheck=@('--check')
          $coverageArgs=@($coverageArgs | Select-Object -Skip 1)
        }
        if ($coverageArgs.Count -gt 1) { throw 'Usage: ./ne.ps1 data coverage [--check] [out.json]' }
        $coverageOut = if ($coverageArgs.Count -eq 1) { $coverageArgs[0] } else { 'data/effects-coverage.json' }
        & $exe run --project tools/NEngine.DataTool -c Release -- coverage @coverageCheck $coverageOut
        break
      }
      Import-PinnedStaticData $PSScriptRoot $exe
      $lock = Get-Content data/source-lock.json -Raw | ConvertFrom-Json
      $out = Join-Path $PSScriptRoot ".cache/static/$($lock.buildNumber).bin"
      & $exe run --project tools/NEngine.DataTool -c Release --no-build -- stats $out
    }
    default { throw "Unknown command: $Command" }
  }
  if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
} catch {
  $commandFailed=$true
  throw
} finally {
  $commandExitCode=$LASTEXITCODE
  if ($storageArguments.Count -gt 0 -and ($commandFailed -or $commandExitCode -ne 0)) {
    try { Assert-RunStorage 'failure' -ReportOnly } catch { Write-Warning "Storage inspection failed: $_" }
  }
  if ($storageAdmitted -and $Command -in $diagnosticCommands -and ($commandFailed -or $commandExitCode -ne 0)) {
    try {
      Assert-CiScratchStorage
      & "$PSScriptRoot/tools/ci-diagnostics.ps1" -OutputDirectory $env:NENGINE_DIAGNOSTICS_DIR
      if ($Results) {
        New-Item -ItemType Directory -Force -Path $env:NENGINE_DIAGNOSTICS_DIR | Out-Null
        $Results | Set-Content -LiteralPath (Join-Path $env:NENGINE_DIAGNOSTICS_DIR 'test-results-path.txt')
      }
      Write-Output "Failure diagnostics: $env:NENGINE_DIAGNOSTICS_DIR"
    }
    catch { Write-Warning "Failure diagnostic collection failed: $_" }
  }
  if ($diagnosticMonitor) {
    try {
      Stop-RunMonitor
    } catch { Write-Warning "Failure diagnostic monitor cleanup failed: $_" }
  }
  # Managed performance diagnostics are already sealed with the job root; only legacy CI needs a copy.
  if (!$env:FITLAB_JOB_ROOT -and $storageAdmitted -and $Command -eq 'ci' -and
      ($commandFailed -or $commandExitCode -ne 0) -and
      $env:GITHUB_ACTIONS -eq 'true' -and $env:NENGINE_CI_PATH_MODE -eq 'performance') {
    try {
      . (Join-Path $PSScriptRoot 'tools/ci-retain-fit.ps1')
      Save-CiFitDiagnostics -OutputDirectory $priorDiagnostics
    } catch { Write-Warning "Fit-performance retention refused: $_" }
  }
  $LASTEXITCODE=$commandExitCode
  $env:NENGINE_DIAGNOSTICS_DIR=$priorDiagnostics
  $env:NENGINE_BENCHMARK_DIAGNOSTICS=$priorBenchmarkDiagnostics
  $env:NENGINE_DIAGNOSTICS_MONITOR=$priorMonitor
  $env:NENGINE_UPDATE_API=$priorApi
  $env:TEMP=$priorTemp
  $env:TMP=$priorTmp
  $env:NENGINE_CI_PATH_MODE=$priorCiMode
  Pop-Location
}
