using System.Diagnostics;

namespace NEngine.Scripting;

// A dedicated watchdog, not a thread-pool timer that busy script workers can starve.
internal sealed class TickWatchdog : IDisposable
{
    private readonly object _gate = new();
    private readonly Action _terminate;
    private readonly Thread _thread;
    private long _deadline;
    private bool _expired;
    private bool _stopped;
    // First interrupt attempt, immediately before the callback; not proof of native completion.
    internal long InterruptedAt { get; private set; }
    internal long DeadlineAtEnd { get; private set; }
    internal long EndedAt { get; private set; }
    internal bool DeadlineReachedAtEnd { get; private set; }

    internal TickWatchdog(Action terminate)
    {
        _terminate = terminate;
        _thread = new Thread(Watch) { IsBackground = true, Name = "V8 tick watchdog" };
        _thread.Start();
    }

    internal void Begin(long started, double wallLimitMs)
    {
        lock (_gate)
        {
            _expired = false;
            InterruptedAt = 0;
            _deadline = started + (long)(wallLimitMs * Stopwatch.Frequency / 1000);
            Monitor.Pulse(_gate);
        }
    }

    internal bool End()
    {
        lock (_gate)
        {
            // Completion and termination share the lock: no callback can leak into the next tick.
            EndedAt = Stopwatch.GetTimestamp();
            DeadlineAtEnd = _deadline;
            DeadlineReachedAtEnd = EndedAt >= _deadline;
            var expired = _expired || DeadlineReachedAtEnd;
            _deadline = 0;
            Monitor.Pulse(_gate);
            return expired;
        }
    }

    private void Watch()
    {
        lock (_gate)
        {
            while (!_stopped)
            {
                if (_deadline == 0) { Monitor.Wait(_gate); continue; }
                // Interrupt(false) ignores idle isolates. Retry if the deadline fell between native calls.
                if (_expired) { _terminate(); Monitor.Wait(_gate, 1); continue; }
                var remaining = (_deadline - Stopwatch.GetTimestamp()) * 1000.0 / Stopwatch.Frequency;
                if (remaining > 0) { Monitor.Wait(_gate, (int)Math.Ceiling(remaining)); continue; }
                _expired = true;
                InterruptedAt = Stopwatch.GetTimestamp();
                _terminate(); // ClearScript Interrupt -> native v8::Isolate::TerminateExecution.
            }
        }
    }

    public void Dispose()
    {
        lock (_gate) { _stopped = true; Monitor.Pulse(_gate); }
        _thread.Join();
    }
}
