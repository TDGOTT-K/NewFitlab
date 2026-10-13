using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using NEngine.Host.Fitting;

namespace NEngine.Mcp;

/// <summary>In-memory line transport from MCP serialization into the existing Host server.</summary>
internal sealed class HostRpcBridge : IAsyncDisposable
{
    private readonly Channel<string> requests = Channel.CreateUnbounded<string>();
    private readonly Channel<HostResponse> responses = Channel.CreateUnbounded<HostResponse>();
    private readonly ConcurrentDictionary<int, PendingCall> pending = new();
    private readonly HostTextWriter output;
    private readonly Task host;
    private readonly Task reader;
    private int nextId;

    internal HostRpcBridge(FittingRpcServer server)
    {
        output = new(responses.Writer);
        host = server.RunAsync(new HostTextReader(requests.Reader), output);
        reader = ReadResponsesAsync();
    }

    internal async Task<JsonObject> CallAsync(string method, JsonElement arguments, Task delivered)
    {
        var id = Interlocked.Increment(ref nextId);
        var completion = new TaskCompletionSource<JsonObject>(TaskCreationOptions.RunContinuationsAsynchronously);
        pending.TryAdd(id, new(completion, delivered));
        var request = JsonSerializer.Serialize(new
            { jsonrpc = "2.0", id, method, @params = arguments }, FitEvalContract.Json);
        try
        {
            await requests.Writer.WriteAsync(request).ConfigureAwait(false);
            return await completion.Task.ConfigureAwait(false);
        }
        catch
        {
            pending.TryRemove(id, out _);
            throw;
        }
    }

    internal void CompleteRequests() => requests.Writer.TryComplete();

    public async ValueTask DisposeAsync()
    {
        CompleteRequests();
        try { await host.ConfigureAwait(false); }
        finally { responses.Writer.TryComplete(); }
        await reader.ConfigureAwait(false);
    }

    private async Task ReadResponsesAsync()
    {
        try
        {
            await foreach (var response in responses.Reader.ReadAllAsync().ConfigureAwait(false))
            {
                var value = JsonNode.Parse(response.Line)!.AsObject();
                var id = value["id"]!.GetValue<int>();
                if (!pending.TryRemove(id, out var call))
                {
                    response.Delivered.TrySetResult();
                    continue;
                }
                call.Completion.TrySetResult(value);
                _ = call.McpDelivery.ContinueWith(_ => response.Delivered.TrySetResult(),
                    CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            }
        }
        finally
        {
            foreach (var call in pending.Values)
                call.Completion.TrySetException(new EndOfStreamException("Host RPC transport closed."));
            pending.Clear();
        }
    }

    private sealed record PendingCall(TaskCompletionSource<JsonObject> Completion, Task McpDelivery);
    private sealed record HostResponse(string Line, TaskCompletionSource Delivered);

    private sealed class HostTextReader(ChannelReader<string> channel) : TextReader
    {
        public override async ValueTask<string?> ReadLineAsync(CancellationToken cancellationToken)
            => await channel.WaitToReadAsync(cancellationToken).ConfigureAwait(false)
                ? await channel.ReadAsync(cancellationToken).ConfigureAwait(false) : null;
    }

    private sealed class HostTextWriter(ChannelWriter<HostResponse> channel) : TextWriter
    {
        private HostResponse? response;
        public override System.Text.Encoding Encoding => System.Text.Encoding.UTF8;

        public override void WriteLine(string? value)
        {
            var delivered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            response = new(value!, delivered);
            if (!channel.TryWrite(response)) throw new EndOfStreamException("Host response transport closed.");
        }

        public override void Flush()
        {
            response!.Delivered.Task.GetAwaiter().GetResult();
            response = null;
        }
    }
}
