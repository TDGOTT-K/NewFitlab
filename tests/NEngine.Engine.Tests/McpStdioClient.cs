using System.Text.Json.Nodes;

namespace NEngine.Engine.Tests;

internal sealed class McpStdioClient : IAsyncDisposable
{
    private readonly ScenarioStdioClient transport;

    internal McpStdioClient(string? admissionDiagnostics = null, NEngine.Mcp.McpServer? host = null)
        => transport = new(admissionDiagnostics: admissionDiagnostics, mode: "mcp", mcp: host);

    internal async Task<JsonNode> Query(string method, object parameters)
    {
        var id = await transport.Send(method, parameters);
        var response = await transport.Receive(id);
        Xunit.Assert.Equal(id, response["id"]!.GetValue<int>());
        return response;
    }

    internal Task Notify(string method) => transport.Notify(method);

    internal async Task<JsonNode> Tool(string name, object arguments)
        => (await Query("tools/call", new { name, arguments }))["result"]!;

    public ValueTask DisposeAsync() => transport.DisposeAsync();
}
