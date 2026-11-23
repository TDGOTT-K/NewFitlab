# These real compiler/locked-file controls are called only by the CI deletion-bearing fixture.
. (Join-Path $PSScriptRoot '../../tools/ci-compiler.ps1')
function Start-FixtureCompiler([string]$Temporary) {
  $compiler = Get-CiRunCompiler $Temporary
  $source = Join-Path $Temporary 'compiler-fixture'
  $null = New-Item -ItemType Directory -Path $source -Force
  [IO.File]::WriteAllText((Join-Path $source 'Fixture.cs'), 'public sealed class Fixture { }')
  $sdk = Split-Path (Split-Path (Split-Path $compiler.Compiler))
  $analyzers = Join-Path $sdk 'Sdks/Microsoft.NET.Sdk/analyzers'
  # Only compiler/analyzer lifetime is under test: no project evaluation or package restore is needed.
  $start = [Diagnostics.ProcessStartInfo]::new($compiler.Dotnet)
  $start.UseShellExecute = $false; $start.CreateNoWindow = $true
  # Roslyn derives its server's runtime root from this host, not the invoking dotnet executable.
  $start.Environment['DOTNET_HOST_PATH'] = $compiler.Dotnet
  $start.Environment['TEMP'] = $compiler.Temporary; $start.Environment['TMP'] = $compiler.Temporary
  foreach ($arg in @('exec', (Join-Path (Split-Path $compiler.Compiler) 'csc.dll'),
    '/noconfig', '/nologo', '/target:library', '/warnaserror+', "/shared:$($compiler.Pipe)",
    "/reference:$([object].Assembly.Location)", "/out:$(Join-Path $source 'Fixture.dll')",
    "/analyzer:$analyzers/Microsoft.CodeAnalysis.NetAnalyzers.dll",
    "/analyzer:$analyzers/Microsoft.CodeAnalysis.CSharp.NetAnalyzers.dll", (Join-Path $source 'Fixture.cs'))) {
    $start.ArgumentList.Add($arg)
  }
  $process = [Diagnostics.Process]::Start($start)
  try {
    if (!$process.WaitForExit(30000) -or $process.ExitCode -ne 0) { throw 'Fixture compilation failed.' }
  } finally { $process.Dispose() }
  return $compiler
}
function Test-FixtureCompilerLock([string]$Temporary) {
  foreach ($file in Get-ChildItem -LiteralPath (Join-Path $Temporary 'VBCSCompiler') -Recurse -File -Filter '*.dll') {
    try {
      $stream = [IO.File]::Open($file.FullName, 'Open', 'ReadWrite', 'None')
      $stream.Dispose()
    } catch [IO.IOException] { return $true }
  }
  return $false
}
