using System.Diagnostics;
using NEngine.Admission.Combat;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using Xunit;

namespace NEngine.Integration.Tests.Combat;

/// <summary>
/// Early architecture probe for the 100-ship floor, not the formal B1 benchmark (no motion, drones or
/// scripts yet). The gate is deterministic: kernel work (processed queue events) must scale with active
/// module cycles, not with world size or elapsed ticks. Wall time is reported for the reviewer only,
/// because a shared test process cannot give stable timings (formal B1 runs on a quiet, pinned machine).
/// </summary>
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
        for (var t = 0L; t <= 300_000_000L; t += 1_000_000)
        {
            var tick = Stopwatch.StartNew();
            simulation.AdvanceTo(t);
            events += simulation.DrainEvents().Length;
            if (tick.Elapsed > worst) worst = tick.Elapsed;
        }
        output.WriteLine($"100 ships, 300 simulated s: {clock.Elapsed.TotalMilliseconds:F0} ms total, " +
            $"worst tick {worst.TotalMilliseconds:F2} ms, {simulation.ProcessedEvents} queue events, {events} outputs");
        // Turret cycle 1.242 s, repair 4.5 s: 300 turret and 100 repair modules over 300 s need at most
        // 300*(300/1.242+1) activations + reload events, plus repair activations and completions, plus one
        // damage batch per boundary. A design that scanned all entities per step would exceed this many times.
        var cycleBound = 300L * (long)(300 / 1.242 + 2) * 2 + 100L * (300 / 4 + 2) * 2 + 2 * 3000;
        Assert.InRange(simulation.ProcessedEvents, 1, cycleBound);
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
