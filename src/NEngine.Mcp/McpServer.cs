using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Host;
using NEngine.Host.Fitting;

namespace NEngine.Mcp;

/// <summary>Minimal MCP stdio server whose tools delegate to the public Host JSON-RPC contract.</summary>
public sealed class McpServer
{
    private readonly FittingRpcServer host;
    public McpServer(FittingSession session) : this(new FittingRpcServer(session)) { }
    internal McpServer(FittingRpcServer host) => this.host = host;
    private const string ProtocolVersion = "2025-06-18";
    private readonly object outputGate = new();
    private volatile bool initialized;

    public async Task RunAsync(TextReader input, TextWriter output, CancellationToken cancellationToken = default)
    {
        var bridge = new HostRpcBridge(host);
        var pending = new List<Task>();
        try
        {
            while (await input.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
            {
                pending.Add(WriteLineAsync(line, output, bridge));
                await Task.WhenAll(pending.Where(task => task.IsCompleted)).ConfigureAwait(false);
                pending.RemoveAll(task => task.IsCompletedSuccessfully);
            }
        }
        finally
        {
            bridge.CompleteRequests();
            await Task.WhenAll(pending).ConfigureAwait(false);
            await bridge.DisposeAsync().ConfigureAwait(false);
        }
    }

    private async Task WriteLineAsync(string line, TextWriter output, HostRpcBridge bridge)
    {
        var delivered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            Task<string?> response;
            lock (outputGate) response = ProcessLineAsync(line, bridge, delivered.Task);
            var value = await response.ConfigureAwait(false);
            if (value is null) return;
            lock (outputGate)
            {
                output.WriteLine(value);
                output.Flush();
                delivered.SetResult();
            }
        }
        finally { delivered.TrySetResult(); }
    }

    private async Task<string?> ProcessLineAsync(string line, HostRpcBridge bridge, Task delivered)
    {
        JsonDocument document;
        try { document = JsonDocument.Parse(line); }
        catch (JsonException) { return Serialize(Error(null, -32700, "Parse error.")); }
        using (document)
        {
            var request = document.RootElement;
            if (request.ValueKind != JsonValueKind.Object)
                return Serialize(Error(null, -32600, "Invalid request."));
            var hasId = request.TryGetProperty("id", out var id);
            if (hasId && id.ValueKind is not (JsonValueKind.String or JsonValueKind.Number or JsonValueKind.Null))
                return Serialize(Error(null, -32600, "Invalid request id."));
            if (!request.TryGetProperty("jsonrpc", out var version) || version.ValueKind != JsonValueKind.String
                || version.GetString() != "2.0" || !request.TryGetProperty("method", out var method)
                || method.ValueKind != JsonValueKind.String)
                return Serialize(Error(hasId ? id.Clone() : null, -32600, "Invalid request."));
            var name = method.GetString()!;
            if (!hasId)
            {
                if (name == "notifications/initialized") initialized = true;
                return null;
            }
            var identity = id.Clone();
            try
            {
                var result = await DispatchAsync(name, Parameters(request), bridge, delivered).ConfigureAwait(false);
                return Serialize(new { jsonrpc = "2.0", id = identity, result });
            }
            catch (McpFault fault) { return Serialize(Error(identity, fault.Code, fault.Message)); }
            catch (JsonException) { return Serialize(Error(identity, -32602, "Invalid params.")); }
        }
    }

    private async Task<object> DispatchAsync(string method, JsonElement parameters, HostRpcBridge bridge,
        Task delivered)
    {
        if (method == "initialize")
        {
            initialized = true;
            return new { protocolVersion = ProtocolVersion, capabilities = new { tools = new { listChanged = false } },
                serverInfo = new { name = "newfitlab", version = FitEvalContract.EngineVersion } };
        }
        if (method == "ping") return new { };
        if (!initialized) throw new McpFault(-32002, "MCP session is not initialized.");
        if (method == "tools/list") return new { tools = McpToolCatalog.List() };
        if (method != "tools/call") throw new McpFault(-32601, "Method not found.");
        return await CallToolAsync(parameters, bridge, delivered).ConfigureAwait(false);
    }

    private static async Task<object> CallToolAsync(JsonElement parameters, HostRpcBridge bridge, Task delivered)
    {
        if (parameters.ValueKind != JsonValueKind.Object
            || !parameters.TryGetProperty("name", out var toolName) || toolName.ValueKind != JsonValueKind.String)
            throw new JsonException("tools/call requires a name.");
        var name = toolName.GetString()!;
        if (!McpToolCatalog.Contains(name))
            return ToolFailure(new { code = -32601, message = "Unknown tool." });
        if (parameters.TryGetProperty("arguments", out var arguments)
            && arguments.ValueKind is not (JsonValueKind.Object or JsonValueKind.Undefined))
            throw new JsonException("Tool arguments must be an object.");
        using var empty = JsonDocument.Parse("{}");
        var args = parameters.TryGetProperty("arguments", out arguments) ? arguments : empty.RootElement;
        var hostResponse = await bridge.CallAsync(name, args, delivered).ConfigureAwait(false);
        if (hostResponse["error"] is { } error) return ToolFailure(error.DeepClone());
        var result = hostResponse["result"]?.DeepClone() ?? new JsonObject();
        return new
        {
            content = new[] { new { type = "text", text = result.ToJsonString(FitEvalContract.Json) } },
            structuredContent = result,
        };
    }

    private static object ToolFailure(object value)
    {
        var payload = value is JsonElement element ? element.GetRawText()
            : JsonSerializer.Serialize(value, FitEvalContract.Json);
        var structured = value is JsonElement json ? json.Clone() : JsonSerializer.SerializeToElement(value,
            FitEvalContract.Json);
        return new { content = new[] { new { type = "text", text = payload } },
            structuredContent = structured, isError = true };
    }

    private static JsonElement Parameters(JsonElement request)
        => request.TryGetProperty("params", out var parameters) ? parameters : default;

    private static object Error(JsonElement? id, int code, string message)
        => new { jsonrpc = "2.0", id, error = new { code, message } };

    private static string Serialize(object value) => JsonSerializer.Serialize(value, FitEvalContract.Json);

    private sealed class McpFault(int code, string message) : Exception(message)
    {
        internal int Code { get; } = code;
    }
}
