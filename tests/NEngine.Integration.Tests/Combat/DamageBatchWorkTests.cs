using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Integration.Tests.Combat.Capture;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Defense;
using Xunit;

namespace NEngine.Integration.Tests.Combat;

[Collection("Combat")]
public sealed class DamageBatchWorkTests
{
    [Fact]
    public void Idle_ships_add_no_hit_visits_target_visits_or_sort_work()
    {
        var baseline = Run(0);
        var expanded = Run(257);
        Assert.Equal(baseline.Events, expanded.Events);
        Assert.Equal(baseline.Work, expanded.Work);
        Assert.Equal(6, baseline.Work.Batches);
        Assert.Equal(48, baseline.Work.Hits);
        Assert.Equal(24, baseline.Work.Targets);
        Assert.InRange(baseline.Work.Comparisons, 1, 32 * baseline.Work.Hits);
    }

    private static (DamageBatchWork Work, CapturedEvent[] Events) Run(int idleShips)
    {
        var names = new[] { "alpha", "beta", "gamma", "zeta" };
        var ships = new List<CombatShipInput>();
        for (var i = 0; i < names.Length; i++)
        {
            var first = names[(i + 1) % names.Length];
            var second = names[(i + 2) % names.Length];
            ships.Add(CombatTestScenarios.Ship(names[i], 1000000,
                [CombatTestScenarios.Gun("gun-a", first), CombatTestScenarios.Gun("gun-b", second)]) with
            {
                Position = new(i * 100, 0, 0), LockedTargets = [first, second],
            });
        }
        for (var i = 0; i < idleShips; i++)
            ships.Add(CombatTestScenarios.Ship("zz-idle-" + i, 1000000, []));
        var admitted = CombatAdmission.Compile(new(17, ships)).Value!;
        var simulation = new Simulation(admitted.Simulation);
        simulation.AdvanceTo(5_000_000);
        var events = simulation.DrainEvents().Select(e => CombatEventText.Of(e, admitted.Definition)).ToArray();
        var work = simulation.Api<DefenseApi>(EveModules.Id(EveModule.Defense)).Work;
        Assert.Equal(events.Count(e => e.Kind == "DamageRequested"), work.Hits);
        Assert.Equal(events.Count(e => e.Kind == "LayeredDamageResolved"), work.Targets);
        return (work, events);
    }
}
