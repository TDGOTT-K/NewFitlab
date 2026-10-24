$ErrorActionPreference = 'Stop'
$probeRoot = 'D:/AI/Temp/newfitlab-785-issue840-admission-cycles'
$probeEvidence = Join-Path $probeRoot '.cache/issue840'
$probeRaw = Join-Path $probeEvidence 'raw'
if (Test-Path -LiteralPath $probeRaw) { throw 'One declared application attempt only; no replacement.' }
[void](New-Item -ItemType Directory -Path $probeRaw)
$probeTemporary = Join-Path $probeRaw 'app-temporary'
$probeProvenance = Join-Path $probeRaw 'provenance'
[void](New-Item -ItemType Directory -Path $probeTemporary)
[void](New-Item -ItemType Directory -Path $probeProvenance)
$env:DOTNET_ROOT = 'D:/AI/ar/_work/_tool/newfitlab/dotnet-10.0.401'
$env:NENGINE_STATIC = 'D:/AI/Workspaces/NewFitlab/.cache/static/current.bin'
$env:NENGINE_BENCHMARK_DIAGNOSTICS = '1'
$env:NENGINE_THREAD_CYCLE_PROBE = '1'
$env:NENGINE_CYCLE_PROVENANCE_DIR = $probeProvenance
$env:TEMP = $probeTemporary
$env:TMP = $probeTemporary
$probeDotnet = Join-Path $env:DOTNET_ROOT 'dotnet.exe'
$probeDriver = Join-Path $probeEvidence 'driver/bin/Release/net10.0/Driver.dll'
$probeStarted = [DateTime]::UtcNow
$probeElapsed = [Diagnostics.Stopwatch]::StartNew()
Write-Output ([ordered]@{
    kind = 'one-original-invocation'; startedUtc = $probeStarted; deadlineUtc = $probeStarted.AddMinutes(8)
    maxNewEvidenceBytes = 268435456; main = '1af3995fce53fea5f5a01ebf695caf94c686aba9'
    source = (git -C $probeRoot rev-parse HEAD); cwd = $probeRoot; dotnet = $probeDotnet
    environment = @{
        DOTNET_ROOT = $env:DOTNET_ROOT; NENGINE_STATIC = $env:NENGINE_STATIC
        NENGINE_BENCHMARK_DIAGNOSTICS = $env:NENGINE_BENCHMARK_DIAGNOSTICS
        NENGINE_THREAD_CYCLE_PROBE = $env:NENGINE_THREAD_CYCLE_PROBE
        NENGINE_CYCLE_PROVENANCE_DIR = $env:NENGINE_CYCLE_PROVENANCE_DIR; TEMP = $env:TEMP; TMP = $env:TMP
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
} | ConvertTo-Json -Compress)
$probeProcess.Dispose()
exit $probeExit
