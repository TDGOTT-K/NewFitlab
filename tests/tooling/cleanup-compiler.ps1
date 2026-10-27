# These real compiler/locked-file controls are called only by the CI deletion-bearing fixture.
. (Join-Path $PSScriptRoot '../../tools/ci-compiler.ps1')
function Start-FixtureCompiler([string]$Temporary) {
  $compiler = Get-CiRunCompiler $Temporary
  $source = Join-Path $Temporary 'compiler-fixture'
  $null = New-Item -ItemType Directory -Path $source -Force
  $project = Join-Path $source 'Fixture.csproj'
  [IO.File]::WriteAllText($project, '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>' +
    '<TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>')
  [IO.File]::WriteAllText((Join-Path $source 'Fixture.cs'), 'public sealed class Fixture { }')
  $start = [Diagnostics.ProcessStartInfo]::new($compiler.Dotnet)
  $start.UseShellExecute = $false
  $start.CreateNoWindow = $true
  $start.Environment['TEMP'] = $compiler.Temporary
  $start.Environment['TMP'] = $compiler.Temporary
  foreach ($arg in @('build', $project, '-m:1', '-nr:false', '--nologo', '-v:q',
    '-p:UseSharedCompilation=true', "-p:SharedCompilationId=$($compiler.Pipe)", "-p:RestoreSources=$source")) {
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
