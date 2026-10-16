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
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true,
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
        var error = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        Assert.Equal("", await error);
        Assert.Equal(0, process.ExitCode);
    }
}
