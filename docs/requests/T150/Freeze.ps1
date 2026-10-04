param([Parameter(Mandatory = $true)][string]$Capture)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../../..')).Path
$target = Join-Path $root 'tests/NEngine.Integration.Tests/NativeFitting/HullValidation'
foreach ($id in @('mapped-match', 'mapped-mismatch', 'mapped-no-dogma')) {
  $bytes = [IO.File]::ReadAllBytes((Join-Path $Capture "$id/actual.json"))
  $stream = [IO.File]::Open((Join-Path $target "$id.json"), [IO.FileMode]::CreateNew)
  try { $stream.Write($bytes) } finally { $stream.Dispose() }
}
