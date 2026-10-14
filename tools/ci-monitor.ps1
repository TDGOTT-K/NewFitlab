param(
  [Parameter(Mandatory)][string]$OutputDirectory,
  [Parameter(Mandatory)][int]$ParentProcessId
)

$ErrorActionPreference='Continue'
$stopFile=Join-Path $OutputDirectory "monitor-$ParentProcessId.stop"
while (!(Test-Path -LiteralPath $stopFile) -and (Get-Process -Id $ParentProcessId -ErrorAction SilentlyContinue)) {
  & "$PSScriptRoot/ci-diagnostics.ps1" -OutputDirectory $OutputDirectory
  Start-Sleep -Seconds 5
}
