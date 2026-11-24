using System.Collections.Concurrent;

namespace NEngine.Host.CombatReplay;

/// <summary>A dedicated single writer; admission reserves the slot before the reader accepts another request.</summary>
internal sealed class ScenarioWorker
{
    private readonly object gate = new();
    private readonly BlockingCollection<Action> queue = new();
    private readonly CancellationTokenSource stopping = new();
    private readonly TaskCompletionSource exited = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly List<Task> deliveries = [];
    private bool busy, closing;
    private Task<object>? close;
    private CancellationTokenSource? operationCancel;
    internal CombatReplaySession Session { get; }

    internal ScenarioWorker(CombatReplaySession session)
    {
        Session = session;
        var thread = new Thread(Consume) { IsBackground = true, Name = "scenario:" + session.SessionId };
        thread.Start();
    }

    private void Consume()
    {
        foreach (var work in queue.GetConsumingEnumerable()) work();

        // The enumerator can finish while Close is still inside CompleteAdding.
        lock (gate)
        {
            queue.Dispose();
            stopping.Dispose();
        }
        exited.SetResult();
    }

    internal Task<object> Run(Func<CancellationToken, object> operation, Task delivered)
    {
        lock (gate)
        {
            RequireOpen();
            if (busy || deliveries.Any(t => !t.IsCompleted))
                throw new ScenarioFault("SESSION_BUSY", "sessionId");
            busy = true;
            operationCancel = CancellationTokenSource.CreateLinkedTokenSource(stopping.Token);
            deliveries.RemoveAll(t => t.IsCompleted);
            deliveries.Add(delivered);
            var result = new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously);
            queue.Add(() =>
            {
                object? value = null;
                Exception? failure = null;
                try { value = operation(operationCancel.Token); }
                catch (Exception fault) { failure = fault; } // Relay defects, never return a default result.
                lock (gate)
                {
                    busy = false;
                    operationCancel.Dispose(); operationCancel = null;
                    if (failure is null) result.SetResult(value!);
                    else result.SetException(failure);
                }
            });
            return result.Task;
        }
    }

    internal object Cancel()
    {
        lock (gate)
        {
            RequireOpen(); operationCancel?.Cancel(); Session.Cancel(); return new { };
        }
    }

    internal object Read(Func<CombatReplaySession, object> read)
    {
        lock (gate) { RequireOpen(); return read(Session); }
    }

    internal Task<object> Close(Task delivered)
    {
        lock (gate)
        {
            if (close is not null) return close;
            closing = true;
            stopping.Cancel();
            Session.Cancel();
            queue.Add(() => Session.CloseAsync().GetAwaiter().GetResult());
            queue.CompleteAdding();
            // Same-line batch replies are delivered together, so that line must not wait for itself.
            close = FinishClose(deliveries.Where(t => !ReferenceEquals(t, delivered)).ToArray());
            return close;
        }
    }

    private async Task<object> FinishClose(Task[] priorDeliveries)
    {
        await exited.Task.ConfigureAwait(false);
        await Task.WhenAll(priorDeliveries).ConfigureAwait(false);
        return new { };
    }

    private void RequireOpen()
    {
        if (closing) throw new ScenarioFault("SESSION_CLOSING", "sessionId");
    }
}
