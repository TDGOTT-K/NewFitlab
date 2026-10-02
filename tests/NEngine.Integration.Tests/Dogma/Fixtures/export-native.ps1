param([string]$Mode = 'inventory', [string]$Source = 'D:/AI/GPT6/N号引擎-维护-0.201-r45')
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../../..')).Path
$sdk = Join-Path $root '.tools/dotnet'
if ($env:NENGINE_DOTNET_ROOT) { $sdk = $env:NENGINE_DOTNET_ROOT }
if (!(Test-Path -LiteralPath (Join-Path $sdk 'dotnet.exe'))) {
  $sdk = 'D:/AI/GPT6/N号引擎-维护-0.201-r45/.tools/dotnet'
}
$exe = Join-Path $sdk 'dotnet.exe'
$env:DOTNET_ROOT = $sdk
if ((& $exe --version).Trim() -ne '10.0.401') { throw 'Fixed SDK 10.0.401 is required.' }
$toolOutput = Join-Path $PSScriptRoot '.native-work/tool-bin'
New-Item -ItemType Directory -Force $toolOutput | Out-Null
$pack = Get-ChildItem (Join-Path $sdk 'packs/Microsoft.NETCore.App.Ref') -Directory |
  Where-Object { $_.Name.StartsWith('10.0.') } | Sort-Object { [Version]$_.Name } | Select-Object -Last 1
$references = Get-ChildItem (Join-Path $pack.FullName 'ref/net10.0/*.dll') |
  ForEach-Object { '-r:' + $_.FullName }
$oracle = Join-Path $root 'oracle/raw/bin/NEngine.Core.dll'
$assembly = Join-Path $toolOutput 'NEngine.Integration.Tests.dll'
$compiler = Join-Path $sdk 'sdk/10.0.401/Roslyn/bincore/csc.dll'
& $exe $compiler -nologo -target:exe -nullable:enable -warnaserror+ -langversion:latest `
  -define:FROZEN_GRAPH_EXPORT_TOOL -main:NEngine.Integration.Tests.Dogma.Fixtures.NativeFixtureExporter `
  "-out:$assembly" "-r:$oracle" @references `
  (Join-Path $PSScriptRoot 'NativeFixtureSource.cs') (Join-Path $PSScriptRoot 'NativeFixtureExporter.cs')
if ($LASTEXITCODE -ne 0) { throw 'Fixture tool compilation failed.' }
$runtime = Join-Path $root 'tests/NEngine.Integration.Tests/bin/Release/net10.0'
Copy-Item -LiteralPath (Join-Path $runtime 'NEngine.Integration.Tests.runtimeconfig.json') -Destination $toolOutput
Copy-Item -LiteralPath $oracle -Destination $toolOutput
$assembly = Join-Path $toolOutput 'NEngine.Integration.Tests.dll'
& $exe $assembly $Mode $Source $PSScriptRoot
if ($LASTEXITCODE -ne 0) { throw 'Frozen fixture inventory/export failed; retain the original failure.' }
