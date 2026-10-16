using System.Diagnostics;
using Microsoft.ClearScript;
using Microsoft.ClearScript.V8;

namespace NEngine.Scripting;

// One engine constructor creates one runtime/isolate; both benchmark and scenario adapters share its watchdog.
internal sealed class ScriptOwner : IDisposable
{
    private readonly V8ScriptEngine _engine;
    private readonly TickWatchdog _watchdog;
    private readonly ScriptParameters _parameters;
    private readonly string _module;
    private readonly V8Script _invoke;
    private readonly V8Script _serialize;
    private bool _initialized;
    private long _started;

    internal ScriptOwner(string module, ScriptParameters parameters,
        string invoke = "loop();", string serialize = "JSON.stringify(memory)")
    {
        _parameters = parameters;
        _module = module;
        // ClearScript samples heap at >=50 ms. Expand the native OOM threshold until its soft cap interrupts.
        // This is not a hard resident-memory sandbox; ArrayBuffers have a separate allocation cap.
        var constraints = new V8RuntimeConstraints
        {
            MaxOldSpaceSize = parameters.HeapMiB * 4,
            HeapExpansionMultiplier = 2,
            MaxArrayBufferAllocation = (ulong)parameters.HeapMiB * 1024 * 1024
        };
        _engine = new V8ScriptEngine(constraints)
        {
            MaxRuntimeHeapSize = (UIntPtr)((ulong)parameters.HeapMiB * 1024 * 1024),
            MaxRuntimeStackUsage = (UIntPtr)(uint)parameters.StackBytes,
            RuntimeHeapSizeSampleInterval = TimeSpan.FromMilliseconds(50),
            RuntimeHeapSizeViolationPolicy = V8RuntimeViolationPolicy.Interrupt,
            EnableRuntimeInterruptPropagation = true
        };
        _engine.AddHostObject("__clock", new Func<double>(GetUsed));
        _engine.Execute("((clock) => { globalThis.getUsed = () => clock(); })(__clock); delete __clock;");
        _invoke = _engine.Compile(invoke);
        _serialize = _engine.Compile(serialize);
        _watchdog = new TickWatchdog(_engine.Interrupt);
    }

    internal double GetUsed() => Stopwatch.GetElapsedTime(_started).TotalMilliseconds * _parameters.Speed;

    internal void Prepare(string source) => _engine.Execute(source);

    internal ScriptTick Tick() => Tick(_parameters.TickLimitMs);

    // Explicit quota for benchmark warm-up; normal ticks retain their rules-set quota and accounting.
    internal ScriptTick Tick(double tickLimitMs, string? prepare = null)
    {
        _engine.CancelInterrupt();
        _started = Stopwatch.GetTimestamp();
        _watchdog.Begin(_started, tickLimitMs / _parameters.Speed);
        string? serialized = null;
        string? error = null;
        var resourceLimited = false;
        var exceptionKind = ScriptExceptionKind.None;
        IScriptEngineException? failure = null;
        bool timedOut;
        try
        {
            if (prepare is not null) _engine.Execute(prepare);
            if (!_initialized)
            {
                _engine.Execute(_module);
                _initialized = true;
            }
            _engine.Execute(_invoke);
            serialized = (string)_engine.Evaluate(_serialize);
        }
        catch (ScriptInterruptedException exception)
        {
            failure = exception;
            exceptionKind = ScriptExceptionKind.Interrupted;
            resourceLimited = true;
            error = exception.Message;
        }
        catch (ScriptEngineException exception)
        {
            failure = exception;
            // Adapters implement ordinary exception/Memory policy; resource limits discard the entire result.
            resourceLimited = exception.IsFatal ||
                exception.Message == "RangeError: Maximum call stack size exceeded";
            exceptionKind = exception.IsFatal ? ScriptExceptionKind.Fatal
                : resourceLimited ? ScriptExceptionKind.StackLimit : ScriptExceptionKind.Engine;
            error = exception.Message;
        }
        finally { timedOut = _watchdog.End(); }
        var endedAt = Stopwatch.GetTimestamp();
        var wall = Stopwatch.GetElapsedTime(_started, endedAt).TotalMilliseconds;
        var limited = timedOut || resourceLimited;
        return new ScriptTick(wall, limited ? tickLimitMs : wall * _parameters.Speed,
            limited, limited ? null : serialized, error)
        {
            WatchdogExpired = timedOut,
            WatchdogLimitMs = tickLimitMs / _parameters.Speed,
            WatchdogInterruptMs = _watchdog.InterruptedAt == 0 ? null
                : (_watchdog.InterruptedAt - _started) * 1000.0 / Stopwatch.Frequency,
            ExceptionKind = exceptionKind,
            ExceptionType = failure?.GetType().FullName,
            ErrorDetails = failure?.ErrorDetails,
            ExceptionIsFatal = failure?.IsFatal,
            ResourceLimited = resourceLimited,
            QuotaMs = tickLimitMs,
            CalibrationSpeed = _parameters.Speed,
            ManagedThreadId = Environment.CurrentManagedThreadId,
            StartedAt = _started,
            Deadline = _watchdog.DeadlineAtEnd,
            InterruptedAt = _watchdog.InterruptedAt,
            WatchdogEndedAt = _watchdog.EndedAt,
            DeadlineReachedAtEnd = _watchdog.DeadlineReachedAtEnd,
            EndedAt = endedAt
        };
    }

    public void Dispose()
    {
        _watchdog.Dispose();
        _serialize.Dispose();
        _invoke.Dispose();
        _engine.Dispose();
    }
}
