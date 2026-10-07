param(
    [string]$Python = 'C:\Main\IT\Python\3.9\python.exe',
    [string]$Pyfa = 'D:\AI\GPT6\EVE-FitLab\output\audit-reference-pyfa'
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$venv = Join-Path $root '.tools/pyfa-venv'
# Python 3.9, Pyfa v2.68.0; no GUI/service dependencies or source modifications.
if (-not (Test-Path "$venv/Scripts/python.exe")) {
    & $Python -m venv $venv
    if ($LASTEXITCODE) { throw 'venv creation failed' }
}
$exe = Join-Path $venv 'Scripts/python.exe'
& $exe -m pip install 'sqlalchemy==1.4.50' 'logbook==1.7.0.post0' `
    'greenlet==3.1.1' 'typing-extensions==4.12.2'
if ($LASTEXITCODE) { throw 'dependency installation failed' }
& $exe (Join-Path $PSScriptRoot 'capture.py') --pyfa $Pyfa --build-db
if ($LASTEXITCODE) { throw 'eve.db build failed' }
Write-Host "Capture: & '$exe' '$PSScriptRoot/capture.py' --pyfa '$Pyfa' --all"
