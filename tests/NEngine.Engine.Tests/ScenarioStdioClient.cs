using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using NEngine.Host.Fitting;

namespace NEngine.Engine.Tests;

internal sealed class ScenarioStdioClient : IAsyncDisposable
{
    private readonly Process? process;
    private readonly Task<string>? stderr;
    private readonly TextWriter input;
    private readonly Task? server;
    private readonly ChannelReader<string>? lines;
    private readonly Dictionary<int, JsonNode> replies = [];
    private int nextId;
    internal List<int> ArrivalOrder { get; } = [];
    internal static string Root
    {
        get
        {
            var root = new DirectoryInfo(AppContext.BaseDirectory);
            while (!File.Exists(Path.Combine(root.FullName, "NEngine.slnx"))) root = root.Parent!;
            return root.FullName;
        }
    }

    internal ScenarioStdioClient(FittingRpcServer? host = null, string? admissionDiagnostics = null,
        string mode = "serve", NEngine.Mcp.McpServer? mcp = null)
    {
        if (host is not null || mcp is not null)
        {
            var requests = Channel.CreateUnbounded<string>();
            var responses = Channel.CreateUnbounded<string>();
            input = new Writer(requests.Writer); lines = responses.Reader;
            var reader = new Reader(requests.Reader); var writer = new Writer(responses.Writer);
            server = mcp is null ? host!.RunAsync(reader, writer) : mcp.RunAsync(reader, writer);
            return;
        }
        var start = new ProcessStartInfo(Path.Combine(Environment.GetEnvironmentVariable("DOTNET_ROOT")!,
            OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet"))
        {
            WorkingDirectory = Root, RedirectStandardInput = true, RedirectStandardOutput = true,
            RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
        };
        start.ArgumentList.Add(Path.Combine(Root, "src/NEngine.Cli/bin/Release/net10.0/NEngine.Cli.dll"));
        start.ArgumentList.Add(mode); start.ArgumentList.Add("--stdio");
        if (admissionDiagnostics is not null)
            start.Environment["NENGINE_ADMISSION_DIAGNOSTICS_FILE"] = admissionDiagnostics;
        process = Process.Start(start)!; input = process.StandardInput;
        stderr = process.StandardError.ReadToEndAsync();
    }

    internal ScenarioStdioClient(Process child)
    {
        process = child; input = process.StandardInput;
        stderr = process.StandardError.ReadToEndAsync();
    }

    internal async Task<int> Send(string method, object parameters)
    {
        var id = ++nextId;
        await input.WriteLineAsync(JsonSerializer.Serialize(new { jsonrpc = "2.0", id, method,
            @params = parameters }, FitEvalContract.Json));
        await input.FlushAsync();
        return id;
    }

    internal async Task Notify(string method)
    {
        await input.WriteLineAsync(JsonSerializer.Serialize(new { jsonrpc = "2.0", method }));
        await input.FlushAsync();
    }

    internal async Task<JsonNode> Receive(int id)
    {
        while (!replies.ContainsKey(id))
        {
            var line = process is null ? await lines!.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(30))
                : await process.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(30));
            var reply = JsonNode.Parse(line!)!;
            var receivedId = reply["id"]!.GetValue<int>();
            ArrivalOrder.Add(receivedId);
            replies.Add(receivedId, reply);
        }
        var value = replies[id]; replies.Remove(id); return value;
    }

    internal async Task<JsonNode> Query(string method, object parameters)
        => await Receive(await Send(method, parameters));

    public async ValueTask DisposeAsync()
    {
        input.Close();
        if (server is not null) await server.WaitAsync(TimeSpan.FromSeconds(30));
        if (process is null) return;
        try
        {
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(30));
            var error = await stderr!;
            Xunit.Assert.True(process.ExitCode == 0, $"Child exit code: {process.ExitCode}\nstderr:\n{error}");
            Xunit.Assert.Equal("", error);
        }
        finally { if (!process.HasExited) process.Kill(true); process.Dispose(); }
    }

    private sealed class Reader(ChannelReader<string> channel) : TextReader
    {
        public override async ValueTask<string?> ReadLineAsync(CancellationToken cancellationToken)
            => await channel.WaitToReadAsync(cancellationToken) ? await channel.ReadAsync(cancellationToken) : null;
    }
    private sealed class Writer(ChannelWriter<string> channel) : TextWriter
    {
        public override System.Text.Encoding Encoding => System.Text.Encoding.UTF8;
        public override void WriteLine(string? value) => channel.TryWrite(value!);
        // The channel exposes the line before Flush returns, as a pipe can; widen that delivery window.
        public override void Flush() => Thread.Sleep(10);
        protected override void Dispose(bool disposing) { channel.TryComplete(); base.Dispose(disposing); }
    }
}

internal sealed class ChildAdmissionFile : IDisposable
{
    internal string Path { get; } = System.IO.Path.GetTempPath() + Guid.NewGuid() + ".admission.jsonl";
    internal JsonNode Read(string sessionId, JsonNode step) => (File.Exists(Path) ? File.ReadLines(Path)
        .Select(line => JsonNode.Parse(line)!).LastOrDefault(n => n["sessionId"]!.GetValue<string>() == sessionId
            && new[] { "opId", "revision", "tick" }.All(key => JsonNode.DeepEquals(n[key], step[key]))) : null)
        ?? new JsonObject { ["status"] = "NOTCAPTURED", ["reason"] = "no-matching-child-export" };
    public void Dispose() => File.Delete(Path);
}
