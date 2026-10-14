using System.Diagnostics;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Space;

namespace NEngine.Host;

internal static class CombatBenchmarkMeasurement
{
    internal static CombatBenchmarkResult Measure(CombatSession session, int ticks, bool soak, string name, int run)
    {
        var simulation = new Simulation(session.Simulation);
        var workload = true;
        var shots = new long[session.Definition.Ships.Length];
        var repairs = new long[shots.Length];
        simulation.AdvanceTo(0);
        foreach (var item in simulation.DrainEvents())
        {
            workload &= item.Code != (int)EveEvent.ActivationFailed;
            Track(item, shots, repairs);
        }
        for (var tick = 1; tick <= CombatBenchmark.WarmupTicks; tick++)
        {
            simulation.AdvanceTo(tick * 1_000_000L);
            foreach (var item in simulation.DrainEvents())
            {
                workload &= item.Code != (int)EveEvent.ActivationFailed;
                Track(item, shots, repairs);
            }
        }
        var times = new double[ticks];
        var timestamps = BenchmarkDiagnostics.Enabled ? new long[ticks] : null;
        var allocations = new long[ticks];
        var events = new long[ticks];
        var queue = new int[ticks];
        var armed = new bool[shots.Length];
        var repairing = new bool[shots.Length];
        var reloadable = false;
        foreach (var module in session.Definition.Modules)
        {
            armed[module.Ship] |= module.Kind == ModuleKind.Turret && module.Active;
            repairing[module.Ship] |= module.Kind == ModuleKind.LocalRepair && module.Active;
            if (module.Kind == ModuleKind.Turret && module.Active && module.AutomaticReload)
                reloadable |= (ticks + CombatBenchmark.WarmupTicks) * 1_000_000L / module.CycleUs > module.Ammo;
        }
        long hits = 0, reloads = 0;
        double damage = 0, repaired = 0;
        var processedBefore = simulation.ProcessedEvents;
        var space = simulation.Api<SpaceApi>(EveModules.Id(EveModule.Space));
        var defense = simulation.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        var positions = new Vec3[shots.Length];
        for (var i = 0; i < positions.Length; i++) positions[i] = space.Read(session.Definition.Ship(i)).Position;
        var initial = simulation.Footprint();
        _ = Stopwatch.GetTimestamp();
        _ = GC.GetAllocatedBytesForCurrentThread();
        for (var tick = 0; tick < ticks; tick++)
        {
            var end = (CombatBenchmark.WarmupTicks + tick + 1) * 1_000_000L;
            var before = simulation.ProcessedEvents;
            using var allocation = new AllocationMeasurement();
            var start = Stopwatch.GetTimestamp();
            simulation.AdvanceTo(end);
            var elapsed = Stopwatch.GetTimestamp() - start;
            allocations[tick] = allocation.AllocatedBytes;
            times[tick] = elapsed * 1000.0 / Stopwatch.Frequency;
            if (timestamps is not null) timestamps[tick] = start + elapsed;
            events[tick] = simulation.ProcessedEvents - before;
            foreach (var item in simulation.DrainEvents())
            {
                Track(item, shots, repairs);
                if (item.Code == (int)EveEvent.DamageRequested) { hits++; damage += item.Value; }
                if (item.Code == (int)EveEvent.ReloadCompleted) reloads++;
                if (item.Code == (int)EveEvent.RepairApplied)
                {
                    repaired += item.Value;
                }
                if (item.Code == (int)EveEvent.ActivationFailed) workload = false;
            }
            for (var i = 0; i < positions.Length; i++)
            {
                var ship = session.Definition.Ship(i);
                var position = space.Read(ship).Position;
                workload &= defense.InSpace(ship) && position != positions[i];
                workload &= (!armed[i] || end - shots[i] <= 30_000_000)
                    && (!repairing[i] || end - repairs[i] <= 30_000_000);
                positions[i] = position;
            }
            var footprint = simulation.Footprint();
            queue[tick] = footprint.PendingEvents;
            workload &= footprint.Tables == initial.Tables && footprint.TableRows == initial.TableRows
                && footprint.PendingEvents <= 2 * session.Definition.Modules.Length + 1;
        }
        workload &= hits > 0 && damage > 0;
        if (ticks >= CombatBenchmark.MeasurementTicks)
            workload &= (!reloadable || reloads > 0) && repaired > 0;
        var windows = soak ? CombatBenchmarkWindow.Build(times, queue, initial.Tables, initial.TableRows) : [];
        if (BenchmarkDiagnostics.Enabled)
            for (var tick = 0; tick < ticks; tick++)
                BenchmarkDiagnostics.Tick("combat", name + "-run-" + run, tick + 1, times[tick], times[tick], 0,
                    timestamps![tick]);
        return new(times, allocations, simulation.StateHash(), workload, hits, reloads, damage, repaired,
            simulation.ProcessedEvents - processedBefore, events, windows);
    }

    private static void Track(in DomainEvent item, long[] shots, long[] repairs)
    {
        if (item.Code == (int)EveEvent.TurretResolved) shots[item.Source.Index] = item.TimeUs;
        if (item.Code == (int)EveEvent.RepairApplied) repairs[item.Source.Index] = item.TimeUs;
    }
}
