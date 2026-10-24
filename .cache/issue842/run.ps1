$ErrorActionPreference = 'Stop'
$probeRoot = 'D:/AI/Temp/newfitlab-785-issue842-admission-cycles'
$probeEvidence = Join-Path $probeRoot '.cache/issue842'
$probeRaw = Join-Path $probeEvidence 'raw'
$probeStatic = 'D:/AI/Temp/newfitlab-785-issue841-private-static/.cache/static/3503375.bin'
$probeStaticHash = '9DE8D06CBB2FCD623704B2A4120FFB358CAB08B34A402BD66A3658B2951650E0'
$probeDotnet = 'D:/AI/ar/_work/_tool/newfitlab/dotnet-10.0.401/dotnet.exe'
$probeDriver = Join-Path $probeEvidence 'driver/bin/Release/net10.0/Driver.dll'
$probePreflight = Get-Content -LiteralPath (Join-Path $probeEvidence 'preflight.original.json') -Raw |
    ConvertFrom-Json
if (-not $probePreflight.accepted) { throw 'Actual measured-reader preflight must succeed before invocation.' }
if ((Get-FileHash -LiteralPath $probeStatic -Algorithm SHA256).Hash -cne $probeStaticHash) {
    throw 'Read-only private cache identity changed; stop without application invocation.'
}
if (Test-Path -LiteralPath $probeRaw) { throw 'Exactly one declared application attempt; no replacement.' }
[void](New-Item -ItemType Directory -Path $probeRaw)
$probeTemporary = Join-Path $probeRaw 'app-temporary'
$probeProvenance = Join-Path $probeRaw 'provenance'
[void](New-Item -ItemType Directory -Path $probeTemporary)
[void](New-Item -ItemType Directory -Path $probeProvenance)
$probeChildEnvironment = [ordered]@{
    DOTNET_ROOT = 'D:/AI/ar/_work/_tool/newfitlab/dotnet-10.0.401'
    NENGINE_STATIC = $probeStatic
    NENGINE_BENCHMARK_DIAGNOSTICS = '1'
    NENGINE_THREAD_CYCLE_PROBE = '1'
    NENGINE_CYCLE_PROVENANCE_DIR = $probeProvenance
    TEMP = $probeTemporary; TMP = $probeTemporary
}
$probeStarted = [DateTime]::UtcNow
$probeElapsed = [Diagnostics.Stopwatch]::StartNew()
Write-Output ([ordered]@{
    kind = 'one-original-invocation'; startedUtc = $probeStarted; deadlineUtc = $probeStarted.AddMinutes(8)
    maxNewEvidenceBytes = 268435456; main = '1af3995fce53fea5f5a01ebf695caf94c686aba9'
    source = (git -C $probeRoot rev-parse HEAD); cwd = $probeRoot; dotnet = $probeDotnet
    childEnvironment = $probeChildEnvironment; inheritedGcEnvironment = @{
        DOTNET_gcConcurrent = $env:DOTNET_gcConcurrent; COMPlus_gcConcurrent = $env:COMPlus_gcConcurrent
        DOTNET_GCLatencyMode = $env:DOTNET_GCLatencyMode; DOTNET_GCServer = $env:DOTNET_GCServer
    }
} | ConvertTo-Json -Depth 5 -Compress)
$probeStartInfo = [Diagnostics.ProcessStartInfo]::new($probeDotnet)
$probeStartInfo.ArgumentList.Add($probeDriver)
$probeStartInfo.WorkingDirectory = $probeRoot
$probeStartInfo.UseShellExecute = $false
$probeStartInfo.CreateNoWindow = $true
$probeStartInfo.RedirectStandardOutput = $true
$probeStartInfo.RedirectStandardError = $true
foreach ($probeEntry in $probeChildEnvironment.GetEnumerator()) {
    $probeStartInfo.Environment[$probeEntry.Key] = $probeEntry.Value
}
$probeOutputPath = Join-Path $probeRaw 'original-initial10-direct-unforced.stdout.original.jsonl'
$probeErrorPath = Join-Path $probeRaw 'original-initial10-direct-unforced.stderr.original.log'
$probeOutput = [IO.File]::Open($probeOutputPath, [IO.FileMode]::CreateNew)
$probeErrors = [IO.File]::Open($probeErrorPath, [IO.FileMode]::CreateNew)
$probeProcess = [Diagnostics.Process]::Start($probeStartInfo)
$probeOutputTask = $probeProcess.StandardOutput.BaseStream.CopyToAsync($probeOutput)
$probeErrorTask = $probeProcess.StandardError.BaseStream.CopyToAsync($probeErrors)
$probeCapped = $false
while (-not $probeProcess.WaitForExit(100)) {
    $probeBytes = (Get-ChildItem -LiteralPath $probeRaw -File -Recurse |
        Measure-Object -Property Length -Sum).Sum
    if ($probeElapsed.Elapsed.TotalMinutes -ge 8 -or $probeBytes -ge 268435456) {
        $probeCapped = $true
        $probeProcess.Kill($true)
        $probeProcess.WaitForExit()
        break
    }
}
[void]$probeOutputTask.GetAwaiter().GetResult()
[void]$probeErrorTask.GetAwaiter().GetResult()
$probeOutput.Dispose()
$probeErrors.Dispose()
$probeExit = $probeProcess.ExitCode
Write-Output ([ordered]@{
    kind = 'one-invocation-result'; pid = $probeProcess.Id; assembly = $probeDriver
    startedUtc = $probeStarted; endedUtc = [DateTime]::UtcNow; elapsedSeconds = $probeElapsed.Elapsed.TotalSeconds
    exitCode = $probeExit; capped = $probeCapped; stdout = $probeOutputPath; stderr = $probeErrorPath
    rawBytes = (Get-ChildItem -LiteralPath $probeRaw -File -Recurse | Measure-Object Length -Sum).Sum
    stdoutSha256 = (Get-FileHash -LiteralPath $probeOutputPath -Algorithm SHA256).Hash
    stderrSha256 = (Get-FileHash -LiteralPath $probeErrorPath -Algorithm SHA256).Hash
    staticSha256After = (Get-FileHash -LiteralPath $probeStatic -Algorithm SHA256).Hash
} | ConvertTo-Json -Compress)
$probeProcess.Dispose()
exit $probeExit
