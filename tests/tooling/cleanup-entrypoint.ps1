# Test-only external inventory boundary; the real entrypoint still owns all cleanup admission/deletion.
param(
  [Parameter(Mandatory)][ValidateNotNullOrEmpty()][string]$FixtureRoot,
  [Parameter(Mandatory)][ValidateNotNullOrEmpty()][string]$FixtureEndpoint,
  [switch]$Apply,
  [switch]$WorkerTempOnly
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../../tools/cleanup-paths.ps1')
$fixture = Assert-CleanupPath ([IO.Path]::GetTempPath()) $FixtureRoot
if ([IO.Path]::GetDirectoryName($fixture) -ne [IO.Path]::GetTempPath().TrimEnd('\', '/') -or
  [IO.Path]::GetFileName($fixture) -notlike 'cleanup720-*') { throw 'Expected a private temp fixture.' }
$inventoryPath = Assert-CleanupPath $fixture (Join-Path $fixture 'inventory.json')
# The nested entrypoint has its own script scope; this global is confined to this short-lived test process.
$global:CleanupFixtureInventory788 = Get-Content -LiteralPath $inventoryPath -Raw | ConvertFrom-Json
[Console]::Error.WriteLine('Fixture protection inputs: ' +
  ($global:CleanupFixtureInventory788 | ConvertTo-Json -Compress -Depth 5))
function git {
  # Never run Git against the host repository or permit a different command through this test double.
  if ($args.Count -ne 5 -or $args[0] -ne '-C' -or
    ($args[2..4] -join ' ') -ne 'worktree list --porcelain') { throw 'Unexpected fixture Git command.' }
  $global:LASTEXITCODE = 0
  foreach ($path in $global:CleanupFixtureInventory788.Worktrees) { "worktree $path" }
}
function Get-CimInstance {
  [CmdletBinding()]
  param([string]$ClassName, [uint32]$OperationTimeoutSec)
  if ($ClassName -ne 'Win32_Process') { throw 'Unexpected fixture CIM query.' }
  $global:CleanupFixtureInventory788.Processes
}
function python {
  if ($args -contains '--page') {
    $request = ($input | Out-String) | ConvertFrom-Json
    @{PassId=$request.PassId; Candidate=$request.Candidate; Step=$request.Step;
      Complete=$true; State=$global:CleanupFixtureInventory788.Admission.State; Cursor=$null;
      Usage=@{ApiCalls=1; Entries=0; ReadBytes=0}; StopParent=$false} | ConvertTo-Json -Compress
    $global:LASTEXITCODE = 0
  } elseif ([IO.Path]::GetFileName($args[0]) -eq 'cleanup-evidence.py') {
    $global:LASTEXITCODE = 0
    $global:CleanupFixtureInventory788.Admission | ConvertTo-Json -Compress
  } else {
    & (Get-Command python -CommandType Application | Select-Object -First 1).Source @args
  }
}
& (Join-Path $PSScriptRoot '../../tools/cleanup-pilot.ps1') `
  -FixtureRoot $fixture -FixtureEndpoint $FixtureEndpoint -Apply:$Apply -WorkerTempOnly:$WorkerTempOnly
