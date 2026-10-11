using System.Diagnostics;
using NEngine.Host;
using NEngine.Kernel.Admission;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Rules.Eve.Combat.Repairs;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Targeting;
using NEngine.Rules.Eve.Combat.Turrets;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection<MotionAllocationCollection>]
public sealed class RemoteRepairCombatTests
{
    private static CombatScenario Input(string layer) => CombatCase.Read(Path.Combine(
        Path.GetFullPath("../../../../..", AppContext.BaseDirectory),
        "cases/combat/combat-remote-" + layer + ".json")).Input.Scenario(Shared.Data);

    [Theory]
    [InlineData("armor", 8999999)]
    [InlineData("armor", 9000000)]
    [InlineData("armor", 11999999)]
    [InlineData("armor", 12000000)]
    [InlineData("shield", 7999999)]
    [InlineData("shield", 8000000)]
    [InlineData("shield", 12000000)]
    public void Pending_repair_capacitor_defense_and_events_replay_in_same_and_fresh_simulation(
        string layer, long checkpoint)
    {
        var session = CombatAdmission.Compile(Input(layer)).Value!;
        var sim = new Simulation(session.Simulation);
        sim.AdvanceTo(checkpoint);
        var module = session.Definition.Module(0);
        var api = sim.Api<RepairApi>(EveModules.Id(EveModule.Repairs));
        var row = api.Read(module);
        if (layer == "armor" && checkpoint is >= 9000000 and < 12000000)
            Assert.Equal(12000000, row.PendingDueUs);
        var snapshot = sim.Capture();
        sim.AdvanceTo(60000000);
        var hash = sim.StateHash();
        var events = sim.DrainEvents();
        Assert.Contains(events, e => e.Code == (int)EveEvent.RepairApplied && e.Value > 0);
        Assert.Contains(events, e => e.Code == (int)EveEvent.ActivationFailed
            && e.Reason == (int)EveReason.OutOfRange);
        Assert.Contains(events, e => e.Code == (int)EveEvent.ActivationFailed
            && e.Reason == (int)EveReason.TargetNotLocked);
        sim.Restore(snapshot);
        Assert.Equal(row, api.Read(module));
        sim.AdvanceTo(60000000);
        Assert.Equal(hash, sim.StateHash());
        Assert.Equal(events, sim.DrainEvents());
        var fork = new Simulation(session.Simulation);
        fork.Restore(snapshot);
        Assert.Equal(row, fork.Api<RepairApi>(EveModules.Id(EveModule.Repairs)).Read(module));
        fork.AdvanceTo(60000000);
        Assert.Equal(hash, fork.StateHash());
        Assert.Equal(events, fork.DrainEvents());
    }

    [Theory]
    [InlineData("armor")]
    [InlineData("shield")]
    public void Successful_and_failed_cycles_allocate_zero_and_meet_tick_time_gate(string layer)
    {
        var session = CombatAdmission.Compile(Input(layer)).Value!;
        new Simulation(session.Simulation).AdvanceTo(60000000);
        var sim = new Simulation(session.Simulation);
        _ = Stopwatch.GetTimestamp();
        long allocated;
        long maximum = 0;
        using (var measurement = new AllocationMeasurement())
        {
            for (var tick = 0; tick <= 60; tick++)
            {
                var start = Stopwatch.GetTimestamp();
                sim.AdvanceTo(tick * 1000000L);
                maximum = Math.Max(maximum, Stopwatch.GetTimestamp() - start);
            }
            allocated = measurement.AllocatedBytes;
        }
        Assert.Equal(0, allocated);
        Assert.True(maximum <= Stopwatch.Frequency, "Remote repair tick exceeded one second.");
        Assert.Equal(312.5, sim.Api<CapacitorApi>(EveModules.Id(EveModule.Capacitor))
            .Amount(session.Definition.Ship(1), 60000000)); // Failed eligibility never pays.
    }

    [Theory]
    [InlineData("armor")]
    [InlineData("shield")]
    public void Admission_rejects_unfitted_self_hostile_falloff_motion_and_charge_inputs(string layer)
    {
        var input = Input(layer);
        var source = input.Ships[0];
        CombatAdmissionResult Admit(CombatShipInput changed) => CombatAdmission.Compile(input with
            { Ships = new[] { changed }.Concat(input.Ships.Skip(1)).ToArray() });
        Assert.False(Admit(source with { RepairFit = null }).Accepted);
        Assert.False(Admit(source with { Team = "hostile" }).Accepted);
        Assert.False(Admit(source with { Velocity = new(1, 0, 0) }).Accepted);
        Assert.False(Admit(source with { Position = new(-9000, 0, 0) }).Accepted);
        foreach (var changed in new[]
        {
            source.Modules[0] with { Target = source.Id }, source.Modules[0] with { FitPath = "high:9" },
            source.Modules[0] with { Ammo = 1 }, source.Modules[0] with { ReloadCapacity = 1 },
            source.Modules[0] with { Kind = ModuleKind.LocalRepair },
        }) Assert.False(Admit(source with { Modules = [changed] }).Accepted);
        var overridden = Admit(source with { CapacitorCapacity = 1e8, LockRange = 1, SignatureRadius = 1,
            Shield = source.Shield with { Capacity = 1e8 },
            Modules = [source.Modules[0] with { Range = 1, Falloff = 1, CycleUs = 1, CapacitorCost = 1e8,
                RepairAmount = 1e8, RepairAtEnd = layer != "armor", RepairAmountSlot = 999 }] });
        Assert.True(overridden.Accepted);
        var baseline = new Simulation(CombatAdmission.Compile(input).Value!.Simulation);
        var changedSim = new Simulation(overridden.Value!.Simulation);
        baseline.AdvanceTo(60000000);
        changedSim.AdvanceTo(60000000);
        Assert.Equal(baseline.StateHash(), changedSim.StateHash());
        Assert.Equal(baseline.DrainEvents(), changedSim.DrainEvents());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Completion_reads_settled_shared_amount_and_rechecks_target_eligibility(bool cancel)
    {
        var input = Input("armor");
        input = input with { Ships = new[] { input.Ships[0] with { Capacitor = 312.5 } }
            .Concat(input.Ships.Skip(1)).ToArray() };
        var definition = CombatAdmission.Compile(input).Value!.Definition;
        var admitted = SimulationAdmission.Compile(new(definition.EntityCount, definition.EntityCount,
            EvePhases.Count, 32, 256, [new CapacitorFactory(definition), new DefenseFactory(definition),
                new SpaceFactory(definition), new TargetingFactory(definition), new TurretFactory(definition),
                new RepairFactory(definition), new FittedFactory(definition), new ProbeFactory(definition, cancel)],
            [], EvePhases.Policies())).Value!;
        var sim = new Simulation(admitted);
        sim.AdvanceTo(0);
        Assert.Equal(64, sim.Api<RepairApi>(EveModules.Id(EveModule.Repairs))
            .Read(definition.Module(0)).PendingAmount);
        sim.AdvanceTo(1000000);
        var snapshot = sim.Capture();
        sim.AdvanceTo(3000000);
        var events = sim.DrainEvents();
        var delivery = Assert.Single(events, e => e.Code == (int)(cancel
            ? EveEvent.RepairCancelled : EveEvent.RepairApplied));
        Assert.Equal(cancel ? 0 : 32, delivery.Value);
        var target = definition.Ship(4);
        Assert.Equal(definition.Ships[4].Armor.Hitpoints + (cancel ? 0 : 32),
            sim.Api<DefenseApi>(EveModules.Id(EveModule.Defense)).Hitpoints(target, 3000000).Armor);
        var hash = sim.StateHash();
        sim.Restore(snapshot);
        sim.AdvanceTo(3000000);
        Assert.Equal(hash, sim.StateHash());
        Assert.Equal(events, sim.DrainEvents());
    }

    private sealed class ProbeFactory(CombatDefinition definition, bool cancel) : IModuleFactory
    {
        public ModuleId Id => new(7);
        public ISimulationModule Create() => new Probe(definition, cancel);
    }

    private sealed class Probe(CombatDefinition definition, bool cancel) : ISimulationModule
    {
        private FittedCommands commands = null!;
        public void Initialize(ModuleContext context) => context.Schedule(new(1000000,
            EvePhases.Id(EvePhase.OrdinaryActivation), 0, context.Id, 1, EntityId.None, 0, 0));
        public void Bind(ModuleContext context) => commands = FittedCommands.Bind(context, definition);
        public void Handle(in ScheduledEvent item, ModuleContext context)
        {
            var ship = definition.Ship(0);
            commands.SetBase(ship, definition.Modules[0].RepairAmountSlot, 32);
            if (cancel) commands.SetBase(ship, definition.Ships[0].Fitted!.RangeSlot, 1);
        }
        public void Apply(in DeferredCommand command, ModuleContext context) { }
        public void Settle(ModuleContext context) { }
    }
}
