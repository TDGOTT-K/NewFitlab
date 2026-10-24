using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using NEngine.Host.CombatReplay;

namespace NEngine.Engine.Tests;

internal sealed class ReplayTestFile : IDisposable
{
    internal string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
        Guid.NewGuid() + ".nfreplay.jsonl.gz");
    internal List<JsonNode> Read()
    {
        using var input = File.OpenRead(Path);
        using var gzip = new GZipStream(input, CompressionMode.Decompress);
        using var reader = new StreamReader(gzip);
        var lines = new List<JsonNode>();
        while (reader.ReadLine() is { } line) lines.Add(JsonNode.Parse(line)!);
        return lines;
    }
    internal void Write(IEnumerable<JsonNode> lines)
    {
        using var output = File.Create(Path);
        using var gzip = new GZipStream(output, CompressionLevel.Optimal);
        foreach (var line in lines)
        {
            gzip.Write(ReplayJson.Bytes(line));
            gzip.WriteByte((byte)'\n');
        }
    }
    internal void Verify()
    {
        Xunit.Assert.True(ReplayVerifier.Verify(Shared.Data, Path).Valid);
        var cli = Cli(Path);
        Xunit.Assert.True(cli.ExitCode == 0, cli.Output);
    }
    internal static (int ExitCode, string Output) Cli(string path)
    {
        var start = new ProcessStartInfo(System.IO.Path.Combine(Environment.GetEnvironmentVariable("DOTNET_ROOT")!,
            OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet"))
        {
            WorkingDirectory = ScenarioStdioClient.Root, RedirectStandardOutput = true,
            RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
        };
        start.ArgumentList.Add(System.IO.Path.Combine(ScenarioStdioClient.Root,
            "src/NEngine.Cli/bin/Release/net10.0/NEngine.Cli.dll"));
        start.ArgumentList.Add("replay"); start.ArgumentList.Add("verify"); start.ArgumentList.Add(path);
        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        Xunit.Assert.Equal("", stderr.GetAwaiter().GetResult());
        return (process.ExitCode, stdout.GetAwaiter().GetResult());
    }
    public void Dispose() => Console.WriteLine($"probe_retained_replay={Path}");
}
