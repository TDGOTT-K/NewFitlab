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
    private ScriptObject? _entry;
    private bool _initialized;
    private long _started;
    private readonly bool _captureThreadCycles =
        Environment.GetEnvironmentVariable("NENGINE_THREAD_CYCLE_PROBE") == "1";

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

    // Capture the trusted bootstrap function once; tick inputs remain primitive values, not host objects.
    internal void PrepareEntry(string source) => _entry = (ScriptObject)_engine.Evaluate(source);

    internal ScriptTick Tick() => Tick(_parameters.TickLimitMs);

    // Explicit quota for benchmark warm-up; normal ticks retain their rules-set quota and accounting.
    internal ScriptTick Tick(double tickLimitMs, string? prepare = null, bool captureDiagnostics = false)
        => TickCore(tickLimitMs, prepare, null, captureDiagnostics);

    internal ScriptTick Tick(double tickLimitMs, object[] arguments, bool captureDiagnostics = false)
        => TickCore(tickLimitMs, null, arguments, captureDiagnostics);

    private ScriptTick TickCore(double tickLimitMs, string? prepare, object[]? arguments, bool captureDiagnostics)
    {
        var nativeReturns = captureDiagnostics ? new ScriptNativeReturns() : null;
        _engine.CancelInterrupt();
        _started = Stopwatch.GetTimestamp();
        _watchdog.Begin(_started, tickLimitMs / _parameters.Speed);
        string? serialized = null;
        string? error = null;
        var resourceLimited = false;
        string? exceptionType = null;
        bool? exceptionFatal = null;
        long? exceptionAt = null;
        var phase = "prepare";
        bool timedOut;
        try
        {
            if (prepare is not null)
            {
                _engine.Execute(prepare);
                if (nativeReturns is not null) nativeReturns.PrepareReturnedAt = Stopwatch.GetTimestamp();
            }
            if (arguments is not null)
            {
                _entry!.Invoke(false, arguments);
                if (nativeReturns is not null) nativeReturns.PrepareReturnedAt = Stopwatch.GetTimestamp();
            }
            if (!_initialized)
            {
                phase = "module";
                _engine.Execute(_module);
                if (nativeReturns is not null) nativeReturns.ModuleReturnedAt = Stopwatch.GetTimestamp();
                _initialized = true;
            }
            phase = "invoke";
            _engine.Execute(_invoke);
            if (nativeReturns is not null) nativeReturns.InvokeReturnedAt = Stopwatch.GetTimestamp();
            if (nativeReturns is not null && _captureThreadCycles)
                nativeReturns.InvokeCycles = ScriptThreadCycles.Capture();
            phase = "serialize";
            serialized = (string)_engine.Evaluate(_serialize);
            if (nativeReturns is not null) nativeReturns.SerializeReturnedAt = Stopwatch.GetTimestamp();
            if (nativeReturns is not null && _captureThreadCycles)
                nativeReturns.SerializeCycles = ScriptThreadCycles.Capture();
        }
        catch (ScriptInterruptedException exception)
        {
            exceptionAt = Stopwatch.GetTimestamp();
            exceptionType = exception.GetType().FullName;
            resourceLimited = true;
            error = exception.Message;
        }
        catch (ScriptEngineException exception)
        {
            exceptionAt = Stopwatch.GetTimestamp();
            exceptionType = exception.GetType().FullName;
            exceptionFatal = exception.IsFatal;
            // Adapters implement ordinary exception/Memory policy; resource limits discard the entire result.
            resourceLimited = exception.IsFatal ||
                exception.Message == "RangeError: Maximum call stack size exceeded";
            error = exception.Message;
        }
        finally
        {
            if (nativeReturns is not null) nativeReturns.BeforeEndAt = Stopwatch.GetTimestamp();
            timedOut = _watchdog.End();
        }
        var ended = Stopwatch.GetTimestamp();
        var wall = Stopwatch.GetElapsedTime(_started, ended).TotalMilliseconds;
        var limited = timedOut || resourceLimited;
        return new ScriptTick(wall, limited ? tickLimitMs : wall * _parameters.Speed,
            limited, limited ? null : serialized, error)
        {
            WatchdogExpired = timedOut,
            WatchdogLimitMs = tickLimitMs / _parameters.Speed,
            WatchdogInterruptMs = _watchdog.InterruptedAt == 0 ? null
                : (_watchdog.InterruptedAt - _started) * 1000.0 / Stopwatch.Frequency,
            Execution = new(_started, ended, _watchdog.DeadlineAt, _watchdog.CheckedAt, _watchdog.InterruptedAt,
                _parameters.Speed, resourceLimited, exceptionType, exceptionFatal, exceptionAt,
                exceptionType is null ? null : phase) { NativeReturns = nativeReturns }
        };
    }

    public void Dispose()
    {
        _watchdog.Dispose();
        _entry?.Dispose();
        _serialize.Dispose();
        _invoke.Dispose();
        _engine.Dispose();
    }
}
