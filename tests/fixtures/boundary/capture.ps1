param([Parameter(Mandatory=$true)][string]$Fixture)
$ErrorActionPreference = 'Stop'
$taskRoot = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$taskAssemblyPath = Join-Path $taskRoot 'tests/NEngine.Integration.Tests/bin/Release/net10.0/'
$taskAssemblyPath = Join-Path $taskAssemblyPath 'NEngine.Integration.Tests.dll'
$taskAssembly = [System.Reflection.Assembly]::LoadFrom($taskAssemblyPath)
$taskCapture = $taskAssembly.GetType('NEngine.Integration.Tests.Boundary.OracleBoundaryCapture', $true)
$taskMethod = $taskCapture.GetMethod('Capture', [System.Reflection.BindingFlags]'Public,Static')
try {
    $taskMethod.Invoke($null, [object[]]@($taskRoot, $Fixture))
} catch {
    $taskFailure = $_.Exception
    while ($taskFailure.InnerException) { $taskFailure = $taskFailure.InnerException }
    Write-Output $taskFailure.ToString()
    throw
}
