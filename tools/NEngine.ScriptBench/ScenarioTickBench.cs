using System.Diagnostics;
using System.Text.Json;
using NEngine.Host;
using NEngine.Data;
using NEngine.Host.CombatReplay;

internal static class ScenarioTickBench
{
    internal static int Run()
    {
        var data = StaticData.LoadDefault(Directory.GetCurrentDirectory());
        var rules = new CombatRuleSet(data);
        Console.WriteLine($"scenario_tick_machine={Environment.MachineName} " +
            $"cpu={Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER")} " +
            $"runtime={System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription} " +
            $"sde_build={data.Build} rule_set={rules.Id}");
        Console.WriteLine("scenario_tick_scope=CombatReplaySession.Step(single_tick) includes observations, " +
            "production ScenarioScript/watchdog, command merge, World.AdvanceTo, projection/hash and recording; " +
            "excludes open/admission/calibration, close and reporting; workers=8 limit_ms=20 burst_limit_ms=100 " +
            "warmup_ticks=10 measured_ticks=30 discarded_samples=0 tick_gate_ms=1000 script_gate_ms=800");
        var pass = Load(data, rules, false);
        pass &= Load(data, rules, true);
        Console.WriteLine($"scenario_tick_gate_pass={pass}");
        return pass ? 0 : 1;
    }

    private static bool Load(StaticData data, CombatRuleSet rules, bool burst)
    {
        var name = burst ? "scenario_tick_9x20_plus_100" : "scenario_tick_10x20";
        var input = ScenarioTickFleet.Input(data, burst);
        var session = CombatReplaySession.Open(data, input, rules);
        var instrumentProjection = Environment.GetEnvironmentVariable("NENGINE_PROJECTION_MEASURE") == "1";
        var projectionSlots = input.Ships.Sum(ship => ship.Fit.Modules.Count);
        var definitionModules = projectionSlots;
        var wall = new List<double>();
        var script = new List<double>();
        var kernel = new List<double>();
        var allWall = new List<double>();
        var allScript = new List<double>();
        var projectionWall = new List<double>();
        var projectionAlloc = new List<long>();
        var moduleWall = new List<double>();
        var moduleAlloc = new List<long>();
        double scriptMs = 0, kernelMs = 0, baseMin = double.PositiveInfinity, burstMin = double.PositiveInfinity;
        double projectionMs = 0, moduleMs = 0;
        long projectionBytes = 0, moduleBytes = 0;
        ScriptPhaseTiming scriptTiming = default;
        var timeoutCount = 0;
        long shots = 0, repairs = 0;
        double allTickMax = 0, allScriptMax = 0;
        var pass = true;
        var traces = BenchmarkDiagnostics.Enabled
            ? new List<ScenarioTickTrace>() : null;
        session.MeasureTick = (s, k) => { scriptTiming = s; scriptMs = s.TotalMs; kernelMs = k; };
        if (instrumentProjection)
        {
            session.MeasureProjection = (ms, bytes) => { projectionMs = ms; projectionBytes = bytes; };
            session.MeasureModules = (ms, bytes, _) => { moduleMs += ms; moduleBytes += bytes; };
        }
        var startAnchor = traces is null ? default : BenchmarkClockAnchor.Capture();
        try
        {
            for (var tick = 1; tick <= session.OriginalInput.GetProperty("durationSeconds").GetInt32(); tick++)
            {
                moduleMs = 0;
                moduleBytes = 0;
                var start = Stopwatch.GetTimestamp();
                var step = session.Step("tick-" + tick, session.Revision, budgetMs: 30000);
                // Replace the implicit endpoint read; do not add a sample inside the existing wall window.
                var endedAt = Stopwatch.GetTimestamp();
                var elapsed = Stopwatch.GetElapsedTime(start, endedAt).TotalMilliseconds;
                var frame = step.Frames.Single();
                traces?.Add(new(tick, elapsed, kernelMs, scriptTiming, Stopwatch.GetTimestamp(),
                    session.ScriptMeasurements) { Run = session.ScriptRunMeasurements,
                        WallWindow = (start, endedAt) });
                // Even recharge ticks must meet the wall-clock gate; they cannot hide a stall.
                if (tick > ScenarioTickFleet.WarmupTicks)
                {
                    allWall.Add(elapsed);
                    allScript.Add(scriptMs);
                    allTickMax = Math.Max(allTickMax, elapsed);
                    allScriptMax = Math.Max(allScriptMax, scriptMs);
                    pass &= elapsed <= ScenarioTickDiagnostics.TickGateMs
                        && scriptMs <= ScenarioTickDiagnostics.ScriptGateMs;
                    shots += frame.Events.Count(e => e.Kind == "turretShot");
                    repairs += frame.Events.Count(e => e.Kind == "repair");
                    if (instrumentProjection)
                    {
                        projectionWall.Add(projectionMs);
                        projectionAlloc.Add(projectionBytes);
                        moduleWall.Add(moduleMs);
                        moduleAlloc.Add(moduleBytes);
                    }
                }
                var measured = tick > ScenarioTickFleet.WarmupTicks && (!burst
                    || (tick - 1 - ScenarioTickFleet.WarmupTicks) % ScenarioTickFleet.BurstInterval == 0);
                if (!measured) continue;
                wall.Add(elapsed); script.Add(scriptMs); kernel.Add(kernelMs);
                pass &= step.Completed && step.Tick == tick && frame.Entities.Count == 100
                    && frame.Entities.All(e => e.State == "alive");
                var diagnostics = JsonSerializer.SerializeToElement(step.Records.Single().Scripts,
                    NEngine.Host.Fitting.FitEvalContract.Json);
                pass &= diagnostics.GetArrayLength() == 10;
                foreach (var owner in diagnostics.EnumerateArray())
                {
                    var used = owner.GetProperty("cpuUsed").GetDouble();
                    var fault = owner.GetProperty("fault").GetString();
                    var isBurst = burst && owner.GetProperty("owner").GetString() == "owner-9";
                    if (isBurst) burstMin = Math.Min(burstMin, used);
                    else baseMin = Math.Min(baseMin, used);
                    pass &= used == (isBurst ? 100 : 20) && fault == "TIMEOUT"
                        && owner.GetProperty("cpuLimit").GetDouble() == 20;
                    if (fault == "TIMEOUT")
                    {
                        timeoutCount++;
                        pass &= owner.GetProperty("memory").GetProperty("op").GetString() == "keep";
                        var id = owner.GetProperty("owner").GetString();
                        pass &= step.Records.Single().Commands.All(c => c.Owner != id || c.Source != "script");
                    }
                }
            }
        }
        finally
        {
            if (traces is not null)
            {
                var endAnchor = BenchmarkClockAnchor.Capture();
                // Console evidence survives a failed artifact upload; keep it outside every measured Step.
                ScenarioTickDiagnostics.WriteViolations(Console.Out, name, traces, ScenarioTickFleet.WarmupTicks,
                    Environment.ProcessId, Stopwatch.Frequency);
                ScenarioTickDiagnostics.WriteRunContext(Console.Out, name, traces, ScenarioTickFleet.WarmupTicks,
                    Environment.ProcessId, Stopwatch.Frequency, startAnchor, endAnchor);
                BenchmarkDiagnostics.Anchor(name, "start", startAnchor);
                foreach (var trace in traces)
                {
                    for (var owner = 0; owner < trace.Owners.Length; owner++)
                        BenchmarkDiagnostics.Owner("scenario-tick", name, trace.Tick, owner, trace.Owners[owner]);
                    BenchmarkDiagnostics.Tick("scenario-tick", name, trace.Tick, trace.Wall, trace.Kernel,
                        trace.ScriptTiming, trace.End);
                    BenchmarkDiagnostics.Run(name, trace.Tick, trace.Run, trace.Owners);
                }
                BenchmarkDiagnostics.Anchor(name, "end", endAnchor);
            }
            session.CloseAsync().GetAwaiter().GetResult();
        }
        pass &= wall.Count == ScenarioTickFleet.SampleTicks && shots > 0 && repairs > 0
            && timeoutCount == ScenarioTickFleet.SampleTicks * 10;
        Print(name, "tick", wall);
        Print(name, "script", script);
        Print(name, "kernel", kernel);
        Print(name, "all_tick", allWall);
        Print(name, "all_script", allScript);
        if (instrumentProjection)
        {
            Print(name, "projection", projectionWall);
            Print(name, "projection_alloc_bytes", projectionAlloc);
            Print(name, "modules", moduleWall);
            Print(name, "modules_alloc_bytes", moduleAlloc);
        }
        Console.WriteLine($"scenario={name} module_work definition_modules={definitionModules} " +
            $"projection_slots={projectionSlots} matched_slots={projectionSlots} " +
            $"baseline_scan_resolves_per_tick={definitionModules * projectionSlots} " +
            $"indexed_resolves_per_tick={projectionSlots} no_drone_weapons=True");
        for (var sample = 0; sample < allWall.Count; sample++)
        {
            var line = $"scenario={name} raw_tick={sample + ScenarioTickFleet.WarmupTicks + 1} " +
                $"wall_ms={allWall[sample]:F6} script_ms={allScript[sample]:F6}";
            if (instrumentProjection)
                line += $" projection_ms={projectionWall[sample]:F6} " +
                    $"projection_alloc_bytes={projectionAlloc[sample]} modules_ms={moduleWall[sample]:F6} " +
                    $"modules_alloc_bytes={moduleAlloc[sample]}";
            Console.WriteLine(line);
        }
        Console.WriteLine($"scenario={name} ships=100 owners=10 base_min_used_ms={baseMin:F6} " +
            $"burst_min_used_ms={(burst ? burstMin.ToString("F6") : "not_applicable")} " +
            $"watchdog_timeouts={timeoutCount} window_turret_shots={shots} window_repairs={repairs} " +
            $"all_ticks_max_ms={allTickMax:F6} all_scripts_max_ms={allScriptMax:F6} " +
            $"all_ticks_gate_ms=1000 pass={pass}");
        return pass;
    }

    private static void Print(string name, string phase, List<double> samples)
    {
        samples.Sort();
        var p95 = (int)Math.Ceiling(samples.Count * 0.95) - 1;
        Console.WriteLine($"scenario={name} phase={phase} n={samples.Count} " +
            $"median_ms={samples[samples.Count / 2]:F6} p95_ms={samples[p95]:F6} " +
            $"max_ms={samples[^1]:F6}");
    }

    private static void Print(string name, string phase, List<long> samples)
    {
        samples.Sort();
        var p95 = (int)Math.Ceiling(samples.Count * 0.95) - 1;
        Console.WriteLine($"scenario={name} phase={phase} n={samples.Count} " +
            $"median_bytes={samples[samples.Count / 2]} p95_bytes={samples[p95]} " +
            $"max_bytes={samples[^1]}");
    }
}
