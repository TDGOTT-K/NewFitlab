# Captures frozen combat records with the DetMath-patched oracle. Run by the architecture owner only;
# tests compare against the committed output and never call this.
param([string]$Source = $env:NENGINE_ORACLE_SOURCE)
$ErrorActionPreference = 'Stop'
if (!$Source) { throw 'Pass -Source or set NENGINE_ORACLE_SOURCE to the frozen repository.' }
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../../..')).Path
$sdk = Join-Path $root '.tools/dotnet'
if ($env:NENGINE_DOTNET_ROOT) { $sdk = $env:NENGINE_DOTNET_ROOT }
$exe = Join-Path $sdk 'dotnet.exe'
$env:DOTNET_ROOT = $sdk
if ((& $exe --version).Trim() -ne '10.0.401') { throw 'Fixed SDK 10.0.401 is required.' }
$work = Join-Path $root '.tools/combat-capture'
New-Item -ItemType Directory -Force $work | Out-Null
$pack = Get-ChildItem (Join-Path $sdk 'packs/Microsoft.NETCore.App.Ref') -Directory |
  Where-Object { $_.Name.StartsWith('10.0.') } | Sort-Object { [Version]$_.Name } | Select-Object -Last 1
$references = Get-ChildItem (Join-Path $pack.FullName 'ref/net10.0/*.dll') | ForEach-Object { '-r:' + $_.FullName }
$oracle = Join-Path $root 'oracle/patched/bin/NEngine.Core.dll'
if (!(Test-Path -LiteralPath $oracle)) { throw 'Build the patched oracle first (tools/build-patched-oracle.ps1).' }
$assembly = Join-Path $work 'CombatCapture.dll'
$compiler = Join-Path $sdk 'sdk/10.0.401/Roslyn/bincore/csc.dll'
$tests = Join-Path $root 'tests/NEngine.Integration.Tests'
$sources = @(
  'Combat/Capture/Native/NativeFixtureSource.cs', 'Combat/Capture/Native/NativeFixtureExporter.cs',
  'Combat/Fixtures/CombatFixtureCases.cs', 'Combat/Capture/CombatCapture.cs',
  'Combat/Capture/CombatCaptureInput.cs', 'Combat/Capture/CombatCaptureProjection.cs'
) | ForEach-Object { Join-Path $tests $_ }
& $exe $compiler -nologo -target:exe -nullable:enable -warnaserror+ -langversion:latest `
  -define:COMBAT_CAPTURE_TOOL -main:NEngine.Integration.Tests.Combat.Capture.CombatCapture `
  "-out:$assembly" "-r:$oracle" @references @sources
if ($LASTEXITCODE -ne 0) { throw 'Capture tool compilation failed.' }
Set-Content -LiteralPath (Join-Path $work 'CombatCapture.runtimeconfig.json') -Encoding utf8 -Value `
  '{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.NETCore.App","version":"10.0.0"}}}'
Copy-Item -LiteralPath $oracle -Destination $work
$destination = Join-Path $root 'tests/fixtures/combat'
New-Item -ItemType Directory -Force $destination | Out-Null
& $exe $assembly $Source $destination
if ($LASTEXITCODE -ne 0) { throw 'Combat capture failed.' }
