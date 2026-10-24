$ErrorActionPreference = 'Stop'
$loadRoot = 'D:/AI/Temp/newfitlab-785-issue842-admission-cycles'
$loadEvidence = Join-Path $loadRoot '.cache/issue842'
$loadDirectory = Join-Path $loadEvidence 'preflight'
if (Test-Path -LiteralPath $loadDirectory) { throw 'Keep original preflight; no replacement.' }
[void](New-Item -ItemType Directory -Path $loadDirectory)
$loadProvenance = Join-Path $loadDirectory 'provenance'
[void](New-Item -ItemType Directory -Path $loadProvenance)
$loadStatic = 'D:/AI/Temp/newfitlab-785-issue841-private-static/.cache/static/3503375.bin'
$loadExpectedStatic = '9DE8D06CBB2FCD623704B2A4120FFB358CAB08B34A402BD66A3658B2951650E0'
$loadDotnet = 'D:/AI/ar/_work/_tool/newfitlab/dotnet-10.0.401/dotnet.exe'
$loadCli = Join-Path $loadRoot 'src/NEngine.Cli/bin/Release/net10.0/NEngine.Cli.dll'
$loadTool = Join-Path $loadRoot 'tools/NEngine.DataTool/bin/Release/net10.0/NEngine.DataTool.dll'
$loadDataPaths = @(
    'src/NEngine.Cli/bin/Release/net10.0/NEngine.Data.dll'
    'tools/NEngine.DataTool/bin/Release/net10.0/NEngine.Data.dll'
    '.cache/issue842/driver/bin/Release/net10.0/NEngine.Data.dll'
) | ForEach-Object { Join-Path $loadRoot $_ }
$loadDataIdentities = @($loadDataPaths | ForEach-Object {
    [ordered]@{ path = $_; sha256 = (Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash }
})
if (@($loadDataIdentities.sha256 | Select-Object -Unique).Count -ne 1) {
    throw 'Measured CLI/driver/current DataTool reader binaries differ; stop.'
}
$loadStaticBefore = (Get-FileHash -LiteralPath $loadStatic -Algorithm SHA256).Hash
if ($loadStaticBefore -cne $loadExpectedStatic) { throw 'Private841 cache changed; stop.' }

function Invoke-LoadOnly([string]$name, [string]$assembly, [string[]]$arguments) {
    $loadInfo = [Diagnostics.ProcessStartInfo]::new($loadDotnet)
    $loadInfo.ArgumentList.Add($assembly)
    foreach ($loadArgument in $arguments) { $loadInfo.ArgumentList.Add($loadArgument) }
    $loadInfo.WorkingDirectory = $loadRoot
    $loadInfo.UseShellExecute = $false
    $loadInfo.CreateNoWindow = $true
    $loadInfo.RedirectStandardInput = $true
    $loadInfo.RedirectStandardOutput = $true
    $loadInfo.RedirectStandardError = $true
    $loadInfo.Environment['DOTNET_ROOT'] = 'D:/AI/ar/_work/_tool/newfitlab/dotnet-10.0.401'
    $loadInfo.Environment['NENGINE_STATIC'] = $loadStatic
    $loadInfo.Environment['NENGINE_CYCLE_PROVENANCE_DIR'] = $loadProvenance
    $loadInfo.Environment['NENGINE_THREAD_CYCLE_PROBE'] = '1'
    $loadInfo.Environment['NENGINE_BENCHMARK_DIAGNOSTICS'] = '1'
    $loadProcess = [Diagnostics.Process]::Start($loadInfo)
    $loadProcess.StandardInput.Close()
    $loadOutput = $loadProcess.StandardOutput.ReadToEndAsync()
    $loadError = $loadProcess.StandardError.ReadToEndAsync()
    $loadCapped = -not $loadProcess.WaitForExit(30000)
    if ($loadCapped) { $loadProcess.Kill($true); $loadProcess.WaitForExit() }
    $loadResult = [ordered]@{
        name = $name; command = @($loadDotnet) + @($loadInfo.ArgumentList); stdin = 'EOF; zero requests'
        pid = $loadProcess.Id; exitCode = $loadProcess.ExitCode; capped = $loadCapped
        childNengineStatic = $loadStatic; stdout = $loadOutput.GetAwaiter().GetResult()
        stderr = $loadError.GetAwaiter().GetResult()
    }
    $loadResult | ConvertTo-Json -Depth 4 | Tee-Object -FilePath (Join-Path $loadDirectory ($name + '.original.json')) |
        Out-Host
    $loadProcess.Dispose()
    if ($loadResult.exitCode -ne 0 -or $loadResult.stderr -ne '' -or $loadCapped) {
        throw 'Current measured-reader setup failure: no application invocation.'
    }
    return $loadResult
}

$loadToolResult = Invoke-LoadOnly 'current-datatool-validation' $loadTool @(
    'validate', '3503375', 'ae0c9a8f2b695f3d425fa32db3f6087e6c8e7094e016d9c7f78b147a30a182d2')
$loadCliResult = Invoke-LoadOnly 'actual-measured-cli-eof' $loadCli @('serve', '--stdio')
$loadLoaded = Get-Content -LiteralPath (Join-Path $loadProvenance ($loadCliResult.pid.ToString() + '.exit.json')) |
    ConvertFrom-Json
$loadActualData = @($loadLoaded.modules | Where-Object { $_.path -ceq $loadDataPaths[0] })
if ($loadActualData.Count -ne 1 -or $loadActualData[0].sha256 -ine $loadDataIdentities[0].sha256) {
    throw 'Actual measured CLI reader identity not confirmed; no application invocation.'
}
$loadStaticAfter = (Get-FileHash -LiteralPath $loadStatic -Algorithm SHA256).Hash
if ($loadStaticAfter -cne $loadStaticBefore) { throw 'Read-only private input changed; stop.' }
[ordered]@{
    accepted = $true; main = '1af3995fce53fea5f5a01ebf695caf94c686aba9'; source = (git -C $loadRoot rev-parse HEAD)
    staticPath = $loadStatic; staticSha256Before = $loadStaticBefore; staticSha256After = $loadStaticAfter
    readerIdentities = $loadDataIdentities; actualLoadedReader = $loadActualData[0]
    actualCli = $loadCliResult; currentDataTool = $loadToolResult
} | ConvertTo-Json -Depth 6 | Tee-Object -FilePath (Join-Path $loadEvidence 'preflight.original.json')
