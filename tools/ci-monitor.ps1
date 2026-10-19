[CmdletBinding(DefaultParameterSetName='Legacy')]
param(
  [Parameter(Mandatory)][string]$OutputDirectory,
  [Parameter(Mandatory, ParameterSetName='Legacy')][int]$ParentProcessId,
  [Parameter(Mandatory, ParameterSetName='Owned')][Diagnostics.Process]$WorkloadProcess,
  [Parameter(Mandatory, ParameterSetName='Prepared')][Diagnostics.ProcessStartInfo]$WorkloadStartInfo,
  [Parameter(Mandatory, ParameterSetName='Prepared')][object[]]$PriorResourceSamples,
  [Parameter(ParameterSetName='Prepared')][System.Collections.IDictionary]$AdmissionBasis,
  [Parameter(ParameterSetName='Prepared')][scriptblock]$ConfirmAdmission,
  [Parameter(Mandatory, ParameterSetName='Prepared')]
  [Parameter(Mandatory, ParameterSetName='Owned')][ValidateRange(1, 86400)][int]$TimeoutSeconds,
  [Parameter(ParameterSetName='Prepared')]
  [Parameter(ParameterSetName='Owned')][ValidateRange(1, 86400)][int]$ObserverTimeoutSeconds = 10,
  [Parameter(ParameterSetName='Prepared')]
  [Parameter(ParameterSetName='Owned')][ValidateRange(1, 86400)][int]$SampleIntervalSeconds = 5,
  [Parameter(ParameterSetName='Prepared')]
  [Parameter(ParameterSetName='Owned')][string]$ObserverScript = "$PSScriptRoot/ci-diagnostics.ps1",
  [Parameter(ParameterSetName='Prepared')]
  [Parameter(ParameterSetName='Owned')][string[]]$ObserverArgumentList = @(),
  [Parameter(ParameterSetName='Prepared')]
  [Parameter(ParameterSetName='Owned')][Diagnostics.Stopwatch]$OverallClock,
  [Parameter(ParameterSetName='Prepared')]
  [Parameter(ParameterSetName='Owned')][ValidateRange(1, 1500)][int]$OverallTimeoutSeconds = 1500,
  [Parameter(ParameterSetName='Owned')][object]$InitialResourceSample
)

if ($PSCmdlet.ParameterSetName -eq 'Prepared') {
  $ErrorActionPreference = 'Stop'
  $workload = [Diagnostics.Process]::new()
  $collector = [Diagnostics.Process]::new()
  $streams = @()
  $started = $false
  $collectorStarted = $false
  $record = [ordered]@{
    reason = 'setup_error'; failure = $null; failure_id = $null; failure_type = $null
    native_exit = $null; start_utc = $null; end_utc = $null; workload_identity = $null
    collector_identity = $null; collector_native_exit = $null; collector_completed_utc = $null
    final_sample_path = $null; captured_utc = $null; confirmation = $null; freshness_check_utc = $null
    age_at_check_ms = $null; start_return_utc = $null; supervision = $null; root_cpu_end_ms = $null
    age_at_process_creation_ms = $null
    c_protected_shared_drop_bytes = $null; cleanup = @()
    admission_basis = $AdmissionBasis
    limitations = 'Sequential shared observations; unknown own demand/peaks. Known handles only, not full drain.'
  }
  try {
    if ($PriorResourceSamples.Count -ne 2) { throw 'Prepared launch requires exactly two prior observations.' }
    $dimensions = @('physical_commit', 'paging', 'cpu', 'disk_storage', 'own_demand')
    $directory = New-Item -ItemType Directory -Path $OutputDirectory -ErrorAction Stop
    $sampleDirectory = Join-Path $directory.FullName 'final-admission'
    $workload.StartInfo = $WorkloadStartInfo
    $info = [Diagnostics.ProcessStartInfo]::new()
    $info.FileName = [Environment]::ProcessPath
    $info.UseShellExecute = $false; $info.CreateNoWindow = $true
    $info.RedirectStandardOutput = $true; $info.RedirectStandardError = $true
    foreach ($argument in @('-NoProfile', '-NonInteractive', '-File', $ObserverScript,
        '-OutputDirectory', $sampleDirectory, '-SkipProcessInventory') + $ObserverArgumentList) {
      $info.ArgumentList.Add($argument)
    }
    $collector.StartInfo = $info
    $owned = @{
      OutputDirectory = Join-Path $OutputDirectory 'observation'; WorkloadProcess = $workload
      TimeoutSeconds = $TimeoutSeconds; ObserverTimeoutSeconds = $ObserverTimeoutSeconds
      SampleIntervalSeconds = $SampleIntervalSeconds; ObserverScript = $ObserverScript
      ObserverArgumentList = $ObserverArgumentList; InitialResourceSample = $PriorResourceSamples[0]
      OverallClock = $OverallClock; OverallTimeoutSeconds = $OverallTimeoutSeconds
    }
    foreach ($name in @('workload.stdout', 'workload.stderr', 'collector.stdout', 'collector.stderr')) {
      $streams += @{ file = [IO.File]::Open((Join-Path $OutputDirectory "$name.log"),
          'CreateNew', 'Write', 'Read'); task = $null }
    }
    $record.reason = 'final_sample_error'
    if ($OverallClock -and $OverallClock.Elapsed.TotalSeconds -ge $OverallTimeoutSeconds) {
      $record.reason = 'overall_timeout'; throw 'Overall deadline expired before final observation.'
    }
    $collectorStarted = $collector.Start()
    $null = $collector.Handle
    $record.collector_identity = @{
      pid = $collector.Id; creation_utc = $collector.StartTime.ToUniversalTime().ToString('o')
    }
    $streams[2].task = $collector.StandardOutput.BaseStream.CopyToAsync($streams[2].file)
    $streams[3].task = $collector.StandardError.BaseStream.CopyToAsync($streams[3].file)
    $waitMs = $ObserverTimeoutSeconds * 1000
    if ($OverallClock) {
      $waitMs = [int][Math]::Max(0, [Math]::Min($waitMs,
        ($OverallTimeoutSeconds - $OverallClock.Elapsed.TotalSeconds) * 1000))
    }
    if (!$collector.WaitForExit($waitMs)) { throw 'Final observer timeout or overall deadline.' }
    $record.collector_completed_utc = [DateTime]::UtcNow.ToString('o')
    $record.collector_native_exit = $collector.ExitCode
    if ($collector.ExitCode -ne 0) { throw 'Final observer native failure.' }
    $files = @(Get-ChildItem -LiteralPath $sampleDirectory -Filter 'host-*.json')
    if ($files.Count -ne 1) { throw 'Final observer must produce exactly one resource record.' }
    $record.final_sample_path = $files[0].FullName
    $sample = Get-Content -LiteralPath $files[0].FullName -Raw | ConvertFrom-Json
    $record.captured_utc = $sample.captured_utc
    foreach ($field in @('captured_utc', 'cpu_load_percent', 'available_memory_bytes',
        'committed_memory_bytes', 'commit_limit_bytes', 'commit_margin_bytes',
        'pages_input_per_sec', 'pages_output_per_sec')) {
      if ($null -eq $sample.$field) { throw "Required final field unavailable: $field" }
    }
    if ($sample.collection_errors.Count) { throw 'Final observer reported errors; preserve raw record.' }
    foreach ($drive in @('C:', 'D:')) {
      if ($null -eq $sample.drive_availability.$drive.free_space_bytes -or
          $sample.drive_availability.$drive.io_unavailable_reason) { throw "$drive unavailable." }
      $io = @($sample.resource_samples.disk_io.instances | Where-Object Name -eq $drive)
      if ($io.Count -ne 1) { throw "$drive disk-I/O instance unavailable." }
      foreach ($field in @('PercentDiskTime', 'PercentIdleTime', 'CurrentDiskQueueLength',
          'AvgDiskQueueLength', 'DiskBytesPersec', 'DiskReadBytesPersec', 'DiskWriteBytesPersec',
          'DiskReadsPersec', 'DiskWritesPersec', 'DiskTransfersPersec')) {
        if ($null -eq $io[0].$field -or $io[0].unavailable_fields.$field) { throw "$drive $field unavailable." }
      }
    }
    if (!$sample.pagefiles_bytes -or @($sample.pagefiles_bytes | Where-Object {
        $null -eq $_.allocated_bytes -or $null -eq $_.used_bytes }).Count) { throw 'Paging fields unavailable.' }
    $first = $PriorResourceSamples[0]
    $firstPage = @($first.pagefiles_bytes | Where-Object name -eq 'C:\pagefile.sys')
    $currentPage = @($sample.pagefiles_bytes | Where-Object name -eq 'C:\pagefile.sys')
    if ($null -eq $first.drive_availability.'C:'.free_space_bytes -or $firstPage.Count -ne 1 -or
        $currentPage.Count -ne 1 -or $null -eq $firstPage[0].allocated_bytes) { throw 'C baseline unavailable.' }
    $growth = [Math]::Max(0, [long]$currentPage[0].allocated_bytes - [long]$firstPage[0].allocated_bytes)
    $record.c_protected_shared_drop_bytes = [long]$first.drive_availability.'C:'.free_space_bytes -
      [long]$sample.drive_availability.'C:'.free_space_bytes - $growth
    if ($record.c_protected_shared_drop_bytes -gt 104857600) { throw 'C protection stop.' }
    if ($ConfirmAdmission) {
      $record.reason = 'basis_unconfirmed'
      # Optional caller policy, not a capacity proof; no probes/waits after final capture.
      $record.confirmation = & $ConfirmAdmission $PriorResourceSamples $sample $AdmissionBasis
      foreach ($dimension in $dimensions) {
        $decision = $record.confirmation[$dimension]
        if ($decision.confirmed -isnot [bool] -or !$decision.confirmed -or !$decision.reason) {
          throw "Admission basis not confirmed: $dimension"
        }
      }
    }
    $record.reason = 'stale'
    $checkInstant = [DateTimeOffset]::UtcNow
    $capturedInstant = [DateTimeOffset]$sample.captured_utc
    $record.freshness_check_utc = $checkInstant.ToString('o')
    $record.age_at_check_ms = ($checkInstant - $capturedInstant).TotalMilliseconds
    if ($record.age_at_check_ms -lt 0 -or $record.age_at_check_ms -gt 30000) { throw 'Final sample stale/future.' }
    if ($OverallClock -and $OverallClock.Elapsed.TotalSeconds -ge $OverallTimeoutSeconds) {
      $record.reason = 'overall_timeout'; throw 'Overall deadline expired before workload start.'
    }
    $record.reason = 'launch_error'
    $started = $workload.Start()
    $record.start_return_utc = [DateTime]::UtcNow.ToString('o')
    $null = $workload.Handle
    $record.start_utc = $workload.StartTime.ToUniversalTime().ToString('o')
    $record.workload_identity = @{ pid = $workload.Id; creation_utc = $record.start_utc }
    $record.age_at_process_creation_ms =
      ([DateTimeOffset]$workload.StartTime.ToUniversalTime() - $capturedInstant).TotalMilliseconds
    if ($record.age_at_process_creation_ms -gt 30000) { throw 'Process creation exceeded final freshness.' }
    $streams[0].task = $workload.StandardOutput.BaseStream.CopyToAsync($streams[0].file)
    $streams[1].task = $workload.StandardError.BaseStream.CopyToAsync($streams[1].file)
    $record.supervision = & $PSCommandPath @owned
    $record.reason = $record.supervision.reason
    $record.native_exit = $record.supervision.native_exit
    if ($workload.HasExited) { $record.root_cpu_end_ms = $workload.TotalProcessorTime.TotalMilliseconds }
  } catch {
    $record.failure = $_.Exception.Message
    $record.failure_id = $_.FullyQualifiedErrorId
    $record.failure_type = $_.Exception.GetType().FullName
  }
  finally {
    foreach ($entry in @(@{ process = $collector; started = $collectorStarted },
        @{ process = $workload; started = $started })) {
      if ($entry.started) {
        try {
          if (!$entry.process.HasExited) { $entry.process.Kill() }
          $record.cleanup += @{ pid = $entry.process.Id; exited = $entry.process.WaitForExit(1000) }
        } catch { $record.cleanup += @{ exited = $null; error = $_.Exception.Message } }
      }
    }
    foreach ($stream in $streams) {
      try { if ($stream.task -and !$stream.task.Wait(250)) { throw 'Log copy incomplete at bounded close.' } }
      catch { $record.cleanup += @{ log_error = $_.Exception.Message } }
      finally { $stream.file.Dispose() }
    }
    if ($started) {
      $record.end_utc = [DateTime]::UtcNow.ToString('o')
      if ($workload.HasExited) { $record.native_exit = $workload.ExitCode }
    }
    $collector.Dispose(); $workload.Dispose()
  }
  $record
  return
}

if ($PSCmdlet.ParameterSetName -eq 'Owned') {
  $ErrorActionPreference = 'Stop'
  $clock = [Diagnostics.Stopwatch]::StartNew()
  $samples = [Collections.Generic.List[object]]::new()
  $cleanup = [Collections.Generic.List[object]]::new()
  $observer = $null
  $activeSample = $null
  $reason = $null
  $failure = $null
  $failureId = $null
  $failureType = $null
  $nextSample = 0.0
  $nativeExit = $null
  $workloadIdentity = [ordered]@{ pid = $null; creation_utc = $null }
  $ageAtAttach = $null
  $workloadExited = $null

  function Stop-OwnedHandle([Diagnostics.Process]$Process) {
    $errorText = $null
    try {
      if (!$Process.HasExited) { $Process.Kill() }
      $absent = $Process.WaitForExit(1000)
    } catch {
      $absent = $false
      $errorText = $_.Exception.Message
    }
    $cleanup.Add([ordered]@{
      pid = $Process.Id; owned_handle_exited = $absent; unavailable_reason = $errorText
    })
  }

  function Close-Observer($UnavailableReason) {
    $activeSample.interrupted = !$observer.HasExited
    if ($activeSample.interrupted) { Stop-OwnedHandle $observer }
    $activeSample.native_exit = if ($observer.HasExited) { $observer.ExitCode } else { $null }
    $activeSample.unavailable_reason = if ($activeSample.interrupted) { $UnavailableReason } else { $null }
    foreach ($stream in $streams) {
      try {
        if (!$stream.task.Wait(250)) { $activeSample.log_error = 'Log copy incomplete at bounded close.' }
      } catch { $activeSample.log_error = $_.Exception.Message }
      finally { $stream.file.Dispose() }
    }
    $activeSample.elapsed_ms = ($clock.Elapsed.TotalSeconds - $observerStarted) * 1000
    $samples.Add($activeSample)
    $observer.Dispose()
  }

  try {
    # The caller already started the workload: setup failures must also enter owned-handle cleanup.
    $null = $WorkloadProcess.Handle
    $workloadIdentity.pid = $WorkloadProcess.Id
    $workloadIdentity.creation_utc = $WorkloadProcess.StartTime.ToUniversalTime().ToString('O')
    $ageAtAttach = ([DateTime]::UtcNow - $WorkloadProcess.StartTime.ToUniversalTime()).TotalSeconds
    $executionBudget = $TimeoutSeconds - $ageAtAttach
    $directory = New-Item -ItemType Directory -Force -Path $OutputDirectory
    if (!$directory.PSIsContainer) { throw 'OutputDirectory resolves to an existing non-directory.' }
    while ($true) {
      # This thread performs no CIM/process enumeration and never waits for the collector to complete.
      # Consume natural observer results before root success; a stopped in-flight observer stays unknown.
      $rootExited = $WorkloadProcess.HasExited
      if ($observer) {
        if ($observer.HasExited -or $rootExited) {
          Close-Observer 'Interrupted by workload_completed; resource values unknown.'
          $observer = $null
          if ($activeSample.interrupted) { $reason = 'workload_completed'; break }
          if ($activeSample.native_exit -ne 0) {
            $activeSample.unavailable_reason = 'Observer native failure; no resource sample accepted.'
            $reason = 'observer_failed'; break
          }
          $files = @(Get-ChildItem -LiteralPath $sampleDirectory -Filter 'host-*.json')
          if ($files.Count -ne 1) {
            $activeSample.unavailable_reason = 'Observer did not produce exactly one resource record.'
            $reason = 'sample_unavailable'; break
          }
          $sample = Get-Content -LiteralPath $files[0].FullName -Raw | ConvertFrom-Json
          $activeSample.raw_path = $files[0].FullName
          if ($sample.collection_errors.Count -gt 0) {
            $activeSample.unavailable_reason = 'Collector reported errors; retain raw null/reason fields.'
            $reason = 'sample_unavailable'; break
          }
          $missing = @(@('cpu_load_percent', 'available_memory_bytes', 'committed_memory_bytes',
            'commit_limit_bytes', 'commit_margin_bytes', 'pages_input_per_sec', 'pages_output_per_sec') |
            Where-Object { $null -eq $sample.$_ })
          foreach ($drive in @('C:', 'D:')) {
            if ($null -eq $sample.drive_availability.$drive.free_space_bytes -or
                $sample.drive_availability.$drive.io_unavailable_reason) { $missing += $drive }
            $io = @($sample.resource_samples.disk_io.instances | Where-Object Name -eq $drive)
            if ($io.Count -ne 1) { $missing += "${drive} disk-I/O instance"; continue }
            foreach ($field in @('PercentDiskTime', 'PercentIdleTime', 'CurrentDiskQueueLength',
                'AvgDiskQueueLength', 'DiskBytesPersec', 'DiskReadBytesPersec', 'DiskWriteBytesPersec',
                'DiskReadsPersec', 'DiskWritesPersec', 'DiskTransfersPersec')) {
              if ($null -eq $io[0].$field -or $io[0].unavailable_fields.$field) {
                $missing += "${drive} $field"
              }
            }
          }
          if ($missing.Count -gt 0 -or !$sample.pagefiles_bytes -or
              @($sample.pagefiles_bytes | Where-Object {
                $null -eq $_.allocated_bytes -or $null -eq $_.used_bytes
              }).Count -gt 0) {
            $activeSample.unavailable_reason = 'Required resource fields unavailable; retain raw null/reasons: ' +
              ($missing -join ', ')
            $reason = 'sample_unavailable'; break
          }
          if ($InitialResourceSample) {
            $firstC = $InitialResourceSample.drive_availability.'C:'.free_space_bytes
            $currentC = $sample.drive_availability.'C:'.free_space_bytes
            $firstPage = @($InitialResourceSample.pagefiles_bytes | Where-Object name -eq 'C:\pagefile.sys')
            $currentPage = @($sample.pagefiles_bytes | Where-Object name -eq 'C:\pagefile.sys')
            if ($null -eq $firstC -or $null -eq $currentC -or $firstPage.Count -ne 1 -or
                $currentPage.Count -ne 1 -or $null -eq $firstPage[0].allocated_bytes -or
                $null -eq $currentPage[0].allocated_bytes) {
              $activeSample.unavailable_reason = 'C protection allocation/location inputs unavailable.'
              $reason = 'sample_unavailable'; break
            }
            $growth = [Math]::Max(0, [long]$currentPage[0].allocated_bytes - [long]$firstPage[0].allocated_bytes)
            $drop = [long]$firstC - [long]$currentC - $growth
            $activeSample.c_protected_shared_drop_bytes = $drop
            if ($drop -gt 104857600) { $reason = 'c_protection_stop'; break }
          }
          $activeSample.resource = $sample
          $nextSample = $clock.Elapsed.TotalSeconds + $SampleIntervalSeconds
        }
      }
      if ($rootExited) { $reason = 'workload_completed'; break }
      if ($OverallClock -and $OverallClock.Elapsed.TotalSeconds -ge $OverallTimeoutSeconds) {
        $reason = 'overall_timeout'; break
      }
      if ($clock.Elapsed.TotalSeconds -ge $executionBudget) { $reason = 'workload_timeout'; break }
      if ($observer -and $clock.Elapsed.TotalSeconds - $observerStarted -ge $ObserverTimeoutSeconds) {
        Close-Observer 'Observer timeout; resource values unknown.'
        $observer = $null; $reason = 'observer_timeout'; break
      }
      if (!$observer -and $clock.Elapsed.TotalSeconds -ge $nextSample) {
        $sampleDirectory = Join-Path $OutputDirectory ('sample-{0}' -f ($samples.Count + 1))
        $info = [Diagnostics.ProcessStartInfo]::new()
        $info.FileName = [Environment]::ProcessPath
        $info.UseShellExecute = $false
        $info.CreateNoWindow = $true
        $info.RedirectStandardOutput = $true
        $info.RedirectStandardError = $true
        foreach ($argument in @('-NoProfile', '-NonInteractive', '-File', $ObserverScript,
            '-OutputDirectory', $sampleDirectory, '-SkipProcessInventory') + $ObserverArgumentList) {
          $info.ArgumentList.Add($argument)
        }
        $observer = [Diagnostics.Process]::new()
        $observer.StartInfo = $info
        try { $null = $observer.Start() }
        catch {
          $observer.Dispose()
          $observer = $null
          $samples.Add([ordered]@{
            pid = $null; creation_utc = $null; native_exit = $null; resource = $null
            unavailable_reason = "Observer startup failed: $($_.Exception.Message)"
          })
          throw
        }
        $observerStarted = $clock.Elapsed.TotalSeconds
        $activeSample = [ordered]@{
          pid = $observer.Id; creation_utc = $observer.StartTime.ToUniversalTime().ToString('O')
          native_exit = $null; elapsed_ms = $null; resource = $null; raw_path = $null
          unavailable_reason = $null; log_error = $null; c_protected_shared_drop_bytes = $null
        }
        $streams = @()
        foreach ($channel in @('stdout', 'stderr')) {
          $path = Join-Path $OutputDirectory ('observer-{0}.{1}.log' -f ($samples.Count + 1), $channel)
          $file = [IO.File]::Open($path, 'CreateNew', 'Write', 'Read')
          $reader = if ($channel -eq 'stdout') { $observer.StandardOutput } else { $observer.StandardError }
          $streams += @{ file = $file; task = $reader.BaseStream.CopyToAsync($file) }
        }
      }
      $wait = [Math]::Min(50, [Math]::Max(1, ($executionBudget - $clock.Elapsed.TotalSeconds) * 1000))
      $null = $WorkloadProcess.WaitForExit([int]$wait)
    }
  } catch {
    $reason = 'supervision_error'
    $failure = $_.Exception.Message
    $failureId = $_.FullyQualifiedErrorId
    $failureType = $_.Exception.GetType().FullName
  } finally {
    # No descendant query on the stop path. Only these two established owned handles are stopped.
    try {
      if (!$WorkloadProcess.HasExited) { Stop-OwnedHandle $WorkloadProcess }
      $workloadExited = $WorkloadProcess.HasExited
      if ($workloadExited) { $nativeExit = $WorkloadProcess.ExitCode }
    } catch {
      $cleanup.Add([ordered]@{
        pid = $workloadIdentity.pid; owned_handle_exited = $null; unavailable_reason = $_.Exception.Message
      })
    }
    if ($observer) { Close-Observer "Interrupted by ${reason}; resource values unknown." }
    $clock.Stop()
  }
  [ordered]@{
    reason = $reason; failure = $failure; native_exit = $nativeExit
    failure_id = $failureId; failure_type = $failureType
    workload_identity = $workloadIdentity; workload_exited = $workloadExited
    workload_age_at_attach_ms = if ($null -eq $ageAtAttach) { $null } else { $ageAtAttach * 1000 }
    elapsed_ms = $clock.Elapsed.TotalMilliseconds; samples = $samples.ToArray(); cleanup = $cleanup.ToArray()
    limitations = 'Operational timing, not an OS hard-real-time guarantee. Known owned handles only; ' +
      'descendants are not enumerated or stopped and full drain is not established. Resource observations ' +
      'are sequential/non-atomic; shared C drop is not own writes, and negative drop grants no credit.'
  }
  return
}

$ErrorActionPreference='Continue'
$stopFile=Join-Path $OutputDirectory "monitor-$ParentProcessId.stop"
while (!(Test-Path -LiteralPath $stopFile) -and (Get-Process -Id $ParentProcessId -ErrorAction SilentlyContinue)) {
  & "$PSScriptRoot/ci-diagnostics.ps1" -OutputDirectory $OutputDirectory
  Start-Sleep -Seconds 5
}
