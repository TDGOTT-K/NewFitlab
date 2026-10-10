using NEngine.Scripting;

internal static class CalibrationBench
{
    internal static double Run(double speed)
    {
        using var owner = new ScriptOwner(CpuCalibration.Workload + $$"""
            let memory = {};
            function loop() {
                const start = getUsed();
                work({{CpuCalibration.Iterations}});
                memory = {used: getUsed() - start, checksum};
            }
            """, new ScriptParameters(100, Speed: speed));
        for (var i = 0; i < 7; i++) RequireSuccess(owner.Tick());
        var samples = new double[9];
        var wall = new double[9];
        for (var i = 0; i < samples.Length; i++)
        {
            var result = owner.Tick();
            RequireSuccess(result);
            using var json = System.Text.Json.JsonDocument.Parse(result.Serialized!);
            samples[i] = json.RootElement.GetProperty("used").GetDouble();
            wall[i] = result.WallMs;
        }
        Array.Sort(samples);
        Array.Sort(wall);
        using var heavier = new ScriptOwner(CpuCalibration.Workload + $$"""
            let memory = {};
            function loop() { work({{CpuCalibration.Iterations * 2}}); }
            """, new ScriptParameters(100, Speed: speed));
        for (var i = 0; i < 7; i++) RequireSuccess(heavier.Tick());
        var heavy = new double[9];
        for (var i = 0; i < heavy.Length; i++)
        {
            var tick = heavier.Tick();
            RequireSuccess(tick);
            heavy[i] = tick.UsedMs;
        }
        Array.Sort(heavy);
        Console.WriteLine($"cpu_script_used_ms={samples[4]:F6} wall_ms={wall[4]:F6} " +
            $"heavier_used_ms={heavy[4]:F6}");
        if (heavy[4] <= samples[4]) throw new InvalidOperationException("Heavier workload used less CPU.");
        return samples[4];
    }

    internal static void RequireSuccess(ScriptTick tick)
    {
        if (tick.Limited || tick.Error != null) throw new InvalidOperationException($"Script failed: {tick}");
    }
}
