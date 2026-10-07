using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using NEngine.Admission.Combat;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Space;

namespace NEngine.Host;

/// <summary>Single-threaded, every-tick wall time and allocation gate over the normal combat engine.</summary>
public static class CombatBenchmark
{
    public const int WarmupTicks = 60;
    public const int MeasurementTicks = 600;
    public const double MaximumMilliseconds = 1000;
    public const string ExpectedHash = "0AA12B03CEAB5C5D92494FE9C5B598ED85D39FDF86AD7A9FBA56D00490BED990";

    public static int Run(string root, bool smoke = false)
    {
        var data = StaticData.LoadDefault(root);
        var session = CombatBenchmarkScenario.Compile(data);
        Identity(data);
        var ticks = smoke ? 30 : MeasurementTicks;
        Console.WriteLine($"mode={(smoke ? "smoke (not full gate)" : "full gate")} " +
            $"ships={session.Definition.Ships.Length} modules={session.Definition.Modules.Length} " +
            $"seed={session.Definition.Seed}");
        Console.WriteLine("input=50 isolated moving Dominix pairs, all-V, 6 railguns + 1 armor repairer per ship; " +
            "30 km separation; 100 km pair spacing; full cap/shield/hull, 80% armor; prelocked opponent");
        Console.WriteLine($"eft_sha256={Convert.ToHexString(SHA256.HashData(
            Encoding.UTF8.GetBytes(CombatBenchmarkScenario.Eft))).ToLowerInvariant()}");
        var ship = session.Definition.Ships[0];
        Console.WriteLine($"fit_cap={ship.Capacitor.Capacity:R} recharge_s={ship.Capacitor.RechargeSeconds:R} " +
            $"armor={ship.Armor.Capacity:R} armor_resonances={ship.Armor.Resonances}");
        foreach (var module in session.Definition.Modules)
            if (module.Ship == 0)
                Console.WriteLine($"module={module.Id} cycle_us={module.CycleUs} cap_cost={module.CapacitorCost:R} " +
                    $"damage={module.Damage:R} repair={module.RepairAmount:R} magazine={module.ReloadCapacity}");
        Console.WriteLine($"warmup=[0,{WarmupTicks}] s; measured=({WarmupTicks},{WarmupTicks + ticks}] s; " +
            $"{ticks} consecutive 1 s ticks per run; 2 independent runs");
        Console.WriteLine("timed scope=Simulation.AdvanceTo(next second), including all intervening queue events, " +
            "motion, attribute settling, combat commands, and event digest; " +
            "excludes admission, construction, event drain, validation, state hash, and reporting");
        var first = Measure(session, ticks);
        var second = Measure(session, ticks);
        Print(1, first);
        Print(2, second);
        var deterministic = first.Hash == second.Hash;
        var baseline = smoke || first.Hash == ExpectedHash;
        var passed = first.Passed && second.Passed && deterministic && baseline;
        if (!smoke) Console.WriteLine($"expected_hash={ExpectedHash} baseline_match={baseline}");
        Console.WriteLine($"deterministic={deterministic} limit_max_ms={MaximumMilliseconds} " +
            $"limit_allocated_bytes_per_tick=0 result={(passed ? "PASS" : "FAIL")}");
        return passed ? 0 : 1;
    }

    private static CombatBenchmarkResult Measure(CombatSession session, int ticks)
    {
        var simulation = new Simulation(session.Simulation);
        simulation.AdvanceTo(0);
        simulation.DrainEvents();
        for (var tick = 1; tick <= WarmupTicks; tick++)
        {
            simulation.AdvanceTo(tick * 1_000_000L);
            simulation.DrainEvents();
        }
        var times = new double[ticks];
        var allocations = new long[ticks];
        var shots = new int[CombatBenchmarkScenario.ShipCount];
        var repairs = new int[shots.Length];
        long hits = 0, reloads = 0;
        double damage = 0, repaired = 0;
        var processedBefore = simulation.ProcessedEvents;
        var space = simulation.Api<SpaceApi>(EveModules.Id(EveModule.Space));
        var defense = simulation.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        var positions = new Vec3[shots.Length];
        for (var i = 0; i < positions.Length; i++) positions[i] = space.Read(session.Definition.Ship(i)).Position;
        var workload = true;
        // Warm instrumentation before measuring, without entering a no-GC region or forcing collections.
        _ = Stopwatch.GetTimestamp();
        _ = GC.GetAllocatedBytesForCurrentThread();
        for (var tick = 0; tick < ticks; tick++)
        {
            var end = (WarmupTicks + tick + 1) * 1_000_000L;
            var allocated = GC.GetAllocatedBytesForCurrentThread();
            var start = Stopwatch.GetTimestamp();
            simulation.AdvanceTo(end);
            var elapsed = Stopwatch.GetTimestamp() - start;
            allocations[tick] = GC.GetAllocatedBytesForCurrentThread() - allocated;
            times[tick] = elapsed * 1000.0 / Stopwatch.Frequency;
            foreach (var item in simulation.DrainEvents())
            {
                if (item.Code == (int)EveEvent.TurretResolved) shots[item.Source.Index]++;
                if (item.Code == (int)EveEvent.DamageRequested) { hits++; damage += item.Value; }
                if (item.Code == (int)EveEvent.ReloadCompleted) reloads++;
                if (item.Code == (int)EveEvent.RepairApplied)
                {
                    repairs[item.Source.Index]++;
                    repaired += item.Value;
                }
                if (item.Code == (int)EveEvent.ActivationFailed) workload = false;
            }
            // Require all 100 ships to survive and move on every measured tick.
            for (var i = 0; i < positions.Length; i++)
            {
                var ship = session.Definition.Ship(i);
                var position = space.Read(ship).Position;
                workload &= defense.InSpace(ship) && position != positions[i];
                positions[i] = position;
            }
            // No late-window collapse into motion-only work: each ship fires and repairs in every 30 s block.
            if ((tick + 1) % 30 != 0) continue;
            for (var i = 0; i < shots.Length; i++) workload &= shots[i] > 0 && repairs[i] > 0;
            Array.Clear(shots);
            Array.Clear(repairs);
        }
        workload &= hits > 0 && damage > 0;
        if (ticks == MeasurementTicks) workload &= reloads > 0 && repaired > 0;
        return new(times, allocations, simulation.StateHash(), workload, hits, reloads, damage, repaired,
            simulation.ProcessedEvents - processedBefore);
    }

    private static void Print(int run, CombatBenchmarkResult result)
    {
        Console.WriteLine($"run={run} max_ms={result.Maximum:F6} p99_ms={result.P99:F6} " +
            $"mean_ms={result.Mean:F6} allocated_bytes_total={result.Allocated} " +
            $"allocated_bytes_max_tick={result.MaximumAllocated} workload_valid={result.Workload}");
        Console.WriteLine($"run={run} processed_events={result.ProcessedEvents} hits={result.Hits} " +
            $"reloads={result.Reloads} requested_damage={result.Damage:R} applied_repair={result.Repaired:R} " +
            $"hash={result.Hash}");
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

/// <summary>Statistics retain every sample; nearest-rank P99 is descriptive, maximum is the gate.</summary>
public sealed class CombatBenchmarkResult
{
    public CombatBenchmarkResult(double[] times, long[] allocations, string hash, bool workload,
        long hits, long reloads, double damage, double repaired, long processedEvents)
    {
        Mean = times.Average();
        Array.Sort(times);
        Maximum = times[^1];
        P99 = times[(int)Math.Ceiling(times.Length * 0.99) - 1];
        Allocated = allocations.Sum();
        MaximumAllocated = allocations.Max();
        Hash = hash; Workload = workload; Hits = hits; Reloads = reloads;
        Damage = damage; Repaired = repaired; ProcessedEvents = processedEvents;
    }

    public double Maximum { get; }
    public double P99 { get; }
    public double Mean { get; }
    public long Allocated { get; }
    public long MaximumAllocated { get; }
    public string Hash { get; }
    public bool Workload { get; }
    public long Hits { get; }
    public long Reloads { get; }
    public double Damage { get; }
    public double Repaired { get; }
    public long ProcessedEvents { get; }
    public bool Passed => Maximum <= CombatBenchmark.MaximumMilliseconds && MaximumAllocated == 0 && Workload;
}
