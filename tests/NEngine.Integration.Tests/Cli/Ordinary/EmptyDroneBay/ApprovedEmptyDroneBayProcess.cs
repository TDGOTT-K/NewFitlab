using System.Diagnostics;
using System.Text.Json;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.Cli.Ordinary.EmptyDroneBay;

internal sealed record ApprovedEmptyDroneBayProcessResult(int ExitCode, byte[] Output, byte[] Error);

internal static class ApprovedEmptyDroneBayProcess
{
    internal static async Task<ApprovedEmptyDroneBayProcessResult> Run(string caseId, params string[] arguments)
    {
        var sdk = Assert.IsType<string>(Environment.GetEnvironmentVariable("DOTNET_ROOT"));
        var executable = Path.Combine(sdk, OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet");
        var dll = Path.Combine(StaticDataFixture.Root, "src/NEngine.Cli/bin/Release/net10.0/NEngine.Cli.dll");
        Assert.True(File.Exists(executable)); Assert.True(File.Exists(dll));
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
            CreateNoWindow = true, WorkingDirectory = StaticDataFixture.Root,
        };
        start.ArgumentList.Add(dll);
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        var directory = Path.Combine(StaticDataFixture.Root, "docs/requests/T176/testing/approved-process", caseId,
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var executableSha256 = ApprovedHash(executable); var dllSha256 = ApprovedHash(dll);
        using var process = System.Diagnostics.Process.Start(start)!;
        using var stdout = new MemoryStream(); using var stderr = new MemoryStream();
        // Both streams are binary from first byte to persisted byte; no text decoding/re-encoding occurs.
        var outputCopy = process.StandardOutput.BaseStream.CopyToAsync(stdout);
        var errorCopy = process.StandardError.BaseStream.CopyToAsync(stderr);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var timedOut = false;
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException)
        {
            timedOut = true; process.Kill(entireProcessTree: true); await process.WaitForExitAsync();
        }
        await Task.WhenAll(outputCopy, errorCopy);
        var output = stdout.ToArray(); var error = stderr.ToArray();
        File.WriteAllBytes(Path.Combine(directory, "stdout.bin"), output);
        File.WriteAllBytes(Path.Combine(directory, "stderr.bin"), error);
        File.WriteAllBytes(Path.Combine(directory, "process.json"), JsonSerializer.SerializeToUtf8Bytes(new
        {
            schema = 1, executable, executableSha256, dll, dllSha256, arguments, process.Id,
            exitCode = process.ExitCode, timedOut, stdoutBytes = output.Length, stderrBytes = error.Length,
            stdoutSha256 = StaticDataFixture.Hash(output), stderrSha256 = StaticDataFixture.Hash(error),
        }));
        Assert.Equal(executableSha256, ApprovedHash(executable)); Assert.Equal(dllSha256, ApprovedHash(dll));
        Assert.Equal(output, File.ReadAllBytes(Path.Combine(directory, "stdout.bin")));
        Assert.Equal(error, File.ReadAllBytes(Path.Combine(directory, "stderr.bin")));
        Assert.False(timedOut, "CLI exceeded its process budget; raw bytes preserved in " + directory);
        return new(process.ExitCode, output, error);
    }

    private static string ApprovedHash(string path)
    {
        using var file = File.OpenRead(path);
        return Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(file));
    }
}
