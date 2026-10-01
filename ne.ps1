# Entry point for build/test/oracle. Usage: ./ne.ps1 build | test [filter] | oracle | api
param([Parameter(Position=0)][string]$Command='build',[Parameter(ValueFromRemainingArguments=$true)][string[]]$Rest)
$ErrorActionPreference='Stop'
$sdk=Join-Path $PSScriptRoot '.tools/dotnet'
if (!(Test-Path -LiteralPath (Join-Path $sdk 'dotnet.exe'))) {
  # Same pinned, SHA-512-verified SDK as the old engine; reuse it until scripts/bootstrap.py has been run here.
  $sdk=Join-Path $PSScriptRoot '../N号引擎-维护-0.201-r45/.tools/dotnet'
}
$exe=Join-Path $sdk 'dotnet.exe'
if (!(Test-Path -LiteralPath $exe)) { throw 'Run python scripts/bootstrap.py first.' }
$env:DOTNET_ROOT=$sdk; $env:DOTNET_CLI_TELEMETRY_OPTOUT='1'; $env:DOTNET_NOLOGO='1'; $env:PATH="$sdk;$env:PATH"
Push-Location $PSScriptRoot
try {
  switch ($Command) {
    'build'  { & $exe build NEngine.slnx -c Release -m:1 --nologo -v:minimal }
    'test'   {
      $filter=@(); if ($Rest.Count -gt 0) { $filter=@('--filter',$Rest[0]) }
      & $exe test NEngine.slnx -c Release --nologo -v:minimal @filter
    }
    'oracle' { & pwsh -NoProfile -File tools/build-oracle.ps1 @Rest }
    'api'    { $env:NENGINE_UPDATE_API='1'; & $exe test tests/NEngine.Architecture.Tests -c Release --nologo -v:minimal --filter 'FullyQualifiedName~KernelApi' }
    default  { throw "Unknown command: $Command" }
  }
  if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
} finally { Pop-Location }
