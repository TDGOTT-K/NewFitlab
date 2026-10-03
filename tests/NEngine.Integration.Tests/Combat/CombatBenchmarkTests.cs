using System.Diagnostics;
using NEngine.Admission.Combat;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using Xunit;

namespace NEngine.Integration.Tests.Combat;

/// <summary>
/// Early architecture probe for the 100-ship floor, not the formal B1 benchmark (no motion, drones or
/// scripts yet). It answers one question now: does the kernel plus slice modules scale with active work
/// rather than world size? Real-EVE values come from a committed record so the work per cycle is real.
/// </summary>
public sealed class CombatBenchmarkTests(ITestOutputHelper output)
{
    [Fact]
    public void Hundred_ship_slice_stays_far_inside_the_kernel_budget()
    {
        var template = CombatRecord.Read("rifter-duel-falloff").Scenario();
        var scenario = Fleet(template, 100);
        var admitted = CombatAdmission.Compile(scenario);
        Assert.True(admitted.Accepted, admitted.Error + " at " + admitted.Location);
        var simulation = new Simulation(admitted.Value!.Simulation);
        simulation.AdvanceTo(10_000_000);
        simulation.DrainEvents();
        var worst = TimeSpan.Zero;
        var total = Stopwatch.StartNew();
        var allocated = GC.GetAllocatedBytesForCurrentThread();
        long events = 0;
        for (var t = 11_000_000L; t <= 300_000_000L; t += 1_000_000)
        {
            var tick = Stopwatch.StartNew();
            simulation.AdvanceTo(t);
            events += simulation.DrainEvents().Length;
            if (tick.Elapsed > worst) worst = tick.Elapsed;
        }
        var perTick = (GC.GetAllocatedBytesForCurrentThread() - allocated) / 290;
        output.WriteLine($"100 ships x 4 modules, 290 simulated s: total {total.Elapsed.TotalMilliseconds:F0} ms, " +
            $"worst tick {worst.TotalMilliseconds:F2} ms, {events} events, {perTick} B allocated per tick");
        // Kernel budget is 250 ms per tick (ARCHITECTURE.md §9); this slice must use a small fraction of it.
        Assert.True(worst < TimeSpan.FromMilliseconds(25), "worst tick " + worst);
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
