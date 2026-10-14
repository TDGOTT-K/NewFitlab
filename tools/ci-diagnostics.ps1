param([Parameter(Mandatory)][string]$OutputDirectory)

# Best effort only: collection failures must never replace the original gate/test failure.
$ErrorActionPreference = 'Continue'
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
$captured = [DateTime]::UtcNow.ToString('O')
$timestamp = [System.Diagnostics.Stopwatch]::GetTimestamp()
$collectionErrors = @()
$cpu = Get-CimInstance Win32_PerfFormattedData_PerfOS_Processor -Filter "Name='_Total'" `
  -ErrorAction SilentlyContinue -ErrorVariable +collectionErrors
$memory = Get-CimInstance Win32_PerfFormattedData_PerfOS_Memory `
  -ErrorAction SilentlyContinue -ErrorVariable +collectionErrors
$processes = @(Get-CimInstance Win32_PerfFormattedData_PerfProc_Process `
  -ErrorAction SilentlyContinue -ErrorVariable +collectionErrors | Where-Object {
    $_.Name -match '^(dotnet|testhost(?:\.x86)?|node|NEngine\..*\.Tests)(#\d+)?$'
  } | Select-Object Name, IDProcess, PercentProcessorTime, WorkingSet, PrivateBytes)
$commands = @(Get-CimInstance Win32_Process -Filter `
  "Name='dotnet.exe' OR Name='testhost.exe' OR Name='testhost.x86.exe' OR Name='node.exe' OR Name LIKE 'NEngine.%'" `
  -ErrorAction SilentlyContinue -ErrorVariable +collectionErrors |
  Select-Object ProcessId, ParentProcessId, Name, CommandLine, CreationDate, UserModeTime, KernelModeTime,
    WorkingSetSize, PrivatePageCount)
[ordered]@{
  captured_utc = $captured
  captured_timestamp = $timestamp
  completed_timestamp = [System.Diagnostics.Stopwatch]::GetTimestamp()
  timestamp_frequency = [System.Diagnostics.Stopwatch]::Frequency
  machine = $env:COMPUTERNAME
  processor_count = [Environment]::ProcessorCount
  cpu_load_percent = $cpu.PercentProcessorTime
  available_memory_bytes = $memory.AvailableBytes
  committed_memory_bytes = $memory.CommittedBytes
  commit_limit_bytes = $memory.CommitLimit
  # Process CPU is percent of one logical CPU; divide by processor_count for host-normalized percent.
  processes = $processes
  process_details = $commands
  collection_errors = @($collectionErrors | ForEach-Object { $_.ToString() })
} | ConvertTo-Json -Depth 6 |
  Set-Content -LiteralPath (Join-Path $OutputDirectory ("host-{0}-{1}.json" -f [DateTime]::UtcNow.Ticks, $PID))
