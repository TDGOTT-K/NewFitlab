using NEngine.Scripting;

internal static class CalibrationBench
{
    // Cold V8/module/host-call JIT and scheduling stalls are not steady-state calibration samples.
    // Keep warm-up bounded and fail on any interruption/error; measured ticks still have the 100 ms quota.
    internal const double WarmupLimitMs = 1000;
    internal const int WarmupTicks = 7;
    private const double SampleLimitMs = 100;
    private const int SampleTicks = 9;

    internal static double Run(double speed)
    {
        using var owner = new ScriptOwner(CpuCalibration.Workload + $$"""
            let memory = {};
            function loop() {
                const start = getUsed();
                work({{CpuCalibration.Iterations}});
                memory = {used: getUsed() - start, checksum};
            }
            """, new ScriptParameters(SampleLimitMs, Speed: speed));
        WarmUp(owner, "light");
        var samples = new double[SampleTicks];
        var wall = new double[SampleTicks];
        for (var i = 0; i < samples.Length; i++)
        {
            var result = owner.Tick();
            RequireSuccess(result, "light_sample", i);
            using var json = System.Text.Json.JsonDocument.Parse(result.Serialized!);
            samples[i] = json.RootElement.GetProperty("used").GetDouble();
            wall[i] = result.WallMs;
        }
        Array.Sort(samples);
        Array.Sort(wall);
        using var heavier = new ScriptOwner(CpuCalibration.Workload + $$"""
            let memory = {};
            function loop() { work({{CpuCalibration.Iterations * 2}}); }
            """, new ScriptParameters(SampleLimitMs, Speed: speed));
        WarmUp(heavier, "heavy");
        var heavy = new double[SampleTicks];
        for (var i = 0; i < heavy.Length; i++)
        {
            var tick = heavier.Tick();
            RequireSuccess(tick, "heavy_sample", i);
            heavy[i] = tick.UsedMs;
        }
        Array.Sort(heavy);
        Console.WriteLine($"cpu_script_used_ms={samples[4]:F6} wall_ms={wall[4]:F6} " +
            $"heavier_used_ms={heavy[4]:F6}");
        if (heavy[4] <= samples[4]) throw new InvalidOperationException("Heavier workload used less CPU.");
        return samples[4];
    }

    internal static void WarmUp(ScriptOwner owner, string workload)
    {
        var wall = new double[WarmupTicks];
        var used = new double[WarmupTicks];
        for (var i = 0; i < WarmupTicks; i++)
        {
            var tick = owner.Tick(WarmupLimitMs);
            RequireSuccess(tick, workload + "_warmup", i);
            wall[i] = tick.WallMs;
            used[i] = tick.UsedMs;
        }
        var coldWall = wall[0];
        var coldUsed = used[0];
        Array.Sort(wall);
        Array.Sort(used);
        Console.WriteLine($"calibration_warmup={workload} n={WarmupTicks} limit_ms={WarmupLimitMs:F0} " +
            $"cold_wall_ms={coldWall:F6} cold_used_ms={coldUsed:F6} " +
            $"median_wall_ms={wall[WarmupTicks / 2]:F6} max_wall_ms={wall[^1]:F6} " +
            $"max_used_ms={used[^1]:F6}");
    }

    internal static void RequireSuccess(ScriptTick tick, string phase = "tick", int sample = 0)
    {
        if (tick.Limited || tick.Error != null)
            throw new InvalidOperationException($"Script failed: phase={phase} sample={sample} {tick}");
    }
}
