param([switch]$Check)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$sealPath = Join-Path $root '.tools/T126-reference-seal.json'
$entries = [Collections.Generic.List[object]]::new()
foreach ($kind in @('raw', 'patched')) {
    $prefix = "oracle/$kind"
    $manifestPath = Join-Path $root "$prefix/ORACLE.json"
    $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    if ($manifest.commit -ne 'd45e7547f6daba2a9d94707ac30d85b2e60b59c8') { throw 'Commit changed' }
    if ($manifest.sdk -ne '10.0.401') { throw 'SDK changed' }
    $paths = @("$prefix/ORACLE.json")
    $paths += @($manifest.source_files.psobject.Properties | ForEach-Object { "$prefix/$($_.Name)" })
    $paths += @($manifest.outputs.psobject.Properties | ForEach-Object { "$prefix/$($_.Name)" })
    foreach ($path in $paths) {
        $file = Get-Item -LiteralPath (Join-Path $root $path)
        $entries.Add([ordered]@{ path = $path; bytes = $file.Length;
            sha256 = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant() })
    }
}
if ($entries.Count -ne 1081) { throw "Unexpected seal count $($entries.Count)" }
$actual = ConvertTo-Json -InputObject $entries.ToArray() -Depth 4
if ($Check) {
    $expected = Get-Content -LiteralPath $sealPath -Raw
    if ($actual.Trim() -cne $expected.Trim()) { throw 'Reference assets changed' }
    Write-Output '1081 source/manifest/output paths, sizes and SHA256 unchanged'
} else {
    if (Test-Path -LiteralPath $sealPath) { throw 'Existing seal must not be replaced' }
    [IO.File]::WriteAllText($sealPath, $actual + "`n", [Text.UTF8Encoding]::new($false))
    Write-Output "1081 source/manifest/output paths sealed: $sealPath"
}
