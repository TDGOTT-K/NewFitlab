param(
    [string]$Python = 'C:\Main\IT\Python\3.9\python.exe',
    [string]$Pyfa,
    [string]$Sde
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$venv = Join-Path $root '.tools/pyfa-venv'
if (!$Pyfa) {
    $Pyfa = Join-Path $root '.tools/Pyfa-2.68.0'
    New-Item -ItemType Directory -Force (Join-Path $root '.tools') | Out-Null
    $sourceZip = Join-Path $root '.tools/pyfa-v2.68.0.zip'
    if (!(Test-Path -LiteralPath $sourceZip)) {
        Invoke-WebRequest 'https://github.com/pyfa-org/Pyfa/archive/refs/tags/v2.68.0.zip' -OutFile $sourceZip
    }
    # v2.68.0 at commit 075d5c4585b48de6401cb52f74c679c6f994cf19; reject retargeted tags.
    $sourceSha256 = '72dc648184c57a9b89338ab4139c9c083645a0c81e78e39a12ab85a27d324944'
    if ((Get-FileHash -LiteralPath $sourceZip -Algorithm SHA256).Hash -ne $sourceSha256) {
        throw "Pyfa v2.68.0 source archive SHA-256 mismatch: $sourceZip"
    }
    # Replace previously unverified or modified caches; preserve local changes in a backup.
    if (Test-Path -LiteralPath $Pyfa) {
        $backup = "$Pyfa.backup-$([guid]::NewGuid().ToString('N'))"
        Move-Item -LiteralPath $Pyfa -Destination $backup
        Write-Host "Previous Pyfa source preserved at '$backup'"
    }
    Expand-Archive -LiteralPath $sourceZip -DestinationPath (Join-Path $root '.tools')
}
if (!$Sde) {
    $lock = Get-Content (Join-Path $root 'data/source-lock.json') -Raw | ConvertFrom-Json
    $Sde = Join-Path $root ".cache/sde/$(Split-Path $lock.sourceUrl -Leaf)"
    if (!(Test-Path -LiteralPath $Sde)) {
        New-Item -ItemType Directory -Force (Split-Path $Sde) | Out-Null
        Invoke-WebRequest $lock.sourceUrl -OutFile $Sde
    }
}
# Python 3.9, Pyfa v2.68.0; no GUI/service dependencies or source modifications.
if (-not (Test-Path "$venv/Scripts/python.exe")) {
    & $Python -m venv $venv
    if ($LASTEXITCODE) { throw 'venv creation failed' }
}
$exe = Join-Path $venv 'Scripts/python.exe'
& $exe -m pip install 'sqlalchemy==1.4.50' 'logbook==1.7.0.post0' `
    'greenlet==3.1.1' 'typing-extensions==4.12.2'
if ($LASTEXITCODE) { throw 'dependency installation failed' }
& $exe (Join-Path $PSScriptRoot 'capture.py') --pyfa $Pyfa --sde $Sde --build-db
if ($LASTEXITCODE) { throw 'eve.db build failed' }
Write-Host "Capture: & '$exe' '$PSScriptRoot/capture.py' --pyfa '$Pyfa' --sde '$Sde' --all"
