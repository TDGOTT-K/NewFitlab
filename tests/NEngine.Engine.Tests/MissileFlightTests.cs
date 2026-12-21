using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Missiles;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class MissileFlightTests
{
    [Fact]
    public void Pyfa_range_and_application_use_the_pinned_formulas()
    {
        // Sources: Pyfa 075d5c4 module.py:327-371 and launcher.py:32-62;
        // EVE University Missile mechanics oldid=224314 (fractional extra second).
        Assert.Equal(2_000d, MissileMath.Range(2.5, 1_000, 100, 10_000));
        Assert.Equal(2_000d, MissileMath.CalculateRange(1_000, 100, 10_000, 2.5));
        Assert.Equal(2, MissileMath.LifetimeSeconds(2.81, .9));
        Assert.Equal(3, MissileMath.LifetimeSeconds(2.81, .1));
        Assert.Equal(.25d, MissileMath.ApplicationMultiplier(25, 200, 100, 100, .5), 12);
        Assert.Equal(Math.Sqrt(.5), MissileMath.ApplicationMultiplier(200, 400, 100, 100, .5), 12);
        Assert.Equal(1d, MissileMath.ApplicationMultiplier(100, 0, 100, 100, .5));
    }

    [Fact]
    public void Missile_starts_at_zero_speed_and_impacts_after_integrated_flight()
    {
        var result = CombatAdmission.Compile(new(41, [Ship("alpha", 100), Ship("zeta", 1_000)]));
        Assert.True(result.Accepted, $"{result.Error}: {result.Location}");
        var simulation = new Simulation(result.Value!.Simulation);
        simulation.AdvanceTo(1_000_000);
        Assert.Equal(500d, simulation.Api<MissileApi>(EveModules.Id(EveModule.Missiles))
            .Read(result.Value.Definition.Module(0)).Position.X, 12);
        simulation.AdvanceTo(3_000_000);
        Assert.False(simulation.Api<MissileApi>(EveModules.Id(EveModule.Missiles))
            .Read(result.Value.Definition.Module(0)).Active);
        Assert.Equal(900d, simulation.Api<DefenseApi>(EveModules.Id(EveModule.Defense))
            .Hitpoints(result.Value.Definition.Ship(1), 3_000_000).Hull);
        Assert.Contains(simulation.DrainEvents(), e => e.Code == (int)EveEvent.MissileImpacted);
        Assert.Equal("1C231AF98B8E0F7AE286B5513C2FFC9F7ABF34C5FE465E998560A00CA4B550F8",
            simulation.StateHash());
    }

    [Fact]
    public void Missile_expires_without_contact_and_deals_no_damage()
    {
        var target = Ship("zeta", 100) with { Position = new(1_000_000, 0, 0) };
        var source = Ship("alpha", 100) with { LockRange = 2_000_000 };
        var result = CombatAdmission.Compile(new(42, [source, target]));
        Assert.True(result.Accepted, $"{result.Error}: {result.Location}");
        var simulation = new Simulation(result.Value!.Simulation);
        simulation.AdvanceTo(4_000_000);
        Assert.Equal(100d, simulation.Api<DefenseApi>(EveModules.Id(EveModule.Defense))
            .Hitpoints(result.Value.Definition.Ship(1), 4_000_000).Hull);
        Assert.Contains(simulation.DrainEvents(), e => e.Code == (int)EveEvent.MissileExpired);
        Assert.Equal("0778A05FE46EFC7D0C86B3D1D88225EBD0C35BE6987784456A09C4972EEA44B0",
            simulation.StateHash());
    }

    private static CombatShipInput Ship(string id, double hull) => new(id, id,
        id == "alpha" ? new(0, 0, 0) : new(2_000, 0, 0), Vec3.Zero, 100, 10_000, 1,
        100, 10, 100, 10, new(0, 0, new(1, 1, 1, 1)), new(0, 0, new(1, 1, 1, 1)),
        new(hull, hull, new(1, 1, 1, 1)), id == "alpha" ? ["zeta"] : [],
        id == "alpha" ? [new CombatModuleInput("launcher", ModuleKind.Missile, true, "zeta", 100,
            10_000_000, 0, 0, new(1, 0, 0, 0), Ammo: 1, AmmoPerActivation: 1, ReloadCapacity: 1,
            ReloadDurationUs: 1,
            Mass: 100, Agility: 10_000, MaxVelocity: 1_000, ExplosionDelayMs: 2_810,
            ExplosionRadius: 100, ExplosionVelocity: 100, DamageReductionFactor: .5)] : []);
}
