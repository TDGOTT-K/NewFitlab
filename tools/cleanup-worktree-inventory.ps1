# Read-only inventory; pruning requires explicit provider closure and fresh AO exclusions separately.
. (Join-Path $PSScriptRoot 'cleanup-paths.ps1')
function Get-CleanupWorktreeInventory([string]$Root) {
  $null = Assert-CleanupPath $Root (Join-Path $Root '_cleanup_root_check')
  foreach ($workspace in Get-ChildItem -LiteralPath $Root -Directory -Force -ErrorAction Stop) {
    $fullPath = Assert-CleanupPath $Root $workspace.FullName
    $pending = [Collections.Generic.Stack[IO.FileSystemInfo]]::new()
    $pending.Push($workspace)
    [long]$bytes = 0
    $links = [Collections.Generic.List[string]]::new()
    $outputs = [Collections.Generic.List[string]]::new()
    while ($pending.Count) {
      $entry = $pending.Pop()
      $entry.Refresh()
      if ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) {
        $links.Add($entry.FullName)
        continue
      }
      if ($entry -is [IO.DirectoryInfo]) {
        $relative = [IO.Path]::GetRelativePath($fullPath, $entry.FullName).Replace('\', '/')
        # Only Engine project outputs, never nested frozen/native capture builds or shared caches.
        $projectOutput = $relative -match '^(src|tests|tools)/[^/]+/(bin|obj)$' -and
          @($entry.Parent.EnumerateFiles('*.csproj')).Count -gt 0
        if ($projectOutput -or $relative -in @('artifacts/tests', 'TestResults', 'test-results')) {
          $outputs.Add($entry.FullName)
        }
        foreach ($child in $entry.EnumerateFileSystemInfos()) { $pending.Push($child) }
      } else { $bytes += $entry.Length }
    }
    [pscustomobject]@{ Path=$fullPath; Bytes=$bytes; Links=@($links); BuildOutputs=@($outputs) }
  }
}
