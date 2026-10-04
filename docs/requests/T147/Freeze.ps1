param([Parameter(Mandatory)][string]$Capture)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../../..')).Path
$capturePath = (Resolve-Path -LiteralPath $Capture).Path
$target = Join-Path $root 'tests/NEngine.Integration.Tests/NativeFitting/HullReference'
# Coordinator decision 848 permits only mechanical freezing of the approved round1 bytes.
# Preserve every JSON token, field, null and array position; never calculate an expectation.
$ids = @('original', 'group-match', 'group-mismatch', 'type-match', 'type-mismatch',
  'renamed-match', 'renamed-mismatch', 'or-match', 'all-mismatch', 'offline-mismatch',
  'zero', 'negative', 'fraction', 'overflow', 'group-unit', 'match-then-invalid',
  'type-unit', 'reversed-mismatch')
$outputs = @('expected.json', 'controls.json', 'sources.json', 'identity.json')
foreach ($name in $outputs) {
  if (Test-Path -LiteralPath (Join-Path $target $name)) { throw "Frozen output already exists: $name" }
}
foreach ($id in $ids) {
  foreach ($name in @('actual.json', 'control.json', 'sources.json')) {
    if (!(Test-Path -LiteralPath (Join-Path $capturePath "$id/$name") -PathType Leaf)) {
      throw "Missing approved capture: $id/$name"
    }
  }
}
foreach ($name in @('identity.json', 'original-compile.json', 'group-mismatch-compile.json')) {
  if (!(Test-Path -LiteralPath (Join-Path $capturePath $name) -PathType Leaf)) {
    throw "Missing approved capture: $name"
  }
}
function Write-Group([string]$name, [string]$source, [bool]$includeCompile) {
  $stream = [IO.File]::Open((Join-Path $target $name), [IO.FileMode]::CreateNew)
  try {
    function Write-Text([string]$value) {
      $bytes = [Text.Encoding]::UTF8.GetBytes($value)
      $stream.Write($bytes, 0, $bytes.Length)
    }
    function Write-Capture([string]$relative) {
      $bytes = [IO.File]::ReadAllBytes((Join-Path $capturePath $relative))
      $stream.Write($bytes, 0, $bytes.Length)
    }
    Write-Text "{`n"
    for ($i = 0; $i -lt $ids.Count; $i++) {
      if ($i -gt 0) { Write-Text ",`n" }
      Write-Text ('"' + $ids[$i] + '": ')
      Write-Capture ($ids[$i] + '/' + $source)
    }
    if ($includeCompile) {
      Write-Text ",`n`"Compile`": {`n`"original`": "
      Write-Capture 'original-compile.json'
      Write-Text ",`n`"group-mismatch`": "
      Write-Capture 'group-mismatch-compile.json'
      Write-Text "`n}"
    }
    Write-Text "`n}`n"
  } finally { $stream.Dispose() }
}
Write-Group 'expected.json' 'actual.json' $true
Write-Group 'controls.json' 'control.json' $false
Write-Group 'sources.json' 'sources.json' $false
[IO.File]::Copy((Join-Path $capturePath 'identity.json'), (Join-Path $target 'identity.json'), $false)
Write-Output 'Mechanically froze 18 approved complete captures, two Compile outputs and identity.'
