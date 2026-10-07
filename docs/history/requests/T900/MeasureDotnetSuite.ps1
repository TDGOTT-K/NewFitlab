param([Parameter(Mandatory)][string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
$measureRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../../..')).Path
$measureOutput = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $measureOutput) { throw 'Use a new diagnostic output directory.' }
New-Item -ItemType Directory -Path $measureOutput | Out-Null
$measureSdk = 'D:/AI/GPT6/N号引擎-维护-0.201-r45/.tools/dotnet/dotnet.exe'
$measureVersion = (& $measureSdk --version).Trim()
if ($measureVersion -ne (Get-Content "$measureRoot/global.json" | ConvertFrom-Json).sdk.version) {
    throw 'SDK mismatch.'
}
$measureStart = [DateTime]::UtcNow
$measureWatch = [Diagnostics.Stopwatch]::StartNew()
$measureInfo = [Diagnostics.ProcessStartInfo]::new($measureSdk)
$measureInfo.WorkingDirectory = $measureRoot
$measureInfo.UseShellExecute = $false
$measureInfo.CreateNoWindow = $true
$measureInfo.RedirectStandardOutput = $true
$measureInfo.RedirectStandardError = $true
foreach ($measureArg in @('test', 'NEngine.slnx', '-c', 'Release', '-m:1', '--no-build', '--no-restore',
    '--nologo', '-v:minimal', '--logger', 'trx', '--results-directory', $measureOutput)) {
    $measureInfo.ArgumentList.Add($measureArg)
}
$measureProcess = [Diagnostics.Process]::Start($measureInfo)
$measureStdout = $measureProcess.StandardOutput.ReadToEndAsync()
$measureStderr = $measureProcess.StandardError.ReadToEndAsync()
while (!$measureProcess.WaitForExit(1000) -and $measureWatch.Elapsed.TotalSeconds -lt 480) { }
$measureTimedOut = !$measureProcess.HasExited
if ($measureTimedOut) { $measureProcess.Kill($true); $measureProcess.WaitForExit() }
$measureWatch.Stop()
[IO.File]::WriteAllText((Join-Path $measureOutput 'output.log'), $measureStdout.Result + $measureStderr.Result)
$measureTests = @()
foreach ($measureTrx in Get-ChildItem -LiteralPath $measureOutput -Filter '*.trx') {
    [xml]$measureXml = Get-Content -LiteralPath $measureTrx.FullName -Raw
    foreach ($measureTest in $measureXml.TestRun.Results.UnitTestResult) {
        $measureTests += [ordered]@{ name = $measureTest.testName; outcome = $measureTest.outcome
            seconds = [TimeSpan]::Parse($measureTest.duration).TotalSeconds }
    }
}
$measureRecord = [ordered]@{
    diagnosticOnly = $true; head = (git -C $measureRoot rev-parse HEAD); sdk = $measureVersion
    startedUtc = $measureStart.ToString('o'); finishedUtc = [DateTime]::UtcNow.ToString('o')
    command = @($measureSdk) + @($measureInfo.ArgumentList)
    exitCode = $measureProcess.ExitCode; timedOut = $measureTimedOut
    wallSeconds = $measureWatch.Elapsed.TotalSeconds; total = $measureTests.Count
    passed = @($measureTests | Where-Object outcome -eq 'Passed').Count
    slowestTests = @($measureTests | Sort-Object { $_['seconds'] } -Descending | Select-Object -First 12)
}
$measureRecord | ConvertTo-Json -Depth 6 |
    Set-Content -LiteralPath (Join-Path $measureOutput 'measurement.json') -Encoding utf8
$measureRecord | ConvertTo-Json -Depth 6
$measureProcess.Dispose()
if ($measureTimedOut -or $measureRecord.exitCode -ne 0) { exit 1 }
& python (Join-Path $measureRoot 'tools/check_trx.py') $measureOutput
exit $LASTEXITCODE
