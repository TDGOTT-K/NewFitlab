using System.Runtime.InteropServices;
using System.Security.Cryptography;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;

namespace NEngine.Host;

/// <summary>Single-threaded suite over the normal combat engine, with every-tick time/allocation gates.</summary>
public static class CombatBenchmark
{
    public const int WarmupTicks = 60;
    public const int MeasurementTicks = 600;
    public const double MaximumMilliseconds = 1000;
    public const double DesignMilliseconds = 200;
    public const string ExpectedHash = "FBE7B4F1B0F4060014341F858ABB80F83FF69F39EE4C6563560DDC81CDA0A1AC";

    public static int Run(string root, bool smoke = false)
    {
        var data = StaticData.LoadDefault(root);
        Identity(data);
        Console.WriteLine($"mode={(smoke ? "smoke (short windows)" : "full gate")} " +
            $"warmup_s={WarmupTicks} tick_s=1 runs=2 limit_max_ms={MaximumMilliseconds} " +
            $"design_target_ms={DesignMilliseconds} limit_allocated_bytes_per_tick=0");
        Console.WriteLine("timed scope=Simulation.AdvanceTo(next second), including queue events, motion, " +
            "thrust commands, settling, combat commands and event digest; " +
            "excludes admission, construction, event drain, validation, state hash and reporting");
        Console.WriteLine("pairs/soak=unchanged 50 isolated moving Dominix pairs, 30 km separation, 100 km spacing; " +
            "other fleets=10 km initial sphere, rotating thrust (60 s), fitted cap/tanks, 1e9 fixture hull HP; " +
            "dense fleets=Ion Blaster Cannon II/Antimatter L (short optimal exercises falloff)");
        Console.WriteLine("focus=99 attackers/1 repair-only target; blob/scale=2 teams, fixed enemy permutation; " +
            "burst/staggered=same blob fleet, initial cycle phases aligned/evenly spread; " +
            "mixed=Dominix/Rifter/Rupture/Moa, armor/shield, hybrid/projectile ammo");
        var scales = new List<(int Ships, CombatBenchmarkResult First, CombatBenchmarkResult Second)>();
        var passed = true;
        foreach (var scenario in CombatBenchmarkSuite.Cases)
        {
            var session = scenario.Compile(data);
            var ticks = smoke ? CombatBenchmarkSuite.SmokeTicks : scenario.Ticks;
            Console.WriteLine($"scenario={scenario.Name} ships={scenario.Ships} " +
                $"modules={session.Definition.Modules.Length} seed={session.Definition.Seed} measured_ticks={ticks}");
            var first = CombatBenchmarkMeasurement.Measure(session, ticks, scenario.Name == "soak", scenario.Name, 1);
            var second = CombatBenchmarkMeasurement.Measure(session, ticks, scenario.Name == "soak", scenario.Name, 2);
            Print(scenario.Name, 1, first);
            Print(scenario.Name, 2, second);
            var expected = smoke ? scenario.SmokeHash : scenario.Hash;
            var deterministic = first.Hash == second.Hash;
            var baseline = first.Hash == expected && second.Hash == expected;
            var valid = first.Passed && second.Passed && deterministic && baseline;
            passed &= valid;
            Console.WriteLine($"scenario={scenario.Name} expected_hash={expected} baseline_match={baseline} " +
                $"deterministic={deterministic} result={(valid ? "PASS" : "FAIL")}");
            if (scenario.Name.StartsWith("scale-", StringComparison.Ordinal))
                scales.Add((scenario.Ships, first, second));
        }
        for (var i = 0; i < scales.Count; i++)
        {
            var current = scales[i];
            var ratio1 = i == 0 ? 1 : CombatBenchmarkResult.GrowthRatio(
                scales[i - 1].First.Mean, scales[i - 1].Ships, current.First.Mean, current.Ships);
            var ratio2 = i == 0 ? 1 : CombatBenchmarkResult.GrowthRatio(
                scales[i - 1].Second.Mean, scales[i - 1].Ships, current.Second.Mean, current.Ships);
            Console.WriteLine($"scale N={current.Ships} run1_ms_per_tick={current.First.Mean:F6} " +
                $"run2_ms_per_tick={current.Second.Mean:F6} normalized_growth_run1={ratio1:F3} " +
                $"normalized_growth_run2={ratio2:F3} superlinear_flag={ratio1 > 1.5 && ratio2 > 1.5} " +
                "(flag threshold: >1.5x cost per ship in both runs; diagnostic, not a gate)");
        }
        Console.WriteLine($"suite_result={(passed ? "PASS" : "FAIL")}");
        return passed ? 0 : 1;
    }

    private static void Print(string name, int run, CombatBenchmarkResult result)
    {
        Console.WriteLine($"scenario={name} run={run} temperature={(run == 1 ? "cold" : "repeat")} " +
            $"mean_ms={result.Mean:F6} p50_ms={result.P50:F6} p99_ms={result.P99:F6} max_ms={result.Maximum:F6} " +
            $"design_target_met={result.Maximum <= DesignMilliseconds} " +
            $"allocated_bytes_total={result.Allocated} allocated_bytes_max_tick={result.MaximumAllocated} " +
            $"workload_valid={result.Workload}");
        Console.WriteLine($"scenario={name} run={run} events_per_tick={result.EventsPerTick:F2} " +
            $"events_max_tick={result.MaximumEvents} processed_events={result.ProcessedEvents} hits={result.Hits} " +
            $"reloads={result.Reloads} requested_damage={result.Damage:R} applied_repair={result.Repaired:R} " +
            $"hash={result.Hash}");
        if (result.Windows.Length == 0) return;
        foreach (var window in result.Windows)
            Console.WriteLine($"scenario={name} run={run} measured_ticks={window.Start}-{window.End} " +
                $"mean_ms={window.Mean:F6} queue_min={window.QueueMin} queue_max={window.QueueMax} " +
                $"tables={window.Tables} table_rows={window.Rows}");
        Console.WriteLine($"scenario={name} run={run} time_drift_flag={result.TimeDrift} " +
            $"queue_growth_flag={result.QueueGrowth} (time flag: last block >2x first; diagnostic, not a gate)");
    }

    private static void Identity(StaticData data)
    {
        Console.WriteLine($"sde_build={data.Build} sde_source_sha256={data.SourceSha256}");
        Console.WriteLine($"machine={Environment.MachineName} os={RuntimeInformation.OSDescription} " +
            $"architecture={RuntimeInformation.ProcessArchitecture} processors={Environment.ProcessorCount} " +
            $"runtime={RuntimeInformation.FrameworkDescription} server_gc={System.Runtime.GCSettings.IsServerGC} " +
            $"gc_latency={System.Runtime.GCSettings.LatencyMode}");
        var cpu = Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "see runner inventory";
        Console.WriteLine($"cpu={cpu}");
        Type[] types = [typeof(CombatBenchmark), typeof(Simulation), typeof(CombatAdmission),
            typeof(CombatDefinition), typeof(FitCompiler), typeof(StaticData)];
        foreach (var type in types)
        {
            var assembly = type.Assembly;
            var hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(assembly.Location))).ToLowerInvariant();
            Console.WriteLine($"engine={assembly.GetName().Name} sha256={hash}");
        }
    }
}
