using System.Diagnostics;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class RuntimeDiagnosticsTests
{
    [Fact]
    public async Task TraceScopePreservesFailuresAndEnvironmentAndCapturesManagedChildren()
    {
        var start = new ProcessStartInfo("pwsh")
        {
            WorkingDirectory = Path.GetFullPath("../../../../..", AppContext.BaseDirectory),
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
        };
        start.ArgumentList.Add("-NoProfile");
        start.ArgumentList.Add("-Command");
        start.ArgumentList.Add("""
            $ErrorActionPreference='Stop'
            . ./tools/runtime-diagnostics.ps1
            $scratch=[IO.Directory]::CreateTempSubdirectory('runtime-diagnostics-')
            try {
              $env:NENGINE_DIAGNOSTICS_DIR=$scratch.FullName
              $env:NENGINE_BENCHMARK_DIAGNOSTICS='1'
              $env:DOTNET_EnableEventPipe=$null
              $env:DOTNET_EventPipeConfig='original'
              $env:NENGINE_TRACE_STAGE=$null
              Invoke-RuntimeDiagnostics 'ci-test' { if ($env:DOTNET_EnableEventPipe) { throw 'Broad trace.' } }
              $env:NENGINE_TRACE_STAGE='child'
              Invoke-RuntimeDiagnostics 'child' {
                & (Join-Path $env:DOTNET_ROOT 'dotnet.exe') `
                  tools/NEngine.DataTool/bin/Release/net10.0/NEngine.DataTool.dll invalid 2>$null
              }
              if ($LASTEXITCODE -ne 2) { throw 'Native failure was hidden.' }
              if ($env:DOTNET_EnableEventPipe -or $env:DOTNET_EventPipeConfig -ne 'original') {
                throw 'Leaked settings.'
              }
              $traces=@(Get-ChildItem $scratch.FullName -Filter '*.nettrace')
              if ($traces.Count -ne 1 -or $traces[0].Length -lt 100) { throw 'Managed child trace missing.' }
              $env:NENGINE_TRACE_STAGE='throw'
              try { Invoke-RuntimeDiagnostics 'throw' { throw 'expected' } } catch {
                if ($_.ToString() -ne 'expected') { throw }
              }
              if ($env:DOTNET_EnableEventPipe -or $env:DOTNET_EventPipeConfig -ne 'original') { throw 'Scope leak.' }
              $env:NENGINE_BENCHMARK_DIAGNOSTICS=$null
              Invoke-RuntimeDiagnostics 'disabled' { if ($env:DOTNET_EnableEventPipe) { throw 'Unexpected tracing.' } }
              if (@(Get-ChildItem $scratch.FullName -Filter '*.json').Count -ne 2) { throw 'Wrong trace scopes.' }
            } finally { $scratch.Delete($true) }
            exit 0
            """);
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var error = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        AssertChildSucceeded(process.ExitCode, await output, await error);
    }

    [Theory]
    [InlineData(""), InlineData("allowed stdout\nλ")]
    public void Child_success_requires_only_zero_exit_and_empty_stderr(string stdout)
        => AssertChildSucceeded(0, stdout, "");

    [Theory]
    [InlineData(0, "long"), InlineData(0, " "), InlineData(7, ""), InlineData(7, "long")]
    public void Child_failure_retains_complete_output_and_exit(int exitCode, string error)
    {
        var stdout = $"stdout head\n{new string('x', 131072)}\nstdout tail:λ";
        var stderr = error == "long" ? $"stderr head\n{new string('y', 131072)}\nstderr tail:界" : error;
        var failure = Assert.Throws<Xunit.Sdk.TrueException>(() => AssertChildSucceeded(exitCode, stdout, stderr));
        Assert.Contains($"Child exit code: {exitCode}\nstdout:\n{stdout}\nstderr:\n{stderr}", failure.Message);
    }

    private static void AssertChildSucceeded(int exitCode, string stdout, string stderr)
        => Assert.True(exitCode == 0 && stderr.Length == 0,
            $"Child exit code: {exitCode}\nstdout:\n{stdout}\nstderr:\n{stderr}");
}
