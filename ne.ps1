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
$diagnosticCommands=@('ci', 'test', 'bench', 'script-bench')
$commandFailed=$false
$diagnosticMonitor=$null
try {
  if ($Command -in $diagnosticCommands -and $priorMonitor -ne 'disabled') {
    try {
      if (!$env:NENGINE_DIAGNOSTICS_DIR) {
        $env:NENGINE_DIAGNOSTICS_DIR=Join-Path $PSScriptRoot ("artifacts/diagnostics/"+[guid]::NewGuid().ToString('N'))
      }
      $env:NENGINE_BENCHMARK_DIAGNOSTICS='1'
      if (!$priorMonitor) {
        New-Item -ItemType Directory -Force -Path $env:NENGINE_DIAGNOSTICS_DIR | Out-Null
        $monitorStart=[System.Diagnostics.ProcessStartInfo]::new((Get-Process -Id $PID).Path)
        $monitorStart.UseShellExecute=$false
        $monitorStart.CreateNoWindow=$true
        foreach ($argument in @('-NoProfile', '-File', "$PSScriptRoot/tools/ci-monitor.ps1", '-OutputDirectory',
          $env:NENGINE_DIAGNOSTICS_DIR, '-ParentProcessId', "$PID")) { $monitorStart.ArgumentList.Add($argument) }
        $diagnosticMonitor=[System.Diagnostics.Process]::Start($monitorStart)
        $env:NENGINE_DIAGNOSTICS_MONITOR="$($diagnosticMonitor.Id)"
      }
    } catch {
      Write-Warning "Failure diagnostic startup failed: $_"
      $env:NENGINE_BENCHMARK_DIAGNOSTICS=$null
      $env:NENGINE_DIAGNOSTICS_MONITOR='disabled'
    }
  }
  $crashOptions=@()
  if ($Command -in @('ci', 'test')) { $crashOptions=@('--blame-crash', '--blame-crash-dump-type', 'mini') }
  if ((& $exe --version).Trim() -ne (Get-Content global.json | ConvertFrom-Json).sdk.version) {
    throw 'SDK does not match global.json.'
  }
  Remove-Item Env:NENGINE_UPDATE_API -ErrorAction SilentlyContinue
  switch ($Command) {
    'build' {
      & python tools/check_source.py
      if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      & $exe build NEngine.slnx -c Release -m:1 --nologo -v:minimal `
        -p:RestoreLockedMode=true -p:UseSharedCompilation=false
    }
    'test' {
      if (!$Results) { $Results=Join-Path $PSScriptRoot ("artifacts/tests/"+[guid]::NewGuid().ToString('N')) }
      $filter=@()
      $reportOptions=@()
      if ($Rest.Count -gt 0) { $filter=@('--filter',$Rest[0]); $reportOptions=@('--filtered') }
      & $exe test NEngine.slnx -c Release -m:1 --nologo -v:minimal -p:RestoreLockedMode=true `
        -p:UseSharedCompilation=false --logger trx --results-directory $Results @filter @crashOptions
      if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      & python tools/check_trx.py $Results @reportOptions
    }
    'ci' {
      # Everything that does not need the local frozen oracle (projects that reference NEngineOracleDir).
      & python tools/check_source.py
      if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      & python tools/catalog_golden.py
      if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      if (!$Results) { $Results=Join-Path $PSScriptRoot ("artifacts/tests/"+[guid]::NewGuid().ToString('N')) }
      $projects=([xml](Get-Content NEngine.slnx)).SelectNodes('//Project') | ForEach-Object { $_.Path } |
        Where-Object { !(Select-String -LiteralPath $_ -Pattern 'NEngineOracleDir' -Quiet) }
      foreach ($project in $projects) {
        & $exe build $project -c Release -m:1 --nologo -v:minimal -p:RestoreLockedMode=true `
          -p:UseSharedCompilation=false
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      }
      # FrozenBoundaryTests reads oracle/raw sources, so it stays with the local oracle suite.
      $ciFilter='FullyQualifiedName!~FrozenBoundaryTests'
      foreach ($project in $projects | Where-Object { $_ -like 'tests/*.Tests/*' }) {
        & $exe test $project -c Release --no-build --nologo -v:minimal --logger trx --results-directory $Results `
          --filter $ciFilter @crashOptions
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      }
      & python tools/check_trx.py $Results
      if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      & $exe tools/NEngine.DataTool/bin/Release/net10.0/NEngine.DataTool.dll `
        coverage --check data/effects-coverage.json
      if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      & $exe tools/NEngine.DataTool/bin/Release/net10.0/NEngine.DataTool.dll load-benchmark
      if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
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
      $LASTEXITCODE=$benchmarkProcess.ExitCode
      $benchmarkProcess.Dispose()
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
      & $exe tools/NEngine.ScriptBench/bin/Release/net10.0/NEngine.ScriptBench.dll @Rest
    }
    'data' {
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
      # SDE zip -> .cache/static/<build>.bin, and current.bin pointing at it. Zip from NENGINE_SDE_ZIP or downloaded.
      $lock = Get-Content data/source-lock.json -Raw | ConvertFrom-Json
      $zip = $env:NENGINE_SDE_ZIP
      if (!$zip) { $zip = Join-Path $PSScriptRoot ".cache/sde/$(Split-Path $lock.sourceUrl -Leaf)" }
      if (!(Test-Path -LiteralPath $zip)) {
        # Download beside the target, then rename: a cancelled job never leaves a truncated zip behind.
        New-Item -ItemType Directory -Force (Split-Path $zip) | Out-Null
        Invoke-WebRequest $lock.sourceUrl -OutFile "$zip.part"
        Move-Item -LiteralPath "$zip.part" $zip -Force
      }
      if ((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLower() -ne $lock.sha256) {
        throw "SDE zip sha256 does not match data/source-lock.json: $zip"
      }
      $out = Join-Path $PSScriptRoot ".cache/static/$($lock.buildNumber).bin"
      & $exe run --project tools/NEngine.DataTool -c Release -- import $zip $lock.buildNumber $out
      if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      Copy-Item -LiteralPath $out (Join-Path $PSScriptRoot '.cache/static/current.bin') -Force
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
  if ($Command -in $diagnosticCommands -and ($commandFailed -or $commandExitCode -ne 0)) {
    try {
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
      New-Item -ItemType File -Force -Path (Join-Path $env:NENGINE_DIAGNOSTICS_DIR "monitor-$PID.stop") | Out-Null
      if (!$diagnosticMonitor.WaitForExit(10000)) { $diagnosticMonitor.Kill() }
      $diagnosticMonitor.Dispose()
    } catch { Write-Warning "Failure diagnostic monitor cleanup failed: $_" }
  }
  $LASTEXITCODE=$commandExitCode
  $env:NENGINE_DIAGNOSTICS_DIR=$priorDiagnostics
  $env:NENGINE_BENCHMARK_DIAGNOSTICS=$priorBenchmarkDiagnostics
  $env:NENGINE_DIAGNOSTICS_MONITOR=$priorMonitor
  $env:NENGINE_UPDATE_API=$priorApi
  Pop-Location
}
