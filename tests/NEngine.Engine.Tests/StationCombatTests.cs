using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Kernel.Runtime;
using NEngine.Kernel.Admission;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Station;
using NEngine.Rules.Eve.Combat.Targeting;
using NEngine.Rules.Eve.Combat.Turrets;
using NEngine.Rules.Eve.Combat.Repairs;
using NEngine.World;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection<MotionAllocationCollection>]
public sealed class StationCombatTests
{
    private static StationCombatCase Case => StationCombatCase.Read(Path.Combine(
        Path.GetFullPath("../../../../..", AppContext.BaseDirectory), "cases/combat/combat-station-resupply.json"));
    private static CombatScenario Scenario => Case.Scenario(Shared.Data);

    private static void Send(StationCombatSession session, long time, StationCommand command,
        long quantity = 0, int target = -1)
    {
        session.World.AdvanceTo(time);
        Assert.Equal(CommandResult.Queued, session.Submit(0, command, quantity, target));
        session.World.AdvanceTo(time + 1);
    }

    [Fact]
    public void Rule_case_passes_without_an_oracle_and_cannot_pass_with_changed_commands_or_duration()
    {
        Assert.Empty(Case.Failures(Shared.Data));
        Assert.NotEmpty((Case with { ServiceDurationUs = 4_000_000 }).Failures(Shared.Data));
        Assert.NotEmpty((Case with { Commands = Case.Commands[1..] }).Failures(Shared.Data));
        var results = Case.Run(Shared.Data);
        Assert.Equal(110, results["6000001/rifter/quantity"]);
        Assert.Equal(100, results["6000001/rifter/transferred"]);
        Assert.Equal(results["12000000/rifter/capacity"] - 110, results["12000000/rifter/transferred"]);
        Assert.Equal(42000001, results["12000001/rifter/protectionUntilUs"]);
        Assert.False(File.Exists(Path.Combine(Path.GetFullPath("../../../../..", AppContext.BaseDirectory),
            "cases/ref/legacy/combat-station-resupply.json")));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2_000_001)]
    [InlineData(5_000_001)]
    public void World_jobs_kernel_timers_inventory_and_queued_commands_restore_into_same_and_fresh_sessions(long at)
    {
        var session = new StationCombatSession(Scenario);
        if (at != 0)
        {
            Send(session, 0, StationCommand.Dock);
            Send(session, 1, StationCommand.Resupply, 100);
            session.World.AdvanceTo(at);
        }
        else Assert.Equal(CommandResult.Queued, session.Submit(0, StationCommand.Dock));
        var snapshot = session.World.Capture();
        var before = session.World.StateHash();
        session.World.AdvanceTo(6_000_000);
        var hash = session.World.StateHash();
        var events = session.Kernel.DrainEvents();
        var fresh = new StationCombatSession(new CombatSession(session.Definition, session.Kernel.Definition));
        foreach (var replay in new[] { session, fresh })
        {
            replay.World.Restore(snapshot);
            Assert.Equal(before, replay.World.StateHash());
            replay.World.AdvanceTo(6_000_000);
            Assert.Equal(hash, replay.World.StateHash());
            Assert.Equal(events, replay.Kernel.DrainEvents());
        }
    }

    [Fact]
    public void Duplicate_busy_full_in_space_and_non_controller_requests_cannot_create_extra_inventory()
    {
        var session = new StationCombatSession(Scenario);
        var ship = session.Definition.Ship(0);
        Assert.Equal(CommandResult.NotController, session.Partition.Submit(
            new(new(2), session.Ships[0], (int)StationCommand.Dock, session.Station)));
        Send(session, 0, StationCommand.Resupply, 100);
        Assert.Equal(StationFailure.NotDocked, session.State.Read(ship).Failure);
        Send(session, 1, StationCommand.Dock);
        Assert.Equal(CommandResult.Queued, session.Submit(0, StationCommand.Resupply, 100_000_000));
        Assert.Equal(CommandResult.Queued, session.Submit(0, StationCommand.Resupply, 100_000_000));
        session.World.AdvanceTo(3);
        Assert.Equal(StationFailure.Busy, session.State.Read(ship).Failure);
        session.World.AdvanceTo(5_000_003);
        var capacity = session.Definition.Ships[0].Station!.Capacity;
        Assert.Equal(capacity, session.Partition.Inventory.Quantity(session.Ships[0], 185));
        Send(session, 5_000_003, StationCommand.Resupply, 1);
        Assert.Equal(StationFailure.Full, session.State.Read(ship).Failure);
        session.World.AdvanceTo(11_000_000);
        Assert.Equal(capacity, session.Partition.Inventory.Quantity(session.Ships[0], 185));
        Assert.Single(session.Kernel.DrainEvents(), e => e.Code == (int)EveEvent.StationResupplied);
    }

    [Fact]
    public void Configured_service_duration_and_exact_session_timer_boundary_are_observed()
    {
        var session = new StationCombatSession(Scenario with { Station = new(20_000_000) });
        Send(session, 0, StationCommand.Dock);
        Send(session, 1, StationCommand.Resupply, 100);
        Send(session, 10_000_000, StationCommand.Undock);
        Assert.Equal(StationFailure.Busy, session.State.Read(session.Definition.Ship(0)).Failure);
        session.World.AdvanceTo(20_000_001);
        Assert.Equal(10, session.Partition.Inventory.Quantity(session.Ships[0], 185));
        Send(session, 20_000_002, StationCommand.Undock);
        Assert.Equal(110, session.Partition.Inventory.Quantity(session.Ships[0], 185));
        Assert.False(session.State.Read(session.Definition.Ship(0)).Docked);
        Send(session, 30_000_002, StationCommand.Dock);
        Assert.True(session.State.Read(session.Definition.Ship(0)).Docked);
    }

    [Theory]
    [InlineData(StationCommand.Move)]
    [InlineData(StationCommand.Lock)]
    [InlineData(StationCommand.Activate)]
    public void Real_motion_target_acquisition_and_paid_weapon_activation_end_undock_protection(StationCommand action)
    {
        var input = Scenario.Ships[0];
        var gun = new CombatModuleInput("gun", ModuleKind.Turret, false, "target", 1, 1, 1, 0,
            new(1, 0, 0, 0), FitPath: "high:0");
        var session = new StationCombatSession(Scenario with { Ships = [
            input with { Modules = [gun] }, input with { Id = "target", Position = new(1000, 0, 0) }] });
        Send(session, 0, StationCommand.Dock);
        Send(session, 10_000_000, StationCommand.Undock);
        var ship = session.Definition.Ship(0);
        Assert.True(session.State.Invulnerable(ship, session.World.TimeUs));
        var defense = session.Kernel.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        Assert.True(defense.InSpace(ship));
        if (action == StationCommand.Activate)
        {
            var fitted = new StationCaseShip("rifter", "[Rifter, activation]\n\nSmall Shield Booster II\n\n" +
                "200mm AutoCannon II, EMP S\n", 185, 10).Input(Shared.Data);
            var booster = gun with { Id = "booster", Kind = ModuleKind.LocalRepair, Target = null,
                FitPath = "med:0" };
            session = new StationCombatSession(Scenario with { Ships = [fitted with { Modules = [booster] }] });
            Send(session, 0, StationCommand.Dock);
            Send(session, 10_000_000, StationCommand.Undock);
            Assert.True(session.State.Invulnerable(ship, session.World.TimeUs));
        }
        Send(session, session.World.TimeUs, action, target: action == StationCommand.Lock ? 1 : -1);
        Assert.Equal(action == StationCommand.Move, session.State.Invulnerable(ship, session.World.TimeUs));
        if (action == StationCommand.Activate)
            Assert.Equal(1, session.Kernel.Api<RepairApi>(EveModules.Id(EveModule.Repairs))
                .Read(session.Definition.Module(0)).Activations);
        session.World.AdvanceTo(session.World.TimeUs + 10_000_000);
        Assert.False(session.State.Invulnerable(ship, session.World.TimeUs));
        if (action == StationCommand.Move)
            Assert.True(session.Kernel.Api<SpaceApi>(EveModules.Id(EveModule.Space)).Read(ship).Position.X > 0);
        if (action == StationCommand.Lock)
            Assert.True(session.Kernel.Api<TargetingApi>(EveModules.Id(EveModule.Targeting))
                .Contains(ship, session.Definition.Ship(1)));
    }

    [Fact]
    public void Compiled_docking_prevention_and_fitted_cargo_capacity_are_authoritative()
    {
        var parsed = Eft.Parse(Shared.Data, "[Revelation, blocked]\n\n\nSiege Module I\n" +
            "Dual Giga Pulse Laser I, Multifrequency XL\n", SkillProfile.AllFive).Fit!;
        parsed = parsed with { Modules = parsed.Modules.Select(m => m.Index == 0
            ? m with { State = ModuleState.Active } : m).ToArray() };
        var fit = FitCompiler.Compile(Shared.Data, parsed, [2354, 38, 564]);
        Assert.NotEqual(0, fit.Evaluate().Items["ship"][2354]);
        var ship = Scenario.Ships[0] with { StationFit = new(fit, 17680, 0) };
        // Resolve the actual installed charge identity instead of relying on an EFT-name guess.
        ship = ship with { StationFit = ship.StationFit! with {
            ChargeTypeId = fit.Items.Single(i => i.Kind == ItemKind.Charge).TypeId } };
        var session = new StationCombatSession(Scenario with { Ships = [ship] });
        Send(session, 0, StationCommand.Dock);
        Assert.Equal(StationFailure.DockingPrevented, session.State.Read(session.Definition.Ship(0)).Failure);
        Assert.False(session.State.Read(session.Definition.Ship(0)).Docked);
        var baseline = Scenario.Ships[0];
        Assert.False(CombatAdmission.Compile(Scenario with { Ships = [baseline with {
            StationFit = baseline.StationFit! with { Quantity = 100_000_001 } }] }).Accepted);
        Assert.False(CombatAdmission.Compile(Scenario with { Ships = [baseline with {
            StationFit = baseline.StationFit! with { ChargeTypeId = 999999 } }] }).Accepted);
        Assert.False(CombatAdmission.Compile(Scenario with { Station = null }).Accepted);
        var changed = new StationCombatSession(Scenario with { Ships = [baseline with {
            CapacitorCapacity = 1e9, SignatureRadius = 1e9, Shield = new(1e9, 0, new(0, 0, 0, 0)) }] });
        Assert.Equal(new StationCombatSession(Scenario).World.StateHash(), changed.World.StateHash());
    }

    [Fact]
    public void Docked_and_protected_targets_reject_real_weapon_and_lock_requests_until_protection_expires()
    {
        var input = Scenario.Ships[0];
        var gun = new CombatModuleInput("gun", ModuleKind.Turret, false, "rifter", 1, 1, 1, 0,
            new(1, 0, 0, 0), FitPath: "high:0");
        var session = new StationCombatSession(Scenario with { Ships = [input,
            input with { Id = "target", Position = new(1000, 0, 0), Modules = [gun] }] });
        var ship = session.Definition.Ship(0);
        var attacker = session.Definition.Ship(1);
        var targeting = session.Kernel.Api<TargetingApi>(EveModules.Id(EveModule.Targeting));
        var defense = session.Kernel.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        Send(session, 0, StationCommand.Dock);
        Assert.False(defense.InSpace(ship));
        Send(session, 10_000_000, StationCommand.Undock);
        Assert.Equal(EveReason.Immune, targeting.Failure(attacker, ship, session.World.TimeUs));
        Assert.Equal(CommandResult.Queued, session.Submit(1, StationCommand.Lock, target: 0));
        session.World.AdvanceTo(10_000_002);
        Assert.False(targeting.Contains(attacker, ship));
        Assert.Equal(CommandResult.Queued, session.Submit(1, StationCommand.Activate, target: 0));
        session.World.AdvanceTo(10_000_003);
        Assert.Contains(session.Kernel.DrainEvents(), e => e.Code == (int)EveEvent.CommandRejected
            && e.Reason == (int)EveReason.Immune);
        var before = defense.Hitpoints(ship, session.World.TimeUs);
        session.World.AdvanceTo(40_000_001);
        Assert.False(session.State.Invulnerable(ship, session.World.TimeUs));
        Assert.Equal(CommandResult.Queued, session.Submit(1, StationCommand.Lock, target: 0));
        session.World.AdvanceTo(50_000_000);
        Assert.True(targeting.Contains(attacker, ship));
        Assert.Equal(CommandResult.Queued, session.Submit(1, StationCommand.Activate, target: 0));
        session.World.AdvanceTo(50_000_001);
        Assert.Equal(1, session.Kernel.Api<TurretApi>(EveModules.Id(EveModule.Turrets))
            .Read(session.Definition.Module(0)).Activations);
        Assert.True(defense.Hitpoints(ship, session.World.TimeUs).Shield < before.Shield);
    }

    [Fact]
    public void Queued_thrust_keeps_stationary_ship_protected_until_motion_advance_including_replay()
    {
        var input = Scenario.Ships[0];
        var gun = new CombatModuleInput("gun", ModuleKind.Turret, false, "rifter", 1, 1, 1, 0,
            new(1, 0, 0, 0), FitPath: "high:0");
        var session = new StationCombatSession(Scenario with { Ships = [input,
            input with { Id = "attacker", Position = new(1000, 0, 0), Modules = [gun] }] });
        var ship = session.Definition.Ship(0);
        var attacker = session.Definition.Ship(1);
        var space = session.Kernel.Api<SpaceApi>(EveModules.Id(EveModule.Space));
        var defense = session.Kernel.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        Send(session, 0, StationCommand.Dock);
        Send(session, 10_000_000, StationCommand.Undock);
        Assert.Equal(CommandResult.Queued, session.Submit(0, StationCommand.Move, throttle: 0));
        session.World.AdvanceTo(10_250_000);
        Assert.True(session.State.Invulnerable(ship, session.World.TimeUs));
        var stationary = space.Read(ship);
        Send(session, 10_250_000, StationCommand.Move);
        Assert.Equal(stationary, space.Read(ship));
        Assert.True(session.State.Invulnerable(ship, session.World.TimeUs));
        Assert.Equal(CommandResult.Queued, session.Submit(1, StationCommand.Lock, target: 0));
        Assert.Equal(CommandResult.Queued, session.Submit(1, StationCommand.Activate, target: 0));
        session.World.AdvanceTo(10_250_002);
        Assert.Equal(session.Definition.Ships[0].Shield.Capacity,
            defense.Hitpoints(ship, session.World.TimeUs).Shield);
        Assert.Contains(session.Kernel.DrainEvents(), e => e.Code == (int)EveEvent.CommandRejected
            && e.Reason == (int)EveReason.Immune);
        var pending = session.World.Capture();
        var fresh = new StationCombatSession(new CombatSession(session.Definition, session.Kernel.Definition));
        foreach (var replay in new[] { session, fresh })
        {
            replay.World.Restore(pending);
            var kinematics = replay.Kernel.Api<SpaceApi>(EveModules.Id(EveModule.Space));
            var targeting = replay.Kernel.Api<TargetingApi>(EveModules.Id(EveModule.Targeting));
            replay.World.AdvanceTo(10_999_999);
            Assert.Equal(stationary, kinematics.Read(ship));
            Assert.True(replay.State.Invulnerable(ship, replay.World.TimeUs));
            Assert.Equal(EveReason.Immune, targeting.Failure(attacker, ship, replay.World.TimeUs));
            replay.World.AdvanceTo(11_000_000);
            Assert.True(kinematics.Read(ship).Position.X > stationary.Position.X);
            Assert.True(kinematics.Read(ship).Velocity.X > 0);
            Assert.False(replay.State.Invulnerable(ship, replay.World.TimeUs));
            Assert.Equal(EveReason.TargetNotLocked, targeting.Failure(attacker, ship, replay.World.TimeUs));
            Assert.Equal(CommandResult.Queued, replay.Submit(1, StationCommand.Lock, target: 0));
            replay.World.AdvanceTo(20_000_000);
            Assert.True(targeting.Contains(attacker, ship));
        }
        Assert.Equal(session.World.StateHash(), fresh.World.StateHash());
    }

    [Fact]
    public void Docking_cancels_slow_locks_across_undock_and_snapshot_replay()
    {
        var source = new StationCaseShip("raven", "[Raven, slow lock]\n\n\n200mm AutoCannon II, EMP S\n",
            185, 10).Input(Shared.Data);
        var scenario = Scenario with { Ships = [source, Scenario.Ships[0] with {
            Id = "target", Position = new(1000, 0, 0) }] };
        foreach (var dockingShip in new[] { 0, 1 })
        {
            var session = new StationCombatSession(scenario);
            var ship = session.Definition.Ship(0);
            var target = session.Definition.Ship(1);
            var fitted = session.Kernel.Api<NEngine.Rules.Eve.Combat.Fitted.FittedApi>(
                EveModules.Id(EveModule.Fitted));
            var duration = (long)Math.Ceiling(fitted.LockDurationSeconds(ship, target) * 1_000_000);
            Assert.InRange(duration, 10_000_003, 39_999_999);
            Send(session, 0, StationCommand.Lock, target: 1);
            var pending = session.World.Capture();
            var fresh = new StationCombatSession(new CombatSession(session.Definition, session.Kernel.Definition));
            foreach (var replay in new[] { session, fresh })
            {
                replay.World.Restore(pending);
                Assert.Equal(CommandResult.Queued, replay.Submit(dockingShip, StationCommand.Dock));
                replay.World.AdvanceTo(2);
                replay.World.AdvanceTo(10_000_002);
                Assert.Equal(CommandResult.Queued, replay.Submit(dockingShip, StationCommand.Undock));
                replay.World.AdvanceTo(10_000_003);
                var undocked = replay.World.Capture();
                replay.World.AdvanceTo(duration + 1);
                var targeting = replay.Kernel.Api<TargetingApi>(EveModules.Id(EveModule.Targeting));
                Assert.False(targeting.Contains(ship, target));
                Assert.True(replay.State.Invulnerable(replay.Definition.Ship(dockingShip), replay.World.TimeUs));
                var hash = replay.World.StateHash();
                replay.World.Restore(undocked);
                replay.World.AdvanceTo(duration + 1);
                Assert.Equal(hash, replay.World.StateHash());
                // A new post-undock request still acquires after any recipient protection has expired.
                Send(replay, 40_000_003, StationCommand.Lock, target: 1);
                replay.World.AdvanceTo(40_000_004 + duration);
                Assert.True(targeting.Contains(ship, target));
            }
        }
    }

    [Fact]
    public void Station_service_completion_and_motion_kernel_ticks_allocate_zero()
    {
        var source = new StationCaseShip("raven", "[Raven, allocation]\n\n\n200mm AutoCannon II, EMP S\n",
            185, 10).Input(Shared.Data);
        var admitted = CombatAdmission.Compile(Scenario with { Ships = [source,
            Scenario.Ships[0] with { Id = "target", Position = new(1000, 0, 0) }] }).Value!;
        Simulation Prepared()
        {
            var simulation = new Simulation(admitted.Simulation);
            var ship = admitted.Definition.Ship(0);
            var phase = EvePhases.Id(EvePhase.PreDecisionReload);
            var batch = FutureInputAdmission.Compile(simulation.Definition, 0, [
                new(1, phase, 0, EveModules.Id(EveModule.Targeting), 1, ship, 1, 0),
                new(2, phase, 0, StationFactory.Module, 1, ship, 0, 0),
                new(3, phase, 0, StationFactory.Module, 3, ship, 0, 100),
                new(10_000_002, phase, 0, StationFactory.Module, 2, ship, 0, 0),
                new(11_000_002, phase, 0, StationFactory.Module, 4, ship, 0, 1),
                new(12_000_002, phase, 0, EveModules.Id(EveModule.Targeting), 1, ship, 1, 0),
            ]).Value!;
            Assert.True(simulation.Enqueue(batch));
            return simulation;
        }
        var warm = Prepared();
        warm.AdvanceTo(42_000_001);
        var measured = Prepared();
        using var allocation = new AllocationMeasurement();
        for (var tick = 0; tick <= 42; tick++) measured.AdvanceTo(tick * 1_000_000L);
        Assert.Equal(0, allocation.AllocatedBytes);
    }
}
