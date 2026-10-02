# Build/test entry point. SDK and dependencies are pinned; tests must actually run.
param(
  [Parameter(Position=0)][string]$Command='build',
  [string]$Results,
  [Parameter(ValueFromRemainingArguments=$true)][string[]]$Rest
)
$ErrorActionPreference='Stop'
$sdk=Join-Path $PSScriptRoot '.tools/dotnet'
if ($env:NENGINE_DOTNET_ROOT) { $sdk=$env:NENGINE_DOTNET_ROOT }
if (!(Test-Path -LiteralPath (Join-Path $sdk 'dotnet.exe'))) {
  $sdk='D:/AI/GPT6/N号引擎-维护-0.201-r45/.tools/dotnet'
}
$exe=Join-Path $sdk 'dotnet.exe'
if (!(Test-Path -LiteralPath $exe)) { throw 'Set NENGINE_DOTNET_ROOT or run python scripts/bootstrap.py.' }
$env:DOTNET_ROOT=$sdk
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_NOLOGO='1'
$env:PATH="$sdk;$env:PATH"
Push-Location $PSScriptRoot
$priorApi=$env:NENGINE_UPDATE_API
try {
  if ((& $exe --version).Trim() -ne (Get-Content global.json | ConvertFrom-Json).sdk.version) {
    throw 'SDK does not match global.json.'
  }
  Remove-Item Env:NENGINE_UPDATE_API -ErrorAction SilentlyContinue
  switch ($Command) {
    'build' {
      & python tools/check_source.py
      if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      & $exe build NEngine.slnx -c Release -m:1 --nologo -v:minimal `
        -p:RestoreLockedMode=true -p:UseSharedCompilation=false
    }
    'test' {
      if (!$Results) { $Results=Join-Path $PSScriptRoot ("artifacts/tests/"+[guid]::NewGuid().ToString('N')) }
      $filter=@()
      $reportOptions=@()
      if ($Rest.Count -gt 0) { $filter=@('--filter',$Rest[0]); $reportOptions=@('--filtered') }
      & $exe test NEngine.slnx -c Release -m:1 --nologo -v:minimal -p:RestoreLockedMode=true `
        -p:UseSharedCompilation=false --logger trx --results-directory $Results @filter
      if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
      & python tools/check_trx.py $Results @reportOptions
    }
    'oracle' { & pwsh -NoProfile -File tools/build-oracle.ps1 @Rest }
    'api' {
      $env:NENGINE_UPDATE_API='1'
      & $exe test tests/NEngine.Architecture.Tests -c Release --nologo -v:minimal `
        --filter 'FullyQualifiedName~KernelApi' -p:RestoreLockedMode=true -p:UseSharedCompilation=false
    }
    'demo' { & $exe run --project src/NEngine.Cli -c Release --no-build -- foundation-demo }
    default { throw "Unknown command: $Command" }
  }
  if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
} finally {
  $env:NENGINE_UPDATE_API=$priorApi
  Pop-Location
}
