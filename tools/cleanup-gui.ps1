# The separately deployed GUI owner hook joins this pass, not another scheduler/process/allowance.
function Get-CleanupGuiBinding {
  $commit = 'fc1cea238d40ff879afba1a1d90d6540d85a1b45'
  return @{ Root="D:/AI/disk-audit/gui-artifact-retention/$commit"; Commit=$commit;
    ManifestHash='EF8FECBFE44D3966DAB0096B449D8E6533DAC9F19440B83D391AAD8F07D2AC45' }
}

function Read-CleanupGuiFile([string]$Root, [string]$Name, [string]$Hash, $Held) {
  Assert-CleanupBudget Entries
  $path = Assert-CleanupPath $Root (Join-Path $Root $Name)
  $item = Get-Item -LiteralPath $path -Force -ErrorAction Stop
  if ($item.Length -gt 64KB -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
    throw 'GUI deployed file is oversized or linked; component retained.'
  }
  $stream = [IO.File]::Open($path, 'Open', 'Read', 'Read')
  $Held.Add($stream)
  if ($stream.Length -gt 64KB) { throw 'GUI deployed file grew beyond the verified metadata bound.' }
  Register-CleanupReadBytes $stream.Length
  $bytes = [byte[]]::new($stream.Length)
  $stream.ReadExactly($bytes, 0, $bytes.Length)
  if ([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes)) -ne $Hash) {
    throw 'GUI stable deployment identity changed; component retained.'
  }
  return ,$bytes
}

function Invoke-CleanupGuiHook([string]$Path, [hashtable]$Options) {
  # One same-thread command boundary, also replaced by the write-free synthetic ledger test.
  & $Path @Options
}

function Invoke-CleanupGuiRetention {
  param([switch]$Apply, $Binding = (Get-CleanupGuiBinding))
  $budget = $script:CleanupBudget831
  Assert-CleanupBudget
  if (Test-CleanupSpaceTarget) { return @{ State='gui-target-reached' } }
  $held = [Collections.Generic.List[IDisposable]]::new()
  $invoked = $false
  try {
    $bytes = Read-CleanupGuiFile $Binding.Root 'deployment-manifest.json' $Binding.ManifestHash $held
    $manifest = [Text.Encoding]::UTF8.GetString($bytes) | ConvertFrom-Json
    if ($manifest.format -ne 'newfitlab-gui-retention-deployment-v1' -or
      $manifest.commit -ne $Binding.Commit -or $manifest.entry -ne 'Invoke-GuiArtifactRetention.ps1' -or
      $manifest.mutex -ne 'Global\AO-NewFitlab-ArtifactRetention-v1' -or $manifest.files.Count -ne 3) {
      throw 'GUI stable manifest binding changed; component retained.'
    }
    $allowed = @('Invoke-GuiArtifactRetention.ps1','Clear-AoArchivedScreenshots.ps1','Test-ArchivedScreenshots.ps1')
    if (@($manifest.files.path | Sort-Object -Unique).Count -ne 3) { throw 'Duplicate GUI manifest path.' }
    foreach ($file in $manifest.files) {
      if ($file.path -notin $allowed) { throw 'Unexpected GUI deployed path.' }
      $content = Read-CleanupGuiFile $Binding.Root $file.path $file.sha256 $held
      if ($content.Length -ne $file.bytes) { throw 'GUI deployed length changed.' }
    }
    $options = @{
      RemainingSeconds=[Math]::Max(0, [Math]::Floor($budget.Seconds - $budget.Clock.Elapsed.TotalSeconds))
      RemainingScanEntries=($budget.MaxEntries - $budget.Entries)
      RemainingReadBytes=($budget.MaxReadBytes - $budget.ReadBytes)
      RemainingDeleteFiles=($budget.MaxDeletes - $budget.Deletes)
      # The pinned GUI signature accepts at most4GiB, never a fresh allowance beyond our remaining8GiB.
      RemainingDeleteBytes=[Math]::Min(4GB, $budget.MaxBytes - $budget.RemovedBytes)
    }
    if (!$Apply) { $options.AuditOnly=$true }
    $invoked = $true
    # Same thread: the existing shared mutex is reentrant. No child process or lock bypass.
    $result = @(Invoke-CleanupGuiHook (Join-Path $Binding.Root $manifest.entry) $options)
    if ($result.Count -ne 1 -or $result[0].format -ne 'newfitlab-gui-retention-pass-v1') {
      throw 'GUI component did not return its bounded ledger.'
    }
    $result = $result[0]
    $limits = @{ scanEntries=$options.RemainingScanEntries; readBytes=$options.RemainingReadBytes;
      deletedFiles=$options.RemainingDeleteFiles; deletedBytes=$options.RemainingDeleteBytes }
    foreach ($key in $limits.Keys) {
      if ($null -eq $result.$key -or $result.$key -notmatch '^\d+$' -or $result.$key -gt $limits[$key]) {
        throw "GUI component returned invalid $key accounting."
      }
    }
    $budget.Entries += $result.scanEntries
    $budget.ReadBytes += $result.readBytes
    $budget.Deletes += $result.deletedFiles
    $budget.DeletedEntries += $result.deletedFiles
    $budget.RemovedBytes += $result.deletedBytes
    # A stopped destructive operation may have one failed attempt, never silently reusable capacity.
    if ($result.status -eq 'stopped' -and $budget.Deletes -lt $budget.MaxDeletes) { $budget.Deletes++ }
    if ($result.status -eq 'stopped') { $budget.Reason='GUI component stopped; retain remaining pass work.' }
    return @{ State='gui-summary'; Path=(Join-Path $Binding.Root $manifest.entry); Result=$result;
      SharedEntries=$budget.Entries; SharedReadBytes=$budget.ReadBytes; SharedDeletes=$budget.Deletes;
      SharedRemovedBytes=$budget.RemovedBytes }
  } catch {
    if ($invoked) { $budget.Reason='GUI accounting unavailable; stop this pass without another component.' }
    throw
  } finally { foreach ($stream in $held) { $stream.Dispose() } }
}
