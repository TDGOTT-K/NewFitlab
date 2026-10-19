# Sampler-only syntax/static checks. Does not run the sampler or query CIM/processes.
$ErrorActionPreference = 'Stop'
$scriptPath = Join-Path $PSScriptRoot '../../tools/ci-diagnostics.ps1'
$source = Get-Content -LiteralPath $scriptPath -Raw
$tokens = $null
$parseErrors = $null
$ast = [Management.Automation.Language.Parser]::ParseFile($scriptPath, [ref]$tokens, [ref]$parseErrors)
if ($parseErrors.Count) { throw ($parseErrors -join [Environment]::NewLine) }
if ($source -match '\b(CommandLine|ExecutablePath)\b') { throw 'Foreign argv/path collection is prohibited.' }
$queries = @($ast.FindAll({
  param($node)
  $node -is [Management.Automation.Language.CommandAst] -and $node.GetCommandName() -eq 'Get-CimInstance'
}, $true))
if ($queries.Count -ne 1 -or $queries[0].Extent.Text -ne 'Get-CimInstance @query') {
  throw 'All CIM queries must use the selected-field query boundary.'
}
if ($source -notmatch 'Property = \[string\[\]\]\@\(\$Units.Keys\)') { throw 'Missing field selection.' }
foreach ($field in @('AvailableBytes', 'CommittedBytes', 'CommitLimit', 'PagesInputPersec', 'PagesOutputPersec',
    'AllocatedBaseSize', 'CurrentUsage', 'DeviceID', 'FreeSpace', 'DiskBytesPersec', 'PercentProcessorTime')) {
  if ($source -notmatch "\b$field\b") { throw "Missing resource field: $field" }
}
foreach ($marker in @('unavailable_reason', 'unavailable_fields', 'field_types', 'field_units',
    'field_unit_unavailable_reasons', 'PrivatePageCount = $null',
    'SkipProcessInventory', '1048576', 'shared-drop-minus-positive-pageallocation-growth', '-NoClobber')) {
  if (!$source.Contains($marker)) { throw "Missing diagnostic contract: $marker" }
}
foreach ($path in @($scriptPath, $PSCommandPath)) {
  $lines = @(Get-Content -LiteralPath $path)
  if ($lines.Count -gt 400 -or @($lines | Where-Object Length -gt 120).Count) {
    throw "Source size limit exceeded: $path"
  }
}
Write-Output 'Sampler syntax/static checks passed; no live sampling performed.'
