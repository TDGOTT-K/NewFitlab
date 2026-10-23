using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Host.Fitting;

namespace NEngine.Engine.Tests;

internal sealed class McpStdioClient : IAsyncDisposable
{
    private readonly Process process;
    private int nextId;

    internal McpStdioClient(string? admissionDiagnostics = null)
    {
        var root = ScenarioStdioClient.Root;
        var start = new ProcessStartInfo(Path.Combine(Environment.GetEnvironmentVariable("DOTNET_ROOT")!,
            OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet"))
        {
            WorkingDirectory = root,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        start.ArgumentList.Add(Path.Combine(root, "src/NEngine.Cli/bin/Release/net10.0/NEngine.Cli.dll"));
        start.ArgumentList.Add("mcp");
        start.ArgumentList.Add("--stdio");
        if (admissionDiagnostics is not null)
            start.Environment["NENGINE_ADMISSION_DIAGNOSTICS_FILE"] = admissionDiagnostics;
        process = Process.Start(start)!;
    }

    internal async Task<JsonNode> Query(string method, object parameters)
    {
        var id = ++nextId;
        await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new
        { jsonrpc = "2.0", id, method, @params = parameters }, FitEvalContract.Json));
        await process.StandardInput.FlushAsync();
        var line = await process.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(30));
        var response = JsonNode.Parse(line!)!;
        Xunit.Assert.Equal(id, response["id"]!.GetValue<int>());
        return response;
    }

    internal async Task Notify(string method)
    {
        await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new { jsonrpc = "2.0", method }));
        await process.StandardInput.FlushAsync();
    }

    internal async Task<JsonNode> Tool(string name, object arguments)
        => (await Query("tools/call", new { name, arguments }))["result"]!;

    public async ValueTask DisposeAsync()
    {
        process.StandardInput.Close();
        try
        {
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(30));
            Xunit.Assert.Equal(0, process.ExitCode);
            Xunit.Assert.Equal("", await process.StandardError.ReadToEndAsync());
        }
        finally
        {
            if (!process.HasExited) process.Kill(true);
            process.Dispose();
        }
    }
}
