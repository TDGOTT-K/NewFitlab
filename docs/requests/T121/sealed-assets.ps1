# T121 presealed source/output identity witness; Compare never rewrites the baseline.
param([ValidateSet('Record', 'Compare')][string]$Action = 'Compare')
$ErrorActionPreference = 'Stop'
$taskRoot = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$receipt = Join-Path $taskRoot '.tools/T121-sealed-assets.json'
$assets = @(Get-ChildItem (Join-Path $taskRoot 'oracle/raw'), (Join-Path $taskRoot 'oracle/patched') -Recurse -File |
    Where-Object { $_.FullName -notmatch '[\\/](obj|bin)[\\/]' -or
        $_.FullName -match '[\\/]oracle[\\/](raw|patched)[\\/]bin[\\/]' } |
    Sort-Object FullName | ForEach-Object {
        [pscustomobject]@{
            path = $_.FullName.Substring($taskRoot.Length + 1).Replace('\', '/')
            bytes = $_.Length
            sha256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        }
    })
foreach ($track in @('raw', 'patched')) {
    foreach ($leaf in @('ORACLE.json', 'bin/NEngine.Core.dll', 'bin/NEngine.Core.deps.json', 'bin/NEngine.Core.pdb')) {
        if (!(Test-Path -LiteralPath (Join-Path $taskRoot "oracle/$track/$leaf"))) {
            throw "Missing presealed $track/$leaf"
        }
    }
}
if ($Action -eq 'Record') {
    if (Test-Path -LiteralPath $receipt) { throw 'Baseline already exists; do not overwrite after numeric checks.' }
    $assets | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $receipt -Encoding utf8
} else {
    $prior = @(Get-Content -LiteralPath $receipt -Raw | ConvertFrom-Json)
    if ($prior.Count -ne $assets.Count) { throw 'Presealed asset file set changed.' }
    for ($i = 0; $i -lt $assets.Count; $i++) {
        foreach ($field in @('path', 'bytes', 'sha256')) {
            if ($prior[$i].$field -cne $assets[$i].$field) {
                throw "Presealed asset changed: $($assets[$i].path) / $field"
            }
        }
    }
}
"T121 presealed assets $Action passed: $($assets.Count) exact source/manifest/output files."
