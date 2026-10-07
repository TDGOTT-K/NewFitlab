param([ValidateSet('Seal', 'Check')][string]$Mode = 'Check')
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../../..')).Path
$receipt = Join-Path $root '.tools/T127-reference-seal.json'
$required = @('oracle/raw/ORACLE.json', 'oracle/raw/export.tar', 'oracle/raw/bin/NEngine.Core.dll',
  'oracle/patched/ORACLE.json', 'oracle/patched/bin/NEngine.Core.dll')
foreach ($path in $required) {
  if (!(Test-Path -LiteralPath (Join-Path $root $path) -PathType Leaf)) { throw "Missing reference: $path" }
}
$files = @(foreach ($kind in @('raw', 'patched')) {
  foreach ($file in Get-ChildItem -LiteralPath (Join-Path $root "oracle/$kind") -Recurse -File) {
    $relative = [IO.Path]::GetRelativePath($root, $file.FullName).Replace('\', '/')
    if ($relative -match '^oracle/(raw|patched)/src/.*(/bin/|/obj/)') { continue }
    [ordered]@{ path = $relative; bytes = $file.Length; sha256 = (Get-FileHash -LiteralPath $file.FullName).Hash }
  }
})
$files = @($files | Sort-Object { $_.path })
if ($Mode -eq 'Seal') {
  if (Test-Path -LiteralPath $receipt) { throw 'Reference already sealed; do not replace it after numeric tests.' }
  [ordered]@{ root = $root; sealedUtc = [DateTime]::UtcNow.ToString('o'); files = $files } |
    ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $receipt -Encoding utf8
  Write-Output "Sealed $($files.Count) reference files: $receipt"
} else {
  $original = Get-Content -LiteralPath $receipt -Raw | ConvertFrom-Json
  if ($original.root -cne $root) { throw 'Reference worktree changed.' }
  $expected = $original.files | ConvertTo-Json -Depth 5 -Compress
  $actual = $files | ConvertTo-Json -Depth 5 -Compress
  if ($expected -cne $actual) { throw 'Reference paths, bytes or SHA256 changed.' }
  Write-Output "Unchanged $($files.Count) reference files: $receipt"
}
