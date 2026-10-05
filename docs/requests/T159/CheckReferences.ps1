param([Parameter(Mandatory)][string]$Receipt)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../../..')).Path
$preflight = Join-Path $root '../../.git/workboard-runs/T159-1/preflight/result.json'
$preflight = (Resolve-Path -LiteralPath $preflight).Path
$original = Get-Content -LiteralPath $preflight -Raw | ConvertFrom-Json
if (!$original.passed) { throw 'Original launch preflight was not passed.' }
$expected = $original.references.files
$actual = [ordered]@{}
foreach ($kind in @('raw', 'patched')) {
  foreach ($file in Get-ChildItem -LiteralPath (Join-Path $root "oracle/$kind") -Recurse -File) {
    $relative = [IO.Path]::GetRelativePath($root, $file.FullName).Replace('\', '/')
    if ($relative -match '^oracle/(raw|patched)/src/.*(/bin/|/obj/)') { continue }
    $actual[$relative] = (Get-FileHash -LiteralPath $file.FullName).Hash.ToLowerInvariant()
  }
}
$expectedPaths = @($expected.PSObject.Properties.Name | Sort-Object -CaseSensitive)
$actualPaths = @($actual.Keys | Sort-Object -CaseSensitive)
if ($actual.Count -ne 1081 -or $expectedPaths.Count -ne 1081) { throw 'Expected exactly 1081 assets.' }
if (($expectedPaths -join "`n") -cne ($actualPaths -join "`n")) { throw 'Asset path set changed.' }
foreach ($path in $expectedPaths) {
  if ($expected.$path -cne $actual[$path]) { throw "Asset SHA changed: $path" }
}
$target = [IO.Path]::GetFullPath((Join-Path $root $Receipt))
$allowed = [IO.Path]::GetFullPath((Join-Path $root '.tools/T159-reference-checks/'))
if (!$target.StartsWith($allowed, [StringComparison]::OrdinalIgnoreCase)) { throw 'Receipt outside task tools.' }
if (Test-Path -LiteralPath $target) { throw 'Receipt exists; refusing overwrite.' }
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target)) | Out-Null
$value = [ordered]@{ Preflight = $preflight; PreflightSha256 = (Get-FileHash $preflight).Hash;
  CheckedUtc = [DateTime]::UtcNow.ToString('o'); Count = 1081; Files = $actual; Passed = $true }
[IO.File]::WriteAllText($target, ($value | ConvertTo-Json -Depth 5))
Write-Output "Original preflight and current 1081 complete assets match: $target"
