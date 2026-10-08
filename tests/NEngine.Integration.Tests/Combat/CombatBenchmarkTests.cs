using System.Diagnostics;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Defense;
using Xunit;

namespace NEngine.Integration.Tests.Combat;

/// <summary>
/// Early architecture probe for the 100-ship floor, not the formal B1 benchmark (no motion, drones or
/// scripts yet). The gate is deterministic: kernel work (processed queue events) must scale with active
/// module cycles, not with world size or elapsed ticks. Wall time is reported for the reviewer only,
/// because a shared test process cannot give stable timings (formal B1 runs on a quiet, pinned machine).
/// </summary>
[Collection("Combat")]
public sealed class CombatBenchmarkTests(ITestOutputHelper output)
{
    [Fact]
    public void Hundred_ship_slice_work_scales_with_active_cycles()
    {
        var template = CombatRecord.Read("rifter-duel-falloff").Scenario();
        var admitted = CombatAdmission.Compile(Fleet(template, 100));
        Assert.True(admitted.Accepted, admitted.Error + " at " + admitted.Location);
        var simulation = new Simulation(admitted.Value!.Simulation);
        var clock = Stopwatch.StartNew();
        var worst = TimeSpan.Zero;
        long events = 0;
        long hits = 0;
        long targets = 0;
        for (var t = 0L; t <= 300_000_000L; t += 1_000_000)
        {
            var tick = Stopwatch.StartNew();
            simulation.AdvanceTo(t);
            var emitted = simulation.DrainEvents();
            events += emitted.Length;
            hits += emitted.Count(e => e.Code == (int)EveEvent.DamageRequested);
            targets += emitted.Count(e => e.Code == (int)EveEvent.LayeredDamageResolved);
            if (tick.Elapsed > worst) worst = tick.Elapsed;
        }
        output.WriteLine($"100 ships, 300 simulated s: {clock.Elapsed.TotalMilliseconds:F0} ms total, " +
            $"worst tick {worst.TotalMilliseconds:F2} ms, {simulation.ProcessedEvents} queue events, {events} outputs");
        // Queue volume is one metric; actual batch visits and sorting comparisons are measured separately.
        var cycleBound = 300L * (long)(300 / 1.242 + 2) * 2 + 50L * (300 / 4 + 2) * 2 + 2 * 3000;
        Assert.InRange(simulation.ProcessedEvents, 1, cycleBound);
        var work = simulation.Api<DefenseApi>(EveModules.Id(EveModule.Defense)).Work;
        Assert.True(hits > 0);
        Assert.Equal(hits, work.Hits);
        Assert.Equal(targets, work.Targets);
        Assert.InRange(work.Batches, 1, work.Hits);
        Assert.InRange(work.Comparisons, 1, 32 * work.Hits);
        output.WriteLine($"Damage work: {work}");
    }

    /// <summary>Fifty pairs of the recorded duel, each pair 50 km from the next so pairs never interact.</summary>
    private static CombatScenario Fleet(CombatScenario duel, int ships)
    {
        var result = new List<CombatShipInput>();
        for (var pair = 0; pair < ships / 2; pair++)
        {
            var suffix = "-" + pair.ToString("D3", System.Globalization.CultureInfo.InvariantCulture);
            foreach (var ship in duel.Ships)
                result.Add(ship with
                {
                    Id = ship.Id + suffix, Team = ship.Team + suffix,
                    Position = ship.Position + new Vec3(0, pair * 50_000d, 0),
                    LockedTargets = ship.LockedTargets.Select(t => t + suffix).ToArray(),
                    Modules = ship.Modules.Select(m => m with { Target = m.Target is null ? null : m.Target + suffix })
                        .ToArray(),
                });
        }
        return new(duel.Seed, result);
    }
}
