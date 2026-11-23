param(
  [Parameter(Mandatory)][string]$OutputDirectory,
  [switch]$SkipProcessInventory
)

# Best effort only: collection failures must never replace the original gate/test failure.
$ErrorActionPreference = 'Continue'
if ($env:GITHUB_ACTIONS -eq 'true' -and $env:NENGINE_CI_PATH_MODE -eq 'nonperformance') {
  $priorExitCode = $LASTEXITCODE
  try {
    # The workflow collector runs after ne ci has returned and its trace writers have exited.
    . (Join-Path $PSScriptRoot 'ci-retain-fit.ps1')
    Save-CiFitDiagnostics -OutputDirectory $OutputDirectory
  } catch {
    Write-Warning "Fit-performance retention refused: $_"
  } finally {
    $global:LASTEXITCODE = $priorExitCode
  }
}
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
$captured = [DateTime]::UtcNow.ToString('O')
$timestamp = [System.Diagnostics.Stopwatch]::GetTimestamp()
$collectionErrors = [Collections.Generic.List[string]]::new()

function Read-OwnObserver {
  try {
    $observer = Get-Process -Id $PID -ErrorAction Stop
    [ordered]@{
      pid = $PID; creation_utc = $observer.StartTime.ToUniversalTime().ToString('O')
      cpu_ms = $observer.TotalProcessorTime.TotalMilliseconds
      working_set_bytes = $observer.WorkingSet64; private_bytes = $observer.PrivateMemorySize64
      unavailable_reason = $null
    }
  } catch {
    [ordered]@{
      pid = $PID; creation_utc = $null; cpu_ms = $null; working_set_bytes = $null; private_bytes = $null
      unavailable_reason = "$($_.FullyQualifiedErrorId): $($_.Exception.Message)"
    }
  }
}
$observerBefore = Read-OwnObserver

# Select fields at the query boundary, especially for process inventory. Never retrieve foreign argv.
function Read-CimSample {
  param([string]$Class, [System.Collections.IDictionary]$Units, [string]$Filter)
  $startedAt = [Diagnostics.Stopwatch]::GetTimestamp()
  $sample = [ordered]@{
    source_class = $Class
    field_units = $Units
    field_unit_unavailable_reasons = [ordered]@{}
    filter = $Filter
    captured_utc = [DateTime]::UtcNow.ToString('O')
    completed_utc = $null
    elapsed_ms = $null
    instances = $null
    unavailable_reason = $null
  }
  foreach ($field in $Units.Keys) {
    if ($null -eq $Units[$field]) {
      $sample.field_unit_unavailable_reasons[$field] = 'Unit not verified; raw value retained without conversion.'
    }
  }
  $query = @{ ClassName = $Class; Property = [string[]]@($Units.Keys); ErrorAction = 'Stop' }
  if ($Filter) { $query.Filter = $Filter }
  try {
    $instances = @(Get-CimInstance @query)
    if ($instances.Count -eq 0) {
      $sample.unavailable_reason = 'Query returned no matching instances.'
    } else {
      $sample.instances = @($instances | ForEach-Object {
        $instance = $_
        $values = [ordered]@{}
        $types = [ordered]@{}
        $missing = [ordered]@{}
        foreach ($field in $Units.Keys) {
          $property = $instance.CimInstanceProperties[$field]
          $values[$field] = if ($null -eq $property) { $null } else { $property.Value }
          $types[$field] = if ($null -eq $property) { $null } else { "$($property.CimType)" }
          if ($null -eq $property) { $missing[$field] = 'Field not returned by provider.' }
          elseif ($null -eq $property.Value) { $missing[$field] = 'Provider returned null.' }
        }
        $values.field_types = $types
        $values.unavailable_fields = $missing
        $values
      })
    }
  } catch {
    $sample.unavailable_reason = "$($_.FullyQualifiedErrorId): $($_.Exception.Message)"
    $collectionErrors.Add("${Class}: $($sample.unavailable_reason)")
  }
  $sample.completed_utc = [DateTime]::UtcNow.ToString('O')
  $sample.elapsed_ms = [Diagnostics.Stopwatch]::GetElapsedTime($startedAt).TotalMilliseconds
  $sample
}

$cpu = Read-CimSample 'Win32_PerfFormattedData_PerfOS_Processor' ([ordered]@{
  Name = 'instance'; PercentProcessorTime = 'percent, host total (not cumulative CPU time)'
}) "Name='_Total'"
$memory = Read-CimSample 'Win32_PerfFormattedData_PerfOS_Memory' ([ordered]@{
  AvailableBytes = 'bytes'; CommittedBytes = 'bytes'; CommitLimit = 'bytes'
  PagesInputPersec = 'pages/second'; PagesOutputPersec = 'pages/second'
})
$pagefiles = Read-CimSample 'Win32_PageFileUsage' ([ordered]@{
  Name = 'path'; AllocatedBaseSize = 'MiB (1048576 bytes)'; CurrentUsage = 'MiB (1048576 bytes)'
})
$logicalDisks = Read-CimSample 'Win32_LogicalDisk' ([ordered]@{
  DeviceID = 'drive'; FreeSpace = 'bytes'
}) "DeviceID='C:' OR DeviceID='D:'"
$diskIo = Read-CimSample 'Win32_PerfFormattedData_PerfDisk_LogicalDisk' ([ordered]@{
  Name = 'instance'; PercentDiskTime = 'percent (may exceed 100)'; PercentIdleTime = 'percent'
  CurrentDiskQueueLength = 'outstanding requests'; AvgDiskQueueLength = 'requests (provider precision)'
  DiskBytesPersec = 'bytes/second'; DiskReadBytesPersec = 'bytes/second'; DiskWriteBytesPersec = 'bytes/second'
  DiskReadsPersec = 'reads/second'; DiskWritesPersec = 'writes/second'; DiskTransfersPersec = 'transfers/second'
}) "Name='C:' OR Name='D:'"
$processes = [ordered]@{ instances = $null; unavailable_reason = 'Skipped: SkipProcessInventory requested.' }
$processDetails = [ordered]@{ instances = $null; unavailable_reason = 'Skipped: SkipProcessInventory requested.' }
if (!$SkipProcessInventory) {
  $processes = Read-CimSample 'Win32_PerfFormattedData_PerfProc_Process' ([ordered]@{
    Name = 'image instance'; IDProcess = 'PID'; PercentProcessorTime = 'percent of one logical CPU'
    WorkingSet = 'bytes'; PrivateBytes = 'bytes'
  }) "Name LIKE 'dotnet%' OR Name LIKE 'testhost%' OR Name LIKE 'node%' OR Name LIKE 'NEngine.%'"
  if ($null -ne $processes.instances) {
    $processes.instances = @($processes.instances | Where-Object {
      $_.Name -match '^(dotnet|testhost(?:\.x86)?|node|NEngine\..*\.Tests)(#\d+)?$'
    })
  }
  $processDetails = Read-CimSample 'Win32_Process' ([ordered]@{
    ProcessId = 'PID'; ParentProcessId = 'PID'; Name = 'image name'; CreationDate = 'datetime'
    UserModeTime = '100 nanoseconds, cumulative'; KernelModeTime = '100 nanoseconds, cumulative'
    WorkingSetSize = 'bytes'; PrivatePageCount = $null
  }) "Name='dotnet.exe' OR Name='testhost.exe' OR Name='testhost.x86.exe' OR Name='node.exe' OR Name LIKE 'NEngine.%'"
}

# A missing instance/field must stay null, not become numeric zero through a cast or subtraction.
$memoryValues = $memory.instances | Select-Object -First 1
$cpuValues = $cpu.instances | Select-Object -First 1
$commitMargin = $null
$marginUnavailable = 'CommitLimit or CommittedBytes unavailable; see memory sample.'
if ($null -ne $memoryValues.CommitLimit -and $null -ne $memoryValues.CommittedBytes) {
  $commitMargin = [long]$memoryValues.CommitLimit - [long]$memoryValues.CommittedBytes
  $marginUnavailable = $null
}
$pagefileBytes = $null
if ($null -ne $pagefiles.instances) {
  $pagefileBytes = @($pagefiles.instances | ForEach-Object {
    [ordered]@{
      name = $_.Name
      allocated_bytes = if ($null -eq $_.AllocatedBaseSize) { $null } else { [long]$_.AllocatedBaseSize * 1048576 }
      used_bytes = if ($null -eq $_.CurrentUsage) { $null } else { [long]$_.CurrentUsage * 1048576 }
      unavailable_fields = $_.unavailable_fields
    }
  })
}
$driveAvailability = [ordered]@{}
foreach ($drive in @('C:', 'D:')) {
  $space = $logicalDisks.instances | Where-Object { $_.DeviceID -eq $drive } | Select-Object -First 1
  $io = $diskIo.instances | Where-Object { $_.Name -eq $drive } | Select-Object -First 1
  $driveAvailability[$drive] = [ordered]@{
    free_space_bytes = $space.FreeSpace
    free_space_unavailable_reason = if ($null -ne $space.FreeSpace) { $null } else {
      'FreeSpace unavailable for requested drive; see logical_disks sample.'
    }
    io_unavailable_reason = if ($null -ne $io) { $null } else {
      'Requested instance unavailable; see disk_io sample.'
    }
  }
}
$observerAfter = Read-OwnObserver
$observerDeltas = [ordered]@{}
foreach ($field in @('cpu_ms', 'working_set_bytes', 'private_bytes')) {
  $observerDeltas[$field] = if ($null -eq $observerBefore[$field] -or $null -eq $observerAfter[$field]) {
    $null
  } else { $observerAfter[$field] - $observerBefore[$field] }
}
$completed = [Diagnostics.Stopwatch]::GetTimestamp()
[ordered]@{
  captured_utc = $captured
  captured_timestamp = $timestamp
  completed_timestamp = $completed
  timestamp_frequency = [System.Diagnostics.Stopwatch]::Frequency
  machine = $env:COMPUTERNAME
  processor_count = [Environment]::ProcessorCount
  observer = [ordered]@{
    before = $observerBefore; after = $observerAfter; deltas = $observerDeltas
    elapsed_ms = [Diagnostics.Stopwatch]::GetElapsedTime($timestamp, $completed).TotalMilliseconds
    limitations = 'Own-process endpoints only, not lifetime/transient peaks or allocations. Excludes output ' +
      'serialization/file I/O and initial directory creation. Query elapsed includes selected-field projection; ' +
      'queries are sequential, non-atomic and have observer overhead. A zero reported CPU delta is not proof ' +
      'of zero cost. No admission/ownership/causation verdict.'
  }
  cpu_load_percent = $cpuValues.PercentProcessorTime
  available_memory_bytes = $memoryValues.AvailableBytes
  committed_memory_bytes = $memoryValues.CommittedBytes
  commit_limit_bytes = $memoryValues.CommitLimit
  commit_margin_bytes = $commitMargin
  commit_margin_unavailable_reason = $marginUnavailable
  pages_input_per_sec = $memoryValues.PagesInputPersec
  pages_output_per_sec = $memoryValues.PagesOutputPersec
  pagefiles_bytes = $pagefileBytes
  pagefile_conversion = 'AllocatedBaseSize and CurrentUsage are separate provider MiB values; bytes = MiB * 1048576.'
  drive_availability = $driveAvailability
  resource_samples = [ordered]@{
    memory = $memory; pagefiles = $pagefiles; logical_disks = $logicalDisks; disk_io = $diskIo; cpu = $cpu
    process_inventory = $processes; process_details = $processDetails
  }
  accounting_scope = 'Host/shared observations, not worker ownership or admission. Retain C/D FreeSpace and ' +
    'per-path pagefile allocation separately from usage for shared-drop-minus-positive-pageallocation-growth ' +
    'protection inputs. No own/shared delta attribution, protection change or capacity verdict.'
  disk_io_scope = 'C: and D: instances only; _Total is excluded. No derived latency or unsupported queue values.'
  # Process CPU is percent of one logical CPU; divide by processor_count for host-normalized percent.
  process_limitations = 'Inventory is identity/counters only, not ownership/purpose. Provider zero CPU/memory ' +
    'counters may be ambiguous; no idle/drain verdict. PrivatePageCount units unverified; no byte conversion.'
  processes = $processes.instances
  process_details = $processDetails.instances
  collection_errors = @($collectionErrors)
} | ConvertTo-Json -Depth 9 |
  Out-File -LiteralPath (Join-Path $OutputDirectory ("host-{0}-{1}.json" -f [DateTime]::UtcNow.Ticks, $PID)) `
    -Encoding utf8 -NoClobber
