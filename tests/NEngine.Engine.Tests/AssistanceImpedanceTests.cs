using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Kernel.Admission;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Fitted;
using C = NEngine.Rules.Eve.Combat;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class AssistanceImpedanceTests
{
    [Theory]
    [InlineData("armor", "Phoenix"), InlineData("shield", "Phoenix"), InlineData("capacitor", "Phoenix")]
    [InlineData("armor", "Raven"), InlineData("shield", "Raven"), InlineData("capacitor", "Raven")]
    [InlineData("armor", "Phoenix", true), InlineData("shield", "Phoenix", true)]
    [InlineData("capacitor", "Phoenix", true)]
    public void Delivery_uses_live_receiver_program_and_replays_paid_cycles(string kind, string hull, bool clip = false)
    {
        var input = CombatCase.Read(Path.Combine(ScenarioStdioClient.Root,
            "cases/combat/combat-remote-" + kind + ".json")).Input.Scenario(Shared.Data);
        var cap = kind == "capacitor";
        var raw = Eft.Parse(Shared.Data, $"[{hull}, receiver]\nEntosis Link I", SkillProfile.AllFive).Fit!;
        var fit = FitCompiler.Compile(Shared.Data, raw with
            { Modules = [raw.Modules[0] with { State = ModuleState.Active }] }, [854, 2116]);
        var ships = new[] { input.Ships[0] with { Capacitor = 312.5 }, input.Ships.Last() with
            { RepairFit = cap ? null : fit, RemoteCapacitorFit = cap ? fit : null, Capacitor = 0 } };
        var values = fit.Evaluate().Items["ship"];
        if (clip) ships[1] = ships[1] with { Capacitor = values[482] - 1e-6,
            Shield = cap ? ships[1].Shield : ships[1].Shield with { Hitpoints = values[263] - 1e-6 },
            Armor = cap ? ships[1].Armor : ships[1].Armor with { Hitpoints = values[265] - 1e-6 } };
        var headroom = clip ? values[cap ? 482 : kind == "armor" ? 265 : 263]
            - (cap ? ships[1].Capacitor : kind == "armor" ? ships[1].Armor.Hitpoints : ships[1].Shield.Hitpoints)
            : double.PositiveInfinity;
        var session = CombatAdmission.Compile(input with { Ships = ships });
        Assert.True(session.Accepted, session.Location);
        var d = session.Value!.Definition;
        var multiplier = fit.Evaluate().Attribute("ship", 2116);
        Assert.Equal(hull == "Phoenix" ? 0.00001 : 1, multiplier, 15);
        Assert.Equal(0, fit.Evaluate().Attribute("ship", 854));
        var factories = new List<IModuleFactory>
        {
            new C.Capacitor.CapacitorFactory(d), new C.Defense.DefenseFactory(d),
            new C.Space.SpaceFactory(d), new C.Targeting.TargetingFactory(d),
            new C.Turrets.TurretFactory(d), new C.Repairs.RepairFactory(d), new FittedFactory(d),
        };
        if (cap) factories.AddRange([
            new C.Missiles.MissileFactory(d), new C.Drones.DroneFactory(d),
            new C.Neutralizers.NeutralizerFactory(d), new C.Nos.NosFactory(d),
            new C.Injection.InjectionFactory(d), new C.Ecm.EcmFactory(d), new C.Damp.DampFactory(d),
            new C.Disruption.DisruptionFactory(d), new C.Warp.WarpFactory(d), new C.Web.WebFactory(d),
            new C.Painter.PainterFactory(d), new C.RemoteCapacitor.RemoteCapacitorFactory(d)]);
        factories.Add(new Change(d, new(factories.Count), fit.Slots[new(1, 2116)]));
        var admitted = SimulationAdmission.Compile(new(d.EntityCount, d.EntityCount, EvePhases.Count,
            64, 256, factories, [], EvePhases.Policies())).Value!;
        var sim = new Simulation(admitted);
        sim.AdvanceTo(3_000_000);
        var snapshot = sim.Capture();
        sim.AdvanceTo(8_000_000);
        var hash = sim.StateHash();
        var events = sim.DrainEvents();
        var deliveries = events.Where(e => e.Code == (int)(cap ? EveEvent.EnergyResolved : EveEvent.RepairApplied))
            .ToArray();
        var amount = cap ? 39 : kind == "armor" ? 64 : 85;
        Assert.Equal(Math.Min(amount * multiplier, headroom), deliveries[0].Value);
        Assert.Equal(clip ? 0 : amount * (multiplier * 0.5), deliveries[1].Value);
        Assert.Equal(kind == "armor" ? 3_000_000 : 0, deliveries[0].TimeUs);
        Assert.Equal(cap ? 30.75 : kind == "armor" ? 31.5 : 48,
            events.First(e => e.Code == (int)EveEvent.Activated).Value);
        foreach (var restored in new[] { sim, new Simulation(admitted) })
        {
            restored.Restore(snapshot); restored.AdvanceTo(8_000_000);
            Assert.Equal(hash, restored.StateHash()); Assert.Equal(events, restored.DrainEvents());
        }
    }

    private sealed class Change(CombatDefinition definition, ModuleId id, int slot) : IModuleFactory, ISimulationModule
    {
        public ModuleId Id => id;
        public ISimulationModule Create() => new Change(definition, id, slot);
        public void Initialize(ModuleContext context) => context.Schedule(new(3_500_000,
            EvePhases.Id(EvePhase.OrdinaryActivation), 0, id, 1, EntityId.None, 0, 0));
        public void Bind(ModuleContext context) { }
        public void Handle(in ScheduledEvent item, ModuleContext context) =>
            FittedCommands.Bind(context, definition).SetBase(definition.Ship(1), slot, 0.5);
        public void Apply(in DeferredCommand command, ModuleContext context) { }
        public void Settle(ModuleContext context) { }
    }
}
