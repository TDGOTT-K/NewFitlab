param([string]$Destination, [string]$Dotnet)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
if (!$Destination) { $Destination = Join-Path $root 'oracle/patched' }
if (!$Dotnet) {
  $Dotnet = Join-Path $root '.tools/dotnet/dotnet.exe'
  if (!(Test-Path -LiteralPath $Dotnet)) {
    $legacy = $env:NENGINE_ORACLE_SOURCE
    if (!$legacy) { $legacy = 'D:/AI/GPT6/N号引擎-维护-0.201-r45' }
    $Dotnet = Join-Path $legacy '.tools/dotnet/dotnet.exe'
  }
}
if (!(Test-Path -LiteralPath (Join-Path $root 'oracle/raw/ORACLE.json'))) {
  throw 'Build and verify the original first: ./ne.ps1 oracle'
}
& "$PSScriptRoot/oracle-patch.ps1" -Dotnet $Dotnet -Destination $Destination
& $Dotnet build (Join-Path $Destination 'src/src/NEngine.Core/NEngine.Core.csproj') `
  -c Release -o (Join-Path $Destination 'bin') -m:1 --nologo -v:minimal `
  -p:RestoreLockedMode=true -p:UseSharedCompilation=false -warnaserror
if ($LASTEXITCODE -ne 0) { throw 'Patched oracle build failed; keep its failed artifacts for diagnosis.' }
& "$PSScriptRoot/oracle-patch.ps1" -Action seal -Dotnet $Dotnet -Destination $Destination
& "$PSScriptRoot/oracle-patch.ps1" -Action check -Dotnet $Dotnet -Destination $Destination -RequireOutputs
