using System.Diagnostics;
using System.Text;
using System.Text.Json;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.Cli.Ordinary.EmptyDroneBay;

internal sealed record EmptyDroneBayProcessResult(int ExitCode, byte[] Output, string Error);

internal static class EmptyDroneBayProcess
{
    // Preserve actual arithmetic-fault stderr; the shared helper requires empty stderr for normal exits.
    internal static async Task<EmptyDroneBayProcessResult> Run(string caseId, params string[] arguments)
    {
        var sdk = Assert.IsType<string>(Environment.GetEnvironmentVariable("DOTNET_ROOT"));
        var executable = Path.Combine(sdk, OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet");
        var dll = Path.Combine(StaticDataFixture.Root, "src/NEngine.Cli/bin/Release/net10.0/NEngine.Cli.dll");
        Assert.True(File.Exists(executable)); Assert.True(File.Exists(dll));
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
            CreateNoWindow = true, WorkingDirectory = StaticDataFixture.Root
        };
        start.ArgumentList.Add(dll);
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        var directory = Path.Combine(StaticDataFixture.Root, "docs/requests/T176/testing/process", caseId,
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        using var process = System.Diagnostics.Process.Start(start)!;
        using var stdout = new MemoryStream();
        var copy = process.StandardOutput.BaseStream.CopyToAsync(stdout);
        var stderr = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var timedOut = false;
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException)
        {
            timedOut = true; process.Kill(true); await process.WaitForExitAsync();
        }
        await copy; var output = stdout.ToArray(); var error = await stderr;
        File.WriteAllBytes(Path.Combine(directory, "stdout.bin"), output);
        File.WriteAllBytes(Path.Combine(directory, "stderr.bin"), Encoding.UTF8.GetBytes(error));
        File.WriteAllText(Path.Combine(directory, "process.json"), JsonSerializer.Serialize(new
        {
            executable, dll, arguments, exitCode = process.ExitCode, timedOut,
            stdoutSha256 = StaticDataFixture.Hash(output),
            stderrSha256 = StaticDataFixture.Hash(Encoding.UTF8.GetBytes(error))
        }));
        Assert.False(timedOut, "CLI exceeded the bounded process timeout; raw streams preserved in " + directory);
        return new(process.ExitCode, output, error);
    }
}
