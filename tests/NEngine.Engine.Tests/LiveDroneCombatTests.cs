using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Host.CombatReplay;
using NEngine.Kernel.Admission;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Targeting;
using NEngine.Rules.Eve.Combat.Turrets;
using Xunit;

namespace NEngine.Engine.Tests;

// Cross-mechanism engine regressions, not captured observations or additional ne-check reference credit.
[Collection<MotionAllocationCollection>]
public sealed class LiveDroneCombatTests
{
    private static CombatSession Session(bool painter, bool signalFirst = false,
        string amplifier = "Drone Damage Amplifier II")
    {
        var fit = CombatReplaySessionTests.Fit((painter ? "[Vexor, live]\n" : "[Tristan, live]\n")
            + "Small Armor Repairer II\n" + (signalFirst ? "Signal Amplifier II\nDrone Damage Amplifier II\n"
                : amplifier + "\nSignal Amplifier II\n") + "Target Painter II\nHobgoblin II x1\n");
        var input = new ScenarioInput(17, 120, [new("red", "Red", "#fff")],
            [new("a", "red", "A", fit), .. Enumerable.Range(0, 10).Select(i => new ScenarioShip("t" + i,
                "red", "T" + i, CombatReplaySessionTests.Fit(painter && i == 0
                    ? "[Rifter, painted]\n" : "[Raven, tank]\n")))]);
        var initial = new ScenarioBuilder(input).State;
        initial = new(initial.Ships.Select(s => s.Id == "a" ? s with { Locks = ["t0"],
            Modules = s.Modules.Select(m => m.Path == "low:0" ? m with { State = ModuleState.Overload }
                : m.Path == "med:0" ? m with { State = painter ? ModuleState.Active : ModuleState.Online,
                    TargetId = painter ? "t0" : null } : m).ToArray(), Drones = [new("drone:0", 1, "t0")] }
            : s with { Position = new(painter && s.Id == "t0" ? 820 : 1000, 0, 0),
                Velocity = painter && s.Id == "t0" ? new(-1300, 500, 0) : Vec3.Zero }).ToArray());
        var setup = ScenarioAdmission.Compile(Shared.Data, new(Shared.Data), input, initial, null);
        var result = CombatAdmission.Compile(new(17, setup.Bodies.Select(s => s.Id == "a" ? s with
            { InitialModuleHitpoints = new Dictionary<string, double> { ["low:1"] = .1, ["low:2"] = .1 } }
            : s).ToArray()), replayProjection: true);
        Assert.True(result.Accepted, result.Location);
        return result.Value!;
    }

    [Fact] public void Painter_signature_is_used_by_the_independent_drone_attack()
    {
        var session = Session(true); var sim = new Simulation(session.Simulation); sim.AdvanceTo(1000000);
        var d = session.Definition; var drone = d.Drone(0); var target = d.Ship(1);
        var entity = d.Module(d.Drones[0].Weapon); var view = sim.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        var weapon = view.Resolve(entity); var space = sim.Api<SpaceApi>(EveModules.Id(EveModule.Space));
        var a = space.Read(drone); var b = space.Read(target);
        var angular = TurretMath.Angular(a.Position, a.Velocity, b.Position, b.Velocity, out var distance);
        var chance = TurretMath.Chance(distance, angular, view.Signature(target), weapon.Range, weapon.Tracking,
            weapon.SignatureResolution, weapon.Falloff);
        var oldChance = TurretMath.Chance(distance, angular, d.Ships[1].SignatureRadius,
            weapon.Range, weapon.Tracking, weapon.SignatureResolution, weapon.Falloff);
        var sample = weapon.TargetSamples![1].Sample(1);
        Assert.True(oldChance <= sample && sample < chance); // Frozen signature misses; settled signature hits.
        Assert.True(weapon.Damage > 0);
        Assert.Equal(TurretMath.Roll(chance, sample, weapon.Damage).Applied,
            Assert.Single(sim.DrainEvents(), e => e.Source == drone && e.Code == (int)EveEvent.TurretResolved).Value);
        Assert.Equal(0, weapon.Ship); // Body index1 is the drone, never the carrier's attribute owner.
    }

    [Fact] public void Tracking_enhancer_burnout_reads_live_slots_and_replays_without_hot_path_allocation()
    {
        var session = Session(false, amplifier: "Omnidirectional Tracking Enhancer II");
        new Simulation(session.Simulation).AdvanceTo(120000000);
        var sim = new Simulation(session.Simulation); sim.AdvanceTo(60000000);
        var entity = session.Definition.Module(session.Definition.Drones[0].Weapon);
        var view = sim.Api<FittedApi>(EveModules.Id(EveModule.Fitted)); var before = view.Resolve(entity);
        var saved = sim.Capture();
        using (var allocation = new AllocationMeasurement())
        { sim.AdvanceTo(120000000); Assert.Equal(0, allocation.AllocatedBytes); }
        var after = view.Resolve(entity);
        Assert.True(after.Tracking < before.Tracking); Assert.True(after.Range < before.Range);
        Assert.True(after.Falloff < before.Falloff);
        var events = sim.DrainEvents(); var hash = sim.StateHash();
        sim.Restore(saved); sim.AdvanceTo(120000000);
        Assert.Equal(hash, sim.StateHash()); Assert.Equal(events, sim.DrainEvents());
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Passive_burnout_changes_paid_drone_damage_or_new_lock_admission(bool signalFirst)
    {
        var session = Session(false, signalFirst); var d = session.Definition;
        var sim = new Simulation(session.Simulation);
        var view = sim.Api<FittedApi>(EveModules.Id(EveModule.Fitted)); var ship = d.Ship(0);
        var entity = d.Module(d.Drones[0].Weapon); var before = view.Resolve(entity).Damage;
        var locks = sim.Api<TargetingApi>(EveModules.Id(EveModule.Targeting)); var limit = locks.Maximum(ship);
        sim.AdvanceTo(120000000); var events = sim.DrainEvents();
        var heat = d.Ships[0].Fitted!.Thermal!; var after = view.Resolve(entity).Damage;
        var burn = events.First(e => e.Code == (int)EveEvent.ModuleBurnedOut
            && heat.Members[e.Reason].Path == "low:1").TimeUs;
        if (!signalFirst)
        {
            Assert.True(after < before);
            Assert.Contains(events, e => e.Code == (int)EveEvent.WeaponSampled && e.Source == d.Drone(0)
                && e.TimeUs < burn && e.Value == before);
            Assert.Contains(events, e => e.Code == (int)EveEvent.WeaponSampled && e.Source == d.Drone(0)
                && e.TimeUs > burn && e.Value == after);
            return;
        }
        Assert.True(locks.Maximum(ship) < limit);
        // Only one existing lock: this does not decide the unresolved over-reduced-limit boundary.
        var maximum = locks.Maximum(ship);
        var seeds = Enumerable.Range(2, maximum).Select(t => new EventSeed(120000001,
            EvePhases.Id(EvePhase.OrdinaryActivation), t, EveModules.Id(EveModule.Targeting), 1, ship, t, 0));
        Assert.True(sim.Enqueue(FutureInputAdmission.Compile(session.Simulation, 120000000, seeds.ToArray()).Value!));
        var saved = sim.Capture(); sim.AdvanceTo(121000000); var hash = sim.StateHash();
        var outcomes = sim.DrainEvents();
        Assert.Single(outcomes, e => e.Code == (int)EveEvent.CommandRejected && e.Reason == (int)EveReason.LockLimit);
        sim.Restore(saved); sim.AdvanceTo(121000000); Assert.Equal(hash, sim.StateHash());
        Assert.Equal(outcomes, sim.DrainEvents());
    }
}
