# Patch only a separate frozen export; the raw oracle and old repository stay read-only.
param(
  [ValidateSet('inventory', 'apply', 'check', 'seal')][string]$Action = 'apply',
  [string]$Raw,
  [string]$Destination,
  [string]$Dotnet,
  [switch]$RequireOutputs
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
if (!$Raw) { $Raw = Join-Path $root 'oracle/raw' }
if (!$Destination) { $Destination = Join-Path $root 'oracle/patched' }
if (!$Dotnet) {
  $Dotnet = Join-Path $root '.tools/dotnet/dotnet.exe'
  if (!(Test-Path -LiteralPath $Dotnet)) {
    $legacy = $env:NENGINE_ORACLE_SOURCE
    if (!$legacy) { $legacy = 'D:/AI/GPT6/N号引擎-维护-0.201-r45' }
    $Dotnet = Join-Path $legacy '.tools/dotnet/dotnet.exe'
  }
}
$sdkVersion = (& $Dotnet --version).Trim()
if ($LASTEXITCODE -ne 0 -or $sdkVersion -ne '10.0.401') { throw 'Fixed SDK 10.0.401 required.' }
$dotnetRoot = Split-Path $Dotnet
$work = Join-Path $root '.tools/T105-syntax'
New-Item -ItemType Directory -Force $work | Out-Null
$roslyn = Join-Path $dotnetRoot 'sdk/10.0.401/Roslyn/bincore'
$refPack = Get-ChildItem (Join-Path $dotnetRoot 'packs/Microsoft.NETCore.App.Ref') -Directory |
  Where-Object {$_.Name -like '10.0.*'} | Sort-Object {[version]$_.Name} | Select-Object -Last 1
if (!$refPack) { throw 'Fixed SDK reference pack missing.' }
$refs = @(Get-ChildItem (Join-Path $refPack.FullName 'ref/net10.0') -Filter '*.dll' |
  ForEach-Object {'-r:' + $_.FullName})
$refs += '-r:' + (Join-Path $roslyn 'Microsoft.CodeAnalysis.dll')
$refs += '-r:' + (Join-Path $roslyn 'Microsoft.CodeAnalysis.CSharp.dll')
$syntax = Join-Path $work 'OracleSyntax.dll'
& $Dotnet (Join-Path $roslyn 'csc.dll') -nologo -target:exe -nullable:enable -warnaserror+ `
  -out:$syntax @refs (Join-Path $PSScriptRoot 'oracle-support/OracleSyntax.cs')
if ($LASTEXITCODE -ne 0) { throw 'Oracle syntax tool compilation failed.' }
Copy-Item -LiteralPath (Join-Path $roslyn 'Microsoft.CodeAnalysis.dll') -Destination $work -Force
Copy-Item -LiteralPath (Join-Path $roslyn 'Microsoft.CodeAnalysis.CSharp.dll') -Destination $work -Force
$config = '{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.NETCore.App","version":"10.0.0"}}}'
[IO.File]::WriteAllText((Join-Path $work 'OracleSyntax.runtimeconfig.json'), $config)
$arguments = @($Action, '--root', $root, '--raw', $Raw, '--destination', $Destination,
  '--dotnet', $Dotnet, '--syntax', $syntax)
if ($RequireOutputs) { $arguments += '--require-outputs' }
& python (Join-Path $PSScriptRoot 'oracle-support/oracle_patch.py') @arguments
if ($LASTEXITCODE -ne 0) { throw "Oracle patch $Action failed; original assets were not overwritten." }
