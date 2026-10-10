using NEngine.Host;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class CombatBenchmarkSuiteTests
{
    [Fact]
    public void Focus_has_99_writers_and_a_repair_only_surviving_target()
    {
        var session = Case("focus").Compile(Shared.Data);
        var weapons = session.Definition.Modules.ToArray().Where(m => m.Kind == ModuleKind.Turret).ToArray();
        Assert.Equal(99, weapons.Select(m => m.Ship).Distinct().Count());
        Assert.All(weapons, m => Assert.Equal(99, m.Target));
        Assert.Single(session.Definition.Modules.ToArray(), m => m.Ship == 99);
        Assert.Equal(1e9, session.Definition.Ships[99].Hull.Hitpoints);
    }

    [Fact]
    public void Dense_fleets_start_inside_sphere_and_target_enemies_at_every_scale()
    {
        foreach (var scenario in CombatBenchmarkSuite.Cases.Where(c => c.Name.StartsWith("scale-")))
        {
            var session = scenario.Compile(Shared.Data);
            Assert.Equal(scenario.Ships, session.Definition.Ships.Length);
            foreach (var ship in session.Definition.Ships)
                Assert.InRange(ship.Position.Length(), 0, 5000);
            foreach (var module in session.Definition.Modules)
                if (module.Kind == ModuleKind.Turret)
                    Assert.NotEqual(session.Definition.Ships[module.Ship].Team,
                        session.Definition.Ships[module.Target].Team);
        }
    }

    [Fact]
    public void Mixed_has_four_hull_shapes_and_both_repair_layers()
    {
        var session = Case("mixed").Compile(Shared.Data);
        Assert.Equal(4, session.Definition.Ships.ToArray().Select(s => s.SignatureRadius).Distinct().Count());
        var modules = session.Definition.Modules.ToArray();
        Assert.Contains(modules, m => m.Kind == ModuleKind.LocalRepair && m.RepairLayer == RepairLayer.Shield);
        Assert.Contains(modules, m => m.Kind == ModuleKind.LocalRepair && m.RepairLayer == RepairLayer.Armor);
        Assert.True(modules.Where(m => m.Kind == ModuleKind.Turret).Select(m => m.Profile).Distinct().Count() >= 4);
    }

    [Fact]
    public void Staggering_spreads_the_same_fleet_and_reduces_measured_event_spikes()
    {
        var burst = Case("burst").Compile(Shared.Data);
        var staggered = Case("staggered").Compile(Shared.Data);
        Assert.Equal(burst.Definition.Modules.ToArray().Select(m => m with { HitSample = null }),
            staggered.Definition.Modules.ToArray().Select(m => m with { HitSample = null }));
        Assert.True(Peak(burst.Simulation) > 2 * Peak(staggered.Simulation));
    }

    [Fact]
    public void Blob_geometry_straddles_optimal_and_footprint_is_read_only()
    {
        var session = Case("blob").Compile(Shared.Data);
        var modules = session.Definition.Modules.ToArray().Where(m => m.Kind == ModuleKind.Turret).ToArray();
        double Distance(NEngine.Rules.Eve.Combat.FittedModule m) =>
            (session.Definition.Ships[m.Ship].Position - session.Definition.Ships[m.Target].Position).Length();
        Assert.Contains(modules, m => Distance(m) > m.Range);
        Assert.Contains(modules, m => Distance(m) < m.Range);
        var simulation = new Simulation(session.Simulation);
        var before = simulation.StateHash();
        var footprint = simulation.Footprint();
        Assert.True(footprint.PendingEvents > 0);
        Assert.Equal(9, footprint.Tables); // One motion attribute table moved; the fitted owner also owns handles.
        Assert.Equal(9 * session.Definition.EntityCount, footprint.TableRows);
        Assert.Equal(before, simulation.StateHash());
    }

    private static CombatBenchmarkCase Case(string name) => CombatBenchmarkSuite.Cases.Single(c => c.Name == name);

    private static long Peak(AdmittedSimulation definition)
    {
        var simulation = new Simulation(definition);
        simulation.AdvanceTo(60_000_000);
        simulation.DrainEvents();
        long peak = 0;
        for (var i = 61; i <= 90; i++)
        {
            var before = simulation.ProcessedEvents;
            simulation.AdvanceTo(i * 1_000_000L);
            peak = Math.Max(peak, simulation.ProcessedEvents - before);
            simulation.DrainEvents();
        }
        return peak;
    }
}
