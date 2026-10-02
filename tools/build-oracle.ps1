# Export exactly the frozen commit; do not modify the old repository or legacy oracle export.
param([string]$Source = $env:NENGINE_ORACLE_SOURCE)
$ErrorActionPreference = 'Stop'
if (!$Source) { $Source = 'D:/AI/GPT6/N号引擎-维护-0.201-r45' }
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$Source = (Resolve-Path -LiteralPath $Source).Path
$commit = 'd45e7547f6daba2a9d94707ac30d85b2e60b59c8'
$sha = (& git -C $Source rev-parse $commit).Trim()
if ($LASTEXITCODE -ne 0 -or $sha -ne $commit) { throw 'Frozen commit unavailable.' }
$oracle = Join-Path $root 'oracle/raw'
$src = Join-Path $oracle 'src'
$bin = Join-Path $oracle 'bin'
if (Test-Path -LiteralPath $oracle) {
  & python "$PSScriptRoot/oracle_manifest.py" check
  if ($LASTEXITCODE -ne 0) { throw 'Existing raw oracle changed. Inspect it; do not overwrite evidence.' }
  Write-Host 'Verified existing frozen raw oracle.'
  exit 0
}
New-Item -ItemType Directory -Force $src | Out-Null
$paths = @('src/NEngine.Core', 'tests/fixtures/mining-crystals-3503375',
  'tests/fixtures/command-burst-complete-dbuffs-3542233', 'Directory.Build.props', 'global.json', 'NuGet.Config')
$tar = Join-Path $oracle 'export.tar'
& git -C $Source archive --format=tar -o $tar $commit @paths
if ($LASTEXITCODE -ne 0) { throw 'git archive failed' }
$tarExe = Join-Path $env:SystemRoot 'System32/tar.exe'
& $tarExe -xf $tar -C $src
if ($LASTEXITCODE -ne 0) { throw 'tar extract failed' }
& dotnet build (Join-Path $src 'src/NEngine.Core/NEngine.Core.csproj') -c Release -o $bin -m:1 --nologo `
  -v:minimal -p:RestoreLockedMode=true -p:UseSharedCompilation=false
if ($LASTEXITCODE -ne 0) { throw 'oracle build failed' }
& python "$PSScriptRoot/oracle_manifest.py" write --source $Source
if ($LASTEXITCODE -ne 0) { throw 'oracle provenance failed' }
