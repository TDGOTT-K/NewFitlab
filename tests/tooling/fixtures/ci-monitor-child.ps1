param(
  [ValidateSet('Workload', 'Sample', 'Stall', 'Unavailable')][string]$Mode,
  [string]$OutputDirectory,
  [switch]$SkipProcessInventory,
  [int]$DelaySeconds = 0,
  [int]$NativeExit = 0
)

if ($Mode -eq 'Workload') { Start-Sleep -Seconds $DelaySeconds; exit $NativeExit }
if ($Mode -eq 'Stall') { Start-Sleep -Seconds 20; exit 0 }
# Synthetic payload only. Never collect CIM, foreign identities or real resource values.
New-Item -ItemType Directory -Path $OutputDirectory | Out-Null
[ordered]@{
  cpu_load_percent = 1; available_memory_bytes = 1024; committed_memory_bytes = 2048
  commit_limit_bytes = 4096; commit_margin_bytes = 2048; pages_input_per_sec = 0; pages_output_per_sec = 0
  pagefiles_bytes = @(@{ name = 'C:\pagefile.sys'; allocated_bytes = 1024; used_bytes = 512 })
  drive_availability = @{
    'C:' = @{ free_space_bytes = 1000000000; io_unavailable_reason = $null }
    'D:' = @{ free_space_bytes = 1000000000; io_unavailable_reason = $null }
  }
  collection_errors = @()
  synthetic = $true
  unavailable_reason = if ($Mode -eq 'Unavailable') { 'Synthetic field unavailable.' } else { $null }
} | ForEach-Object {
  if ($Mode -eq 'Unavailable') { $_.available_memory_bytes = $null }
  $_ | ConvertTo-Json -Depth 5
} | Out-File -LiteralPath (Join-Path $OutputDirectory 'host-synthetic.json') -Encoding utf8 -NoClobber
