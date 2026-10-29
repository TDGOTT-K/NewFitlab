using System.Diagnostics;
using Microsoft.ClearScript;
using Microsoft.ClearScript.V8;

namespace NEngine.Scripting;

/// <summary>One-shot builder source. No host objects or runtime state cross the isolate boundary.</summary>
public static class SetupSource
{
    public static string Collect(string source)
    {
        using var engine = new V8ScriptEngine(new V8RuntimeConstraints
        {
            MaxOldSpaceSize = 64, MaxArrayBufferAllocation = 4 * 1024 * 1024,
        })
        {
            MaxRuntimeHeapSize = (UIntPtr)(16 * 1024 * 1024),
            MaxRuntimeStackUsage = (UIntPtr)(256 * 1024),
            RuntimeHeapSizeViolationPolicy = V8RuntimeViolationPolicy.Interrupt,
        };
        engine.Execute("builder.js", Bootstrap);
        // Setup interruption cannot wait behind busy script workers in the thread pool.
        using var timeout = new TickWatchdog(engine.Interrupt);
        timeout.Begin(Stopwatch.GetTimestamp(), 1000);
        try
        {
            engine.Execute("setup.js", source);
            return (string)engine.Evaluate("__setupResult()");
        }
        catch (ScriptEngineException error) { throw new SetupSourceException(error.ErrorDetails); }
        catch (ScriptInterruptedException error) { throw new SetupSourceException(error.Message); }
        finally { timeout.End(); }
    }

    private const string Bootstrap = """
        (() => {
          const calls = [], stringify = JSON.stringify, parse = JSON.parse, stack = Error;
          const number = (_, value) => typeof value === 'number' && !Number.isFinite(value)
            ? {$setupNumber:String(value)} : value;
          const names = ['place', 'setFractions', 'setSupplies', 'lock', 'setModuleState',
                         'setModuleTarget', 'setDroneState', 'setDroneTarget'];
          const builder = Object.create(null);
          for (const name of names) builder[name] = (...args) => {
            if (calls.length >= 10000) throw new Error('too many setup calls');
            const location = new stack().stack.match(/setup\.js:(\d+):(\d+)/);
            calls.push({name, args: parse(stringify(args, number)), location: location
              ? {file:'setup.js', line:+location[1], column:+location[2]} : null});
          };
          Object.defineProperty(globalThis, 'setup', {value:Object.freeze(builder)});
          Object.defineProperty(globalThis, '__setupResult', {value:() => stringify(calls)});
          globalThis.Date = undefined;
          globalThis.performance = undefined;
          globalThis.Atomics = undefined;
          globalThis.WebAssembly = undefined;
          Math.random = undefined;
        })();
        """;
}

public sealed class SetupSourceException(string message) : Exception(message);
