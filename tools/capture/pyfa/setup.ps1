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
    if (!(Test-Path -LiteralPath $Pyfa)) {
        New-Item -ItemType Directory -Force (Join-Path $root '.tools') | Out-Null
        $sourceZip = Join-Path $root '.tools/pyfa-v2.68.0.zip'
        $sourceLock = Get-Content (Join-Path $PSScriptRoot 'source-lock.json') -Raw | ConvertFrom-Json
        Invoke-WebRequest $sourceLock.url -OutFile $sourceZip
        if ((Get-FileHash -LiteralPath $sourceZip -Algorithm SHA256).Hash.ToLower() -ne $sourceLock.archiveSha256) {
            throw 'Pyfa archive sha256 does not match tools/capture/pyfa/source-lock.json'
        }
        Expand-Archive -LiteralPath $sourceZip -DestinationPath (Join-Path $root '.tools')
    }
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
