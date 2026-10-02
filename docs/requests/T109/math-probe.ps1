$ErrorActionPreference = 'Stop'
# Supplementary numerical diagnostics only; fixed board build/dotnet remain mandatory.
$probeSdk = 'D:/AI/GPT6/N号引擎-维护-0.201-r45/.tools/dotnet'
$probeVersion = (& "$probeSdk/dotnet.exe" --version).Trim()
if ($probeVersion -ne '10.0.401') { throw "Unexpected SDK: $probeVersion" }
$probeRefs = Get-ChildItem "$probeSdk/packs/Microsoft.NETCore.App.Ref" -Directory
$probeRef = $probeRefs | Where-Object Name -Like '10.0.*' |
    Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
$probeReferences = Get-ChildItem "$($probeRef.FullName)/ref/net10.0" -Filter '*.dll'
$probeAssert = '.tools/nuget-packages/xunit.v3.assert/3.2.2/lib/netstandard2.0/xunit.v3.assert.dll'
$probeCore = '.tools/nuget-packages/xunit.v3.extensibility.core/3.2.2/lib/netstandard2.0/xunit.v3.core.dll'
$probeCommon = '.tools/nuget-packages/xunit.v3.common/3.2.2/lib/netstandard2.0/xunit.v3.common.dll'
$probeOutput = Join-Path (Get-Location) '.tools/t109-math-probe.dll'
$probeArgs = @('/nologo', '/noconfig', '/nostdlib+', '/target:library', '/optimize+', '/warnaserror+')
$probeArgs += "/out:$probeOutput"
$probeArgs += $probeReferences | ForEach-Object { "/reference:$($_.FullName)" }
$probeArgs += @("/reference:$probeAssert", "/reference:$probeCore", "/reference:$probeCommon")
$probeArgs += @('docs/requests/T109/ProbeUsings.cs', 'src/NEngine.Kernel/Determinism/DetMath.cs',
    'src/NEngine.Kernel/Determinism/InverseTrig/DetMath.InverseTrig.cs',
    'tests/NEngine.Kernel.Tests/Determinism/InverseTrigTests.cs')
& "$probeSdk/dotnet.exe" "$probeSdk/sdk/10.0.401/Roslyn/bincore/csc.dll" @probeArgs
if ($LASTEXITCODE -ne 0) { throw 'Numerical probe compilation failed' }
foreach ($probeDependency in @($probeAssert, $probeCore, $probeCommon)) {
    [void][Reflection.Assembly]::LoadFrom((Join-Path (Get-Location) $probeDependency))
}
$probeAssembly = [Reflection.Assembly]::LoadFrom($probeOutput)
$probeType = $probeAssembly.GetType('NEngine.Kernel.Tests.Determinism.InverseTrigTests')
$probeTests = [Activator]::CreateInstance($probeType)
$probeFlags = [Reflection.BindingFlags]::Public -bor [Reflection.BindingFlags]::Instance -bor
    [Reflection.BindingFlags]::DeclaredOnly
$probeMethods = $probeType.GetMethods($probeFlags) | Sort-Object Name
$probeCount = 0
foreach ($probeMethod in $probeMethods) {
    Write-Output "RUN $($probeMethod.Name)"
    [void]$probeMethod.Invoke($probeTests, $null)
    $probeCount++
}
Write-Output "Supplementary assertions passed: $probeCount; SDK=$probeVersion"
