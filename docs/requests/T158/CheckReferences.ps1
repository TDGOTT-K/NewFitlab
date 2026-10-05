param([string]$Preflight = 'D:/AI/Workspaces/NewFitlab/.git/workboard-runs/T158-3/preflight/result.json')
$ErrorActionPreference = 'Stop'
$taskRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../../..')).Path
$pre = Get-Content -LiteralPath $Preflight -Raw | ConvertFrom-Json
if (!$pre.passed -or $pre.root -cne $taskRoot) { throw 'Preflight is not this successful task tree.' }
$expected = $pre.references.files.PSObject.Properties
if (@($expected).Count -ne 1081) { throw 'Expected the complete 1081 reference assets.' }
$actual = @(foreach ($kind in @('raw', 'patched')) {
    foreach ($file in Get-ChildItem -LiteralPath (Join-Path $taskRoot "oracle/$kind") -Recurse -File) {
        $relative = [IO.Path]::GetRelativePath($taskRoot, $file.FullName).Replace('\', '/')
        if ($relative -match '^oracle/(raw|patched)/src/.*(/bin/|/obj/)') { continue }
        $relative
    }
})
if (Compare-Object @($expected.Name | Sort-Object) @($actual | Sort-Object)) {
    throw 'Reference file set differs from preflight.'
}
foreach ($entry in $expected) {
    $hash = (Get-FileHash -LiteralPath (Join-Path $taskRoot $entry.Name)).Hash.ToLowerInvariant()
    if ($hash -cne $entry.Value) { throw "Reference changed: $($entry.Name)" }
}
Write-Output 'Unchanged 1081 reference paths and SHA256, compared with original epoch3 preflight.'
