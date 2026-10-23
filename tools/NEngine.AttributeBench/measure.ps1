param(
  [Parameter(Mandatory=$true)][string]$BaselineRoot,
  [Parameter(Mandatory=$true)][string]$ChangedCommit,
  [Parameter(Mandatory=$true)][string]$Dotnet
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$baseline='9fb2b586abe1fe666be8021e7dd18d3b3b074519'
if ((git -C $root rev-parse HEAD).Trim() -ne $ChangedCommit) { throw 'Changed commit is not pinned HEAD.' }
if ((git -C $BaselineRoot rev-parse HEAD).Trim() -ne $baseline) { throw 'Baseline commit mismatch.' }
$raw=Join-Path $root 'cases/diagnostics/792/final-pair'
$saved=Join-Path $root 'artifacts/792/final-pair'
if ((Test-Path $raw) -or (Test-Path $saved)) { throw 'Finite pair already exists; do not replace it.' }
New-Item -ItemType Directory $raw,$saved | Out-Null
$a=Join-Path $saved 'A'
$b=Join-Path $saved 'B'
New-Item -ItemType Directory $a,$b | Out-Null
Copy-Item "$BaselineRoot/tools/NEngine.ScriptBench/bin/Release/net10.0/*" $a -Recurse
Copy-Item "$BaselineRoot/tools/NEngine.AttributeBench/bin/Release/net10.0/NEngine.AttributeBench.*" $a
Copy-Item "$a/*" $b -Recurse
Copy-Item "$root/src/NEngine.Kernel/bin/Release/net10.0/NEngine.Kernel.dll" $b
Copy-Item "$root/src/NEngine.Kernel/bin/Release/net10.0/NEngine.Kernel.pdb" $b
function Identity([string]$directory) {
  @(Get-ChildItem -LiteralPath $directory -File -Recurse | Sort-Object FullName | ForEach-Object {
    @{name=[IO.Path]::GetRelativePath($directory,$_.FullName);bytes=$_.Length;
      sha256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash}
  })
}
$priorDiagnostics=$env:NENGINE_BENCHMARK_DIAGNOSTICS
$priorProjection=$env:NENGINE_PROJECTION_MEASURE
$priorDir=$env:NENGINE_DIAGNOSTICS_DIR
$manifest=@{
  startedUtc=[DateTimeOffset]::UtcNow.ToString('O');baseline=$baseline;changed=$ChangedCommit
  dotnet=$Dotnet;dotnetSha256=(Get-FileHash $Dotnet).Hash;A=(Identity $a);B=(Identity $b)
  inputs=@(Get-Item "$root/.cache/static/current.bin","$root/data/source-lock.json",
    "$root/tools/NEngine.ScriptBench/ScenarioTickFleet.cs" | ForEach-Object {
      @{name=$_.Name;bytes=$_.Length;sha256=(Get-FileHash $_.FullName).Hash}
  })
  instrumentation='same existing diagnostic/projection callbacks enabled on both; no monitor or forced GC'
  environment=@{DOTNET_ROOT=$env:DOTNET_ROOT;NENGINE_STATIC=$env:NENGINE_STATIC;
    DOTNET_TieredCompilation=$env:DOTNET_TieredCompilation;COMPlus_TieredCompilation=$env:COMPlus_TieredCompilation}
}
$manifest | ConvertTo-Json -Depth 8 | Set-Content (Join-Path $raw 'setup.json')
$outcomes=@()
Push-Location $root
try {
  $env:NENGINE_BENCHMARK_DIAGNOSTICS='1'
  $env:NENGINE_PROJECTION_MEASURE='1'
  foreach ($variant in @(@{name='A';dir=$a;commit=$baseline},@{name='B';dir=$b;commit=$ChangedCommit})) {
    $name=$variant.name
    $env:NENGINE_DIAGNOSTICS_DIR=Join-Path $raw "$name-diagnostics"
    foreach ($mode in @('micro','endtoend')) {
      $started=[DateTimeOffset]::UtcNow.ToString('O')
      $path=Join-Path $raw "$name-$mode.log"
      if ($mode -eq 'micro') {
        & $Dotnet (Join-Path $variant.dir 'NEngine.AttributeBench.dll') $variant.commit compare *> $path
      } else {
        & $Dotnet (Join-Path $variant.dir 'NEngine.ScriptBench.dll') --scenario-tick-only *> $path
      }
      $result=@{variant=$name;mode=$mode;startedUtc=$started;endedUtc=[DateTimeOffset]::UtcNow.ToString('O');
        exitCode=$LASTEXITCODE;raw=$path}
      $outcomes+=$result
      $result | ConvertTo-Json -Compress | Add-Content (Join-Path $raw 'invocations.jsonl')
      Write-Output ($result | ConvertTo-Json -Compress)
    }
  }
} finally {
  Pop-Location
  $env:NENGINE_BENCHMARK_DIAGNOSTICS=$priorDiagnostics
  $env:NENGINE_PROJECTION_MEASURE=$priorProjection
  $env:NENGINE_DIAGNOSTICS_DIR=$priorDir
}
if (@($outcomes | Where-Object { $_.exitCode -ne 0 }).Count -ne 0) { exit 1 }
