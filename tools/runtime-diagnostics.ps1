# Startup EventPipe includes short-lived FitBench and the actual xUnit child, not just VSTest's testhost.
# Streaming retains the full event sequence rather than overwriting a circular tail. No CPU/stack sampling.
# .NET 10 expands {pid} in EventPipeOutputPath before enabling the startup session.
. (Join-Path $PSScriptRoot 'ci-output-paths.ps1')

function Get-RuntimeDiagnosticSettings {
  param([string]$Prefix)
  return [ordered]@{
    DOTNET_EnableEventPipe='1'
    # GC, loader, JIT, contention and threading (including thread-pool adjustment events), verbose.
    DOTNET_EventPipeConfig='Microsoft-Windows-DotNETRuntime:0x14019:5'
    DOTNET_EventPipeOutputPath="$Prefix-{pid}.nettrace"
    DOTNET_EventPipeOutputStreaming='1'
    DOTNET_EventPipeCircularMB='4'
    DOTNET_EventPipeEnableStackwalk='0'
  }
}

function Invoke-RuntimeDiagnostics {
  param([string]$Name, [scriptblock]$Action)

  # Scope EventPipe to the dedicated cold-fit process tree or one requested investigation.
  $selected = $Name -eq 'fit-performance' -or $env:NENGINE_TRACE_STAGE -eq $Name
  if (!$selected -or !$env:NENGINE_DIAGNOSTICS_DIR -or $env:NENGINE_BENCHMARK_DIAGNOSTICS -ne '1') {
    & $Action
    return
  }
  $prefix=Join-Path ([IO.Path]::GetFullPath($env:NENGINE_DIAGNOSTICS_DIR)) (
    'runtime-' + $Name + '-' + [guid]::NewGuid().ToString('N'))
  $settings=Get-RuntimeDiagnosticSettings -Prefix $prefix
  $previous=@{}
  foreach ($key in $settings.Keys) { $previous[$key]=[Environment]::GetEnvironmentVariable($key) }
  try {
    try {
      if ($env:NENGINE_CI_SCRATCH_ROOT) { Assert-CiScratchStorage }
      [IO.Directory]::CreateDirectory($env:NENGINE_DIAGNOSTICS_DIR) | Out-Null
      [ordered]@{
        captured_utc=[DateTime]::UtcNow.ToString('O')
        captured_timestamp=[Diagnostics.Stopwatch]::GetTimestamp()
        timestamp_frequency=[Diagnostics.Stopwatch]::Frequency
        parent_pid=$PID
        invocation=$Name
        observer_effect='Tracing adds overhead; traced runs still enforce the original gates and retain every sample.'
        settings=$settings
        keywords=[ordered]@{
          gc='0x1'
          loader='0x8'
          jit='0x10'
          contention='0x4000'
          threading='0x10000'
        }
        limitations='EventPipe is not an OS context-switch/page-fault or native V8 trace; check lost events.'
      } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath "$prefix.json"
      foreach ($key in $settings.Keys) { [Environment]::SetEnvironmentVariable($key, $settings[$key]) }
    } catch {
      # Legacy/local diagnostics remain best effort; explicitly routed CI must stop without a fallback.
      foreach ($key in $settings.Keys) { [Environment]::SetEnvironmentVariable($key, $previous[$key]) }
      if ($env:NENGINE_CI_SCRATCH_ROOT) { throw }
      Write-Warning "Runtime trace setup failed: $_"
    }
    & $Action
  } finally {
    $commandExitCode=$LASTEXITCODE
    foreach ($key in $settings.Keys) { [Environment]::SetEnvironmentVariable($key, $previous[$key]) }
    $global:LASTEXITCODE=$commandExitCode
  }
}
