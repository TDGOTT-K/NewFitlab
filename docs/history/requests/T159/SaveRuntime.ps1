param([Parameter(Mandatory)][string]$Capture)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../../..')).Path
$directory = [IO.Path]::GetFullPath((Join-Path $root $Capture))
$allowed = [IO.Path]::GetFullPath((Join-Path $root '.tools/T159-capture/'))
if (!$directory.StartsWith($allowed, [StringComparison]::OrdinalIgnoreCase)) { throw 'Outside task capture.' }
$identity = Get-Content -LiteralPath (Join-Path $directory 'identity.json') -Raw | ConvertFrom-Json
$receipt = Get-Content -LiteralPath (Join-Path $directory 'receipt.json') -Raw | ConvertFrom-Json
$target = Join-Path $directory 'runtime'
if (Test-Path -LiteralPath $target) { throw 'Runtime directory exists; no overwrite.' }
$material = @()
foreach ($kind in @('CaptureAssembly', 'ProbeAssembly', 'RawCore', 'LoadedCore')) {
  $source = $receipt.$kind
  foreach ($extension in @('.dll', '.pdb')) {
    $path = [IO.Path]::ChangeExtension($source, $extension)
    $field = if ($extension -eq '.dll') { "${kind}Sha256" }
      elseif ($kind -eq 'CaptureAssembly') { 'CapturePdbSha256' }
      elseif ($kind -eq 'ProbeAssembly') { 'ProbePdbSha256' }
      elseif ($kind -eq 'RawCore') { 'RawPdbSha256' } else { 'LoadedPdbSha256' }
    $hash = (Get-FileHash -LiteralPath $path).Hash.ToLowerInvariant()
    if ($hash -cne $identity.$field) { throw "Current runtime differs from original capture identity: $path" }
    $material += [pscustomobject]@{ Kind = $kind; Path = $path; Name = "$kind$extension";
      Bytes = (Get-Item -LiteralPath $path).Length; Sha256 = $hash }
  }
}
[IO.Directory]::CreateDirectory($target) | Out-Null
foreach ($file in $material) {
  $destination = Join-Path $target $file.Name
  [IO.File]::Copy($file.Path, $destination, $false)
  if ((Get-FileHash -LiteralPath $destination).Hash.ToLowerInvariant() -cne $file.Sha256) {
    throw "Copied runtime mismatch: $destination"
  }
}
[IO.File]::WriteAllText((Join-Path $target 'manifest.json'), ($material | ConvertTo-Json -Depth 3))
Write-Output "Preserved eight real runtime DLL/PDB copies with original capture hashes: $target"
