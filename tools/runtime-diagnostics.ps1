# Startup EventPipe includes short-lived FitBench and the actual xUnit child, not just VSTest's testhost.
# Streaming retains the full event sequence rather than overwriting a circular tail. No CPU/stack sampling.
# .NET 10 expands {pid} in EventPipeOutputPath before enabling the startup session.
function Invoke-RuntimeDiagnostics {
  param([string]$Name, [scriptblock]$Action)

  if (!$env:NENGINE_DIAGNOSTICS_DIR -or $env:NENGINE_BENCHMARK_DIAGNOSTICS -ne '1') {
    & $Action
    return
  }
  $prefix=Join-Path ([IO.Path]::GetFullPath($env:NENGINE_DIAGNOSTICS_DIR)) (
    'runtime-' + $Name + '-' + [guid]::NewGuid().ToString('N'))
  $settings=[ordered]@{
    DOTNET_EnableEventPipe='1'
    # GC, loader, JIT, contention and threading (including thread-pool adjustment events), verbose.
    DOTNET_EventPipeConfig='Microsoft-Windows-DotNETRuntime:0x14019:5'
    DOTNET_EventPipeOutputPath="$prefix-{pid}.nettrace"
    DOTNET_EventPipeOutputStreaming='1'
    DOTNET_EventPipeCircularMB='4'
    DOTNET_EventPipeEnableStackwalk='0'
  }
  $previous=@{}
  foreach ($key in $settings.Keys) { $previous[$key]=[Environment]::GetEnvironmentVariable($key) }
  try {
    try {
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
        trace_integrity=('Unchecked at capture time. Report EventsLost and truncation separately; ' +
          'absence in a lossy trace is not proof that an event did not occur.')
      } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath "$prefix.json"
      foreach ($key in $settings.Keys) { [Environment]::SetEnvironmentVariable($key, $settings[$key]) }
    } catch {
      # A diagnostic setup failure must not prevent the original command from running.
      foreach ($key in $settings.Keys) { [Environment]::SetEnvironmentVariable($key, $previous[$key]) }
      Write-Warning "Runtime trace setup failed: $_"
    }
    & $Action
  } finally {
    $commandExitCode=$LASTEXITCODE
    foreach ($key in $settings.Keys) { [Environment]::SetEnvironmentVariable($key, $previous[$key]) }
    $global:LASTEXITCODE=$commandExitCode
  }
}
