using System.Diagnostics;
using NEngine.Host;
using NEngine.Scripting;

internal static class EngineBench
{
    internal static int Run(double speed)
    {
        var creation = new double[30];
        for (var i = 0; i < creation.Length; i++)
        {
            var start = Stopwatch.GetTimestamp();
            using var owner = new ScriptOwner("let memory = {}; function loop() {}", new ScriptParameters());
            creation[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
        Print("isolate_creation", creation);
        using var empty = new ScriptOwner("let memory = {}; function loop() {}", new ScriptParameters());
        for (var i = 0; i < 30; i++) CalibrationBench.RequireSuccess(empty.Tick());
        var calls = new double[1000];
        for (var i = 0; i < calls.Length; i++)
        {
            var result = empty.Tick();
            CalibrationBench.RequireSuccess(result);
            calls[i] = result.WallMs;
        }
        Print("empty_loop_and_stringify", calls);
        var pass = Probe();
        pass &= Load(10, false, speed);
        pass &= Load(11, true, speed); // Conservative: 10 base-limit owners PLUS a separate burst owner.
        Console.WriteLine($"reference_gate_pass={pass} workers=8 script_budget_ms=800");
        return pass ? 0 : 1;
    }

    internal static bool Probe()
    {
        NativeSizes();
        var pass = WatchdogProbes();
        using var heap = new ScriptOwner("""
            let memory = {}, arrays = [];
            function loop() { while (true) arrays.push(new Array(10000).fill(42)); }
            """, new ScriptParameters(1000, HeapMiB: 8));
        var heapTick = heap.Tick();
        Console.WriteLine($"heap_probe={heapTick}");
        pass &= heapTick.Limited && heapTick.Error != null && heapTick.WallMs < 1000;
        using var stack = new ScriptOwner("""
            let memory = {};
            function recurse() { return recurse() + 1; }
            function loop() { recurse(); }
            """, new ScriptParameters(StackBytes: 64 * 1024));
        var stackTick = stack.Tick();
        Console.WriteLine($"stack_probe={stackTick}");
        return pass && stackTick.Limited && stackTick.Error != null;
    }

    private static bool WatchdogProbes()
    {
        string[] modules =
        [
            "while (true) {}",
            "let memory = {}; function loop() { while (true) {} }",
            "let memory = {toJSON() { while (true) {} }}; function loop() {}",
            "let memory = {get toJSON() { while (true) {} }}; function loop() {}",
            "let memory = {get value() { while (true) {} }}; function loop() {}"
        ];
        string[] names = ["init", "loop", "toJSON", "toJSON_getter", "property_getter"];
        var pass = true;
        for (var i = 0; i < modules.Length; i++)
        {
            var samples = new double[10];
            var ticks = new ScriptTick[samples.Length];
            for (var j = 0; j < samples.Length; j++)
            {
                using var owner = new ScriptOwner(modules[i], new ScriptParameters());
                var result = owner.Tick();
                ticks[j] = result;
                samples[j] = result.WallMs;
                pass &= result.Limited && result.Serialized == null && result.UsedMs == 100;
            }
            for (var j = 0; j < ticks.Length; j++)
                BenchmarkDiagnostics.Owner("watchdog", names[i], j + 1, 0, ticks[j]);
            Print("watchdog_" + names[i], samples);
        }
        return pass;
    }

    private static bool Load(int count, bool burst, double speed)
    {
        var owners = new ScriptOwner[count];
        var results = new ScriptTick[count];
        var samples = new double[30];
        var timestamps = new long[samples.Length];
        var minBase = double.PositiveInfinity;
        var minBurst = double.PositiveInfinity;
        var maxBurst = 0.0;
        var pass = true;
        var ownerSamples = BenchmarkDiagnostics.Enabled ? new List<ScriptTick[]>() : null;
        var active = 0;
        var peak = 0;
        for (var i = 0; i < count; i++)
        {
            var limit = burst && i == count - 1 ? 100 : 20;
            owners[i] = new ScriptOwner(CpuCalibration.Workload + $$"""
                let memory = {};
                function loop() { while (getUsed() < {{limit}}) work(10000); }
                """, new ScriptParameters(Speed: speed));
        }
        try
        {
            var options = new ParallelOptions { MaxDegreeOfParallelism = 8 };
            ThreadPool.SetMinThreads(8, 8);
            for (var tick = -5; tick < samples.Length; tick++)
            {
                var start = Stopwatch.GetTimestamp();
                Parallel.For(0, count, options, i =>
                {
                    var running = Interlocked.Increment(ref active);
                    int previous;
                    do { previous = Volatile.Read(ref peak); }
                    while (running > previous && Interlocked.CompareExchange(ref peak, running, previous) != previous);
                    try { results[i] = owners[i].Tick(); }
                    finally { Interlocked.Decrement(ref active); }
                });
                if (tick < 0) continue;
                samples[tick] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                timestamps[tick] = Stopwatch.GetTimestamp();
                ownerSamples?.Add((ScriptTick[])results.Clone());
                for (var i = 0; i < count; i++)
                {
                    var result = results[i];
                    if (burst && i == count - 1)
                    {
                        minBurst = Math.Min(minBurst, result.UsedMs);
                        maxBurst = Math.Max(maxBurst, result.UsedMs);
                        pass &= result.UsedMs >= 100;
                    }
                    else
                    {
                        minBase = Math.Min(minBase, result.UsedMs);
                        pass &= !result.Limited && result.Error == null && result.UsedMs >= 20;
                    }
                }
            }
        }
        finally { foreach (var owner in owners) owner.Dispose(); }
        if (ownerSamples is not null)
            for (var tick = 0; tick < ownerSamples.Count; tick++)
            {
                for (var owner = 0; owner < count; owner++)
                {
                    BenchmarkDiagnostics.Owner("script-engine", burst ? "burst" : "base", tick + 1, owner,
                        ownerSamples[tick][owner]);
                }
                BenchmarkDiagnostics.Tick("script-engine", burst ? "burst" : "base", tick + 1,
                    samples[tick], 0, samples[tick], timestamps[tick]);
            }
        var max = samples.Max();
        pass &= max <= 800 && peak == 8;
        Print(burst ? "full_load_10x20_plus_100" : "full_load_10x20", samples);
        Console.WriteLine($"load_owners={count} peak_workers={peak} base_min_used_ms={minBase:F6} " +
            $"burst_min_used_ms={minBurst:F6} burst_max_used_ms={maxBurst:F6} pass={pass}");
        return pass;
    }

    private static void Print(string name, double[] samples)
    {
        Array.Sort(samples);
        Console.WriteLine($"scenario={name} n={samples.Length} median_ms={samples[samples.Length / 2]:F6} " +
            $"p95_ms={samples[(int)(samples.Length * 0.95)]:F6} max_ms={samples[^1]:F6}");
    }

    private static void NativeSizes()
    {
        var files = Directory.GetFiles(AppContext.BaseDirectory, "ClearScriptV8*", SearchOption.AllDirectories);
        foreach (var file in files)
            if (Path.GetExtension(file) is ".dll" or ".so")
                Console.WriteLine($"native_binary={Path.GetRelativePath(AppContext.BaseDirectory, file)} " +
                    $"bytes={new FileInfo(file).Length}");
    }
}
