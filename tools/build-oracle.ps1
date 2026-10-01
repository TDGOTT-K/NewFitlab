# Builds the oracle (frozen old engine) into oracle/bin without touching the old repository.
#   ./ne.ps1 oracle [-Commit <sha>] [-Source <old repo path>]
# Exports tracked files of one commit with `git archive`, builds NEngine.Core (Release) and records provenance
# in oracle/ORACLE.json. The DetMath patch (task T004) is applied in the Patch step once it exists.
param(
  [string]$Source = (Join-Path $PSScriptRoot '../../N号引擎-维护-0.201-r45'),
  [string]$Commit = 'HEAD'
)
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$oracle = Join-Path $root 'oracle'
$src = Join-Path $oracle 'src'
$bin = Join-Path $oracle 'bin'
$Source = (Resolve-Path $Source).Path

$sha = (git -C $Source rev-parse $Commit).Trim()
if ($LASTEXITCODE -ne 0) { throw "Unknown commit $Commit in $Source" }

if (Test-Path $oracle) { Remove-Item -Recurse -Force $oracle }
New-Item -ItemType Directory -Force $src | Out-Null

# Only what NEngine.Core needs: its sources, the two embedded fixtures, and the build configuration.
$paths = @('src/NEngine.Core', 'tests/fixtures/mining-crystals-3503375',
           'tests/fixtures/command-burst-complete-dbuffs-3542233',
           'Directory.Build.props', 'global.json', 'NuGet.Config')
$tar = Join-Path $oracle 'export.tar'
git -C $Source archive --format=tar -o $tar $sha @paths
if ($LASTEXITCODE -ne 0) { throw 'git archive failed' }
# Windows bsdtar; GNU tar from Git Bash misreads 'D:' as a remote host.
$tarExe = Join-Path $env:SystemRoot 'System32/tar.exe'
& $tarExe -xf $tar -C $src
if ($LASTEXITCODE -ne 0) { throw 'tar extract failed' }
Remove-Item $tar

$patch = Join-Path $PSScriptRoot 'oracle-patch.ps1'
$patched = $false
if (Test-Path $patch) { & $patch -OracleSource $src; $patched = $true }

$dotnet = (Get-Command dotnet -ErrorAction Stop).Source
& $dotnet build (Join-Path $src 'src/NEngine.Core/NEngine.Core.csproj') -c Release -o $bin -m:1 --nologo -v:minimal
if ($LASTEXITCODE -ne 0) { throw 'oracle build failed' }

$dll = Join-Path $bin 'NEngine.Core.dll'
[ordered]@{
  sourceRepository = $Source
  commit = $sha
  detMathPatched = $patched
  coreDllSha256 = (Get-FileHash $dll -Algorithm SHA256).Hash.ToLowerInvariant()
  sdk = (& $dotnet --version).Trim()
} | ConvertTo-Json | Set-Content -Encoding utf8 (Join-Path $oracle 'ORACLE.json')
Write-Host "oracle built from $sha (detMathPatched=$patched)"
