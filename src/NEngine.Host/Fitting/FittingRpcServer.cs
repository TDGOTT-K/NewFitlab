using System.Text.Json;

namespace NEngine.Host.Fitting;

/// <summary>Expected transport/admission failures, distinct from unexpected engine defects.</summary>
public sealed class RpcFault(int code, string message) : Exception(message)
{
    public int Code { get; } = code;
    public static RpcFault InvalidParams(string message) => new(-32602, message);
}

/// <summary>JSON-RPC 2.0 over newline-delimited UTF-8. Only the static library survives between calls.</summary>
public sealed class FittingRpcServer(FittingSession session)
{
    private readonly FitEvaluator evaluator = new(session);
    private readonly FittingCatalog catalog = new(session.Data);

    public async Task RunAsync(TextReader input, TextWriter output, CancellationToken cancellationToken = default)
    {
        while (await input.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
        {
            var reply = ProcessLine(line);
            if (reply is null) continue;
            await output.WriteLineAsync(reply.AsMemory(), cancellationToken).ConfigureAwait(false);
            await output.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>One line may contain a request, notification or batch. Notifications have no reply.</summary>
    public string? ProcessLine(string line)
    {
        JsonDocument document;
        try { document = JsonDocument.Parse(line); }
        catch (JsonException) { return Serialize(Error(null, -32700, "Parse error.")); }
        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Array) return Serialize(Handle(root));
            if (root.GetArrayLength() == 0) return Serialize(Error(null, -32600, "Invalid request."));
            var responses = new List<object>();
            foreach (var request in root.EnumerateArray())
                if (Handle(request) is { } response) responses.Add(response);
            return responses.Count == 0 ? null : Serialize(responses);
        }
    }

    private object? Handle(JsonElement request)
    {
        if (request.ValueKind != JsonValueKind.Object)
            return Error(null, -32600, "Invalid request.");
        var hasId = request.TryGetProperty("id", out var id);
        if (hasId && id.ValueKind is not (JsonValueKind.String or JsonValueKind.Number or JsonValueKind.Null))
            return Error(null, -32600, "Invalid request id.");
        JsonElement? identity = hasId ? id : null;
        if (!request.TryGetProperty("jsonrpc", out var version) || version.ValueKind != JsonValueKind.String
            || version.GetString() != "2.0" || !request.TryGetProperty("method", out var method)
            || method.ValueKind != JsonValueKind.String)
            return Error(identity, -32600, "Invalid request.");
        try
        {
            request.TryGetProperty("params", out var parameters);
            var result = Dispatch(method.GetString()!, parameters);
            return hasId ? new { jsonrpc = "2.0", id = identity, result } : null;
        }
        catch (RpcFault fault) { return hasId ? Error(identity, fault.Code, fault.Message) : null; }
        catch (JsonException) { return hasId ? Error(identity, -32602, "Invalid params.") : null; }
    }

    private object Dispatch(string method, JsonElement parameters) => method switch
    {
        "fit.evaluate" => evaluator.Evaluate(Read<FitEvalRequest>(parameters)),
        "catalog.search" => catalog.Search(Read<CatalogSearchRequest>(parameters, optional: true)),
        "catalog.type" => catalog.Type(Read<CatalogTypeRequest>(parameters).TypeId),
        "catalog.charges" => catalog.Charges(Read<CatalogChargesRequest>(parameters)),
        "engine.info" => Info(parameters),
        _ => throw new RpcFault(-32601, "Method not found."),
    };

    private EngineInfo Info(JsonElement parameters)
    {
        if (parameters.ValueKind != JsonValueKind.Undefined
            && (parameters.ValueKind != JsonValueKind.Object || parameters.EnumerateObject().Any()))
            throw RpcFault.InvalidParams("engine.info takes no parameters.");
        return catalog.Info();
    }

    private static T Read<T>(JsonElement parameters, bool optional = false)
    {
        if (optional && parameters.ValueKind == JsonValueKind.Undefined)
            return JsonSerializer.Deserialize<T>("{}", FitEvalContract.Json)!;
        if (parameters.ValueKind != JsonValueKind.Object)
            throw RpcFault.InvalidParams("Expected named parameters object.");
        return parameters.Deserialize<T>(FitEvalContract.Json)!;
    }

    private static object Error(JsonElement? id, int code, string message)
        => new { jsonrpc = "2.0", id, error = new { code, message } };

    private static string? Serialize(object? value)
        => value is null ? null : JsonSerializer.Serialize(value, FitEvalContract.Json);
}
