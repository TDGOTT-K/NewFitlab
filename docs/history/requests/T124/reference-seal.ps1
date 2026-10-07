param([ValidateSet('seal','check')][string]$Action='check')
$ErrorActionPreference='Stop'
$taskRoot=(Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$sealPath=Join-Path $taskRoot '.tools/T124-reference-seal.json'
$records=@()
foreach ($variant in @('raw','patched')) {
  $referenceRoot=Join-Path $taskRoot "oracle/$variant"
  $manifest=Join-Path $referenceRoot 'ORACLE.json'
  if (!(Test-Path -LiteralPath $manifest -PathType Leaf)) { throw "Missing $manifest" }
  $referenceFiles=@(Get-Item -LiteralPath $manifest)
  $archive=Join-Path $referenceRoot 'export.tar'
  if (Test-Path -LiteralPath $archive -PathType Leaf) { $referenceFiles+=Get-Item -LiteralPath $archive }
  foreach ($scope in @('src','bin')) {
    $scopeRoot=Join-Path $referenceRoot $scope
    if (!(Test-Path -LiteralPath $scopeRoot -PathType Container)) { throw "Missing $scopeRoot" }
    $scoped=@(Get-ChildItem -LiteralPath $scopeRoot -Recurse -File | Where-Object {
      $relative=[IO.Path]::GetRelativePath($scopeRoot, $_.FullName)
      $scope -eq 'bin' -or !($relative.Split([IO.Path]::DirectorySeparatorChar) -match '^(bin|obj)$')
    })
    if ($scoped.Count -eq 0) { throw "Empty reference scope $scopeRoot" }
    $referenceFiles+=$scoped
  }
  foreach ($file in $referenceFiles | Sort-Object FullName) {
    $records+=@{
      path=[IO.Path]::GetRelativePath($taskRoot, $file.FullName).Replace('\','/')
      bytes=$file.Length
      sha256=(Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    }
  }
}
if ($Action -eq 'seal') {
  if (Test-Path -LiteralPath $sealPath) { throw 'Seal already exists; do not rebuild numerical references' }
  $seal=@{created_utc=[DateTime]::UtcNow.ToString('o'); records=$records}
  $seal | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $sealPath -Encoding utf8
} else {
  $prior=Get-Content -LiteralPath $sealPath -Raw | ConvertFrom-Json -AsHashtable
  if ($prior.records.Count -ne $records.Count) { throw 'Reference file set changed' }
  for ($index=0; $index -lt $records.Count; $index++) {
    foreach ($key in @('path','bytes','sha256')) {
      if ($prior.records[$index][$key] -cne $records[$index][$key]) {
        throw "Reference changed: $($records[$index].path) ($key)"
      }
    }
  }
}
@{action=$Action; files=$records.Count; seal=$sealPath; unchanged=$true} | ConvertTo-Json
