using System.Diagnostics;
using NEngine.Host;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Ecm;
using NEngine.Rules.Eve.Combat.Targeting;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection<MotionAllocationCollection>]
public sealed class EcmCombatTests
{
    private static CombatCase Case => CombatCase.Read(Path.Combine(
        Path.GetFullPath("../../../../..", AppContext.BaseDirectory), "cases/combat/combat-ecm.json"));

    [Theory]
    [InlineData(0)]
    [InlineData(20000000)]
    [InlineData(60000000)]
    [InlineData(79000000)]
    [InlineData(100000000)]
    public void Payment_retry_misses_success_and_expiry_replay_state_and_events(long checkpoint)
    {
        var session = CombatAdmission.Compile(Case.Input.Scenario(Shared.Data)).Value!;
        var sim = new Simulation(session.Simulation);
        sim.AdvanceTo(checkpoint);
        var snapshot = sim.Capture();
        sim.AdvanceTo(180000000);
        var hash = sim.StateHash();
        Assert.Equal("675746EAFE4996EE2A0D37865AEE50263987517C666EE4EDB4205830FD05E005", hash);
        var events = sim.DrainEvents();
        sim.Restore(snapshot);
        sim.AdvanceTo(180000000);
        Assert.Equal(hash, sim.StateHash());
        Assert.Equal(events, sim.DrainEvents());
        var fork = new Simulation(session.Simulation);
        fork.Restore(snapshot);
        fork.AdvanceTo(180000000);
        Assert.Equal(hash, fork.StateHash());
        Assert.Equal(events, fork.DrainEvents());
    }

    [Fact]
    public void Lifecycle_cleanup_emits_one_raw_end_and_suppresses_the_old_paid_expiry()
    {
        var input = Case.Input.Scenario(Shared.Data);
        var ships = input.Ships.Select(s => s with { SessionFit = s.EcmFit, Modules = s.Modules.Select(m =>
            m with { Ecm = new(100, 100, 100, 100, 0) }).ToArray() }).ToArray();
        var session = CombatAdmission.Compile(input with { Ships = ships }, replayProjection: true).Value!;
        var sim = new Simulation(session.Simulation);
        sim.AdvanceTo(79000000);
        var entity = session.Definition.Module(0);
        Assert.True(sim.Api<EcmApi>(EveModules.Id(EveModule.Ecm)).Read(entity).EffectActive);
        var cleanup = NEngine.Kernel.Admission.FutureInputAdmission.Compile(sim.Definition, sim.TimeUs,
            [new(79000001, EvePhases.Id(EvePhase.PreDecisionReload), 0,
                EveModules.Id(EveModule.Ecm), 92, entity, 0, 0)]).Value!;
        Assert.True(sim.Enqueue(cleanup)); sim.DrainEvents(); sim.AdvanceTo(100000000);
        var end = Assert.Single(sim.DrainEvents(), e => e.Code == (int)EveEvent.EffectEnded);
        Assert.Equal(79000001, end.TimeUs);
    }
    [Fact]
    public void ECM_ticks_allocate_zero_and_meet_tick_time_gate()
    {
        var session = CombatAdmission.Compile(Case.Input.Scenario(Shared.Data)).Value!;
        new Simulation(session.Simulation).AdvanceTo(180000000);
        var sim = new Simulation(session.Simulation);
        sim.AdvanceTo(0);
        _ = Stopwatch.GetTimestamp();
        long allocated;
        long maximum = 0;
        using (var allocation = new AllocationMeasurement())
        {
            for (var tick = 1; tick <= 180; tick++)
            {
                var start = Stopwatch.GetTimestamp();
                sim.AdvanceTo(tick * 1_000_000L);
                maximum = Math.Max(maximum, Stopwatch.GetTimestamp() - start);
            }
            allocated = allocation.AllocatedBytes;
        }
        Assert.Equal(0, allocated);
        Assert.True(maximum <= Stopwatch.Frequency, "ECM tick exceeded one second.");
    }

    [Fact]
    public void Misses_pay_and_success_preserves_the_jammer_lock_until_the_next_failed_cycle()
    {
        var session = CombatAdmission.Compile(Case.Input.Scenario(Shared.Data)).Value!;
        var sim = new Simulation(session.Simulation);
        var definition = session.Definition;
        var api = sim.Api<EcmApi>(EveModules.Id(EveModule.Ecm));
        var cap = sim.Api<CapacitorApi>(EveModules.Id(EveModule.Capacitor));
        var targeting = sim.Api<TargetingApi>(EveModules.Id(EveModule.Targeting));
        sim.AdvanceTo(0);
        var entity = definition.Module(0);
        Assert.Equal(0, api.Read(entity).Activations);
        Assert.Equal(20000000, api.Read(entity).RetryAtUs);
        sim.AdvanceTo(19000000);
        var amount = cap.Amount(definition.Ship(0), 20000000);
        sim.AdvanceTo(20000000);
        Assert.Equal(amount - 21.75, cap.Amount(definition.Ship(0), 20000000), 12);
        Assert.False(api.Read(entity).Applied);
        Assert.Equal(1, api.Read(entity).Activations);
        Assert.Equal(40000000, api.Read(entity).ReadyAtUs);
        sim.AdvanceTo(79000000);
        var row = api.Read(entity);
        Assert.True(row.Applied && row.EffectActive);
        Assert.Equal(80000000, row.ExpiresAtUs);
        Assert.Equal(1, api.Sources(definition.Ship(1)));
        Assert.True(targeting.Contains(definition.Ship(1), definition.Ship(0)));
        Assert.Equal(EveReason.None, targeting.Failure(definition.Ship(1), definition.Ship(0)));
        sim.AdvanceTo(100000000);
        Assert.False(api.Read(entity).Applied || api.Read(entity).EffectActive);
        Assert.Equal(0, api.Sources(definition.Ship(1)));
        Assert.True(targeting.Contains(definition.Ship(1), definition.Ship(0)));
    }

    [Fact]
    public void Compiled_inputs_are_authoritative_and_the_bounded_unmixed_slice_is_enforced()
    {
        var input = Case.Input.Scenario(Shared.Data);
        var source = input.Ships[0];
        CombatAdmissionResult Admit(CombatShipInput changed) =>
            CombatAdmission.Compile(input with { Ships = [changed, input.Ships[1]] });
        Assert.False(Admit(source with { EcmFit = null }).Accepted);
        Assert.False(Admit(source with { Modules = [source.Modules[0] with { FitPath = "med:9" }] }).Accepted);
        Assert.False(Admit(source with { Modules = [source.Modules[0], source.Modules[0]] }).Accepted);
        Assert.False(Admit(source with { Modules = [source.Modules[0] with { Target = "alpha" }] }).Accepted);
        Assert.False(Admit(source with { Modules = [source.Modules[0] with { Kind = ModuleKind.Nos }] }).Accepted);
        Assert.False(CombatAdmission.Compile(input with
        { Ships = [source, input.Ships[1] with { EcmFit = null }] }).Accepted);
        var unboosted = (Case.Input.Ships[1] with { EcmEft = "[Rifter, Sensor control]\n" }).Input(Shared.Data);
        var control = CombatAdmission.Compile(input with { Ships = [source, unboosted] }).Value!;
        Assert.Equal(9.6, control.Definition.Ships[1].EcmReceiver!.Strength, 12);
        var ships = input.Ships.Select(s => s with
        {
            CapacitorCapacity = 1e8, CapacitorRechargeSeconds = 1, LockRange = 1,
            Modules = s.Modules.Select(m => m with
            {
                CycleUs = 1, Range = 1, CapacitorCost = 1e8, Ecm = new(1e8, 1e8, 1e8, 1e8, 1e8),
            }).ToArray(),
        }).ToArray();
        var baseline = new Simulation(CombatAdmission.Compile(input).Value!.Simulation);
        var changed = new Simulation(CombatAdmission.Compile(input with { Ships = ships }).Value!.Simulation);
        baseline.AdvanceTo(180000000);
        changed.AdvanceTo(180000000);
        Assert.Equal(baseline.StateHash(), changed.StateHash());
        Assert.Equal(baseline.DrainEvents(), changed.DrainEvents());
    }
}
