# Roslyn's default Windows pipe is SDK/user-wide, not TEMP-scoped. Never shut that shared server down.
function Get-CiRunCompiler([string]$Temporary) {
  if ($env:GITHUB_JOB -notmatch '^[a-zA-Z0-9_-]+$' -or
    $env:GITHUB_RUN_ID -notmatch '^[1-9][0-9]*$' -or
    $env:GITHUB_RUN_ATTEMPT -notmatch '^[1-9][0-9]*$') { throw 'Missing exact compiler run identity.' }
  $sdk = [IO.Path]::GetFullPath($env:NENGINE_DOTNET_ROOT)
  $temporaryPath = [IO.Path]::GetFullPath($Temporary).TrimEnd('\', '/')
  $version = (Get-Content (Join-Path $PSScriptRoot '../global.json') -Raw | ConvertFrom-Json).sdk.version
  $identity = "$sdk|$temporaryPath|$env:GITHUB_JOB|$env:GITHUB_RUN_ID|$env:GITHUB_RUN_ATTEMPT".ToLowerInvariant()
  $hash = [Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($identity))
  return @{
    Dotnet = Join-Path $sdk 'dotnet.exe'
    Compiler = Join-Path $sdk "sdk/$version/Roslyn/bincore/VBCSCompiler.dll"
    Temporary = $temporaryPath
    Pipe = 'newfitlab-ci-' + [Convert]::ToHexString($hash).ToLowerInvariant()
  }
}

function Stop-CiRunCompiler([string]$Temporary) {
  $compiler = Get-CiRunCompiler $Temporary
  $start = [Diagnostics.ProcessStartInfo]::new($compiler.Dotnet)
  $start.UseShellExecute = $false
  $start.CreateNoWindow = $true
  $start.RedirectStandardOutput = $true
  $start.RedirectStandardError = $true
  $start.Environment['TEMP'] = $compiler.Temporary
  $start.Environment['TMP'] = $compiler.Temporary
  foreach ($arg in @('exec', $compiler.Compiler, '-shutdown', "-pipename:$($compiler.Pipe)")) {
    $start.ArgumentList.Add($arg)
  }
  $process = [Diagnostics.Process]::Start($start)
  try {
    $stdout = $process.StandardOutput.ReadToEndAsync()
    $stderr = $process.StandardError.ReadToEndAsync()
    # The compiler's shutdown protocol waits for the server process to exit and release analyzer mappings.
    # A stuck/nonzero client fails cleanup without force-killing any server or deleting diagnostics.
    if (!$process.WaitForExit(30000)) { throw "Run compiler shutdown timed out: $($compiler.Pipe)" }
    $output = $stdout.GetAwaiter().GetResult()
    $errorText = $stderr.GetAwaiter().GetResult()
    if ($process.ExitCode -ne 0) {
      throw "Run compiler shutdown failed ($($process.ExitCode)): $output $errorText"
    }
    Write-Output "Stopped exact run compiler: $($compiler.Pipe)"
  } finally { $process.Dispose() }
}
