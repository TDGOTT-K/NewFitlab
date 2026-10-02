param([string]$Dotnet = 'D:/AI/GPT6/N号引擎-维护-0.201-r45/.tools/dotnet/dotnet.exe')
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
if ((& $Dotnet --version).Trim() -ne '10.0.401') { throw 'Fixed SDK required.' }
$dotnetRoot = Split-Path $Dotnet
$work = Join-Path $root '.tools/T105-pow-underflow'
New-Item -ItemType Directory -Force $work | Out-Null
$pack = Get-ChildItem (Join-Path $dotnetRoot 'packs/Microsoft.NETCore.App.Ref') -Directory |
  Where-Object {$_.Name -like '10.0.*'} | Sort-Object {[version]$_.Name} | Select-Object -Last 1
$refs = @(Get-ChildItem (Join-Path $pack.FullName 'ref/net10.0') -Filter '*.dll' |
  ForEach-Object {'-r:' + $_.FullName})
$dll = Join-Path $work 'PowUnderflow.dll'
& $Dotnet (Join-Path $dotnetRoot 'sdk/10.0.401/Roslyn/bincore/csc.dll') -nologo -target:exe `
  -nullable:enable -warnaserror+ -out:$dll @refs (Join-Path $PSScriptRoot 'PowUnderflow.cs')
if ($LASTEXITCODE -ne 0) { throw 'Probe compilation failed.' }
$config = '{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.NETCore.App","version":"10.0.0"}}}'
[IO.File]::WriteAllText((Join-Path $work 'PowUnderflow.runtimeconfig.json'), $config)
$result = & $Dotnet $dll (Join-Path $root 'oracle/patched/bin/NEngine.Core.dll')
if ($LASTEXITCODE -ne 0) { throw 'Probe failed.' }
[IO.File]::WriteAllText((Join-Path $work 'result.json'), ($result -join "`n") + "`n")
$result
