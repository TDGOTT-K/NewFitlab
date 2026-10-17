using System.Text.Json;
using NEngine.Kernel.Admission;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Fitted;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection<MotionAllocationCollection>]
public sealed class MotionTests
{
    private static readonly EntityId Ship = new(0, 0);
    private static readonly ModuleId Space = EveModules.Id(EveModule.Space);
    private static readonly Vec3 Direction = new(0.6, 0, 0.8);
    private static readonly SpaceRow Initial = new(new(10, 20, 30), new(30, -20, 10));
    private static string Root => Path.GetFullPath("../../../../..", AppContext.BaseDirectory);

    [Fact]
    public void ActiveFitMovesOnSuccessiveTicksUsingCapturedPyfaParameters()
    {
        using var source = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "cases/fits/act-rifter-ab.json")));
        using var reference = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(Root, "cases/ref/pyfa/act-rifter-ab.json")));
        var input = Eft.Parse(Shared.Data, source.RootElement.GetProperty("eft").GetString()!,
            SkillProfile.AllFive).Fit!;
        var states = source.RootElement.GetProperty("states");
        input = input with { Modules = input.Modules.Select(m =>
            states.TryGetProperty(FitInput.Path(m), out var state) && state.GetString() == "active"
                ? m with { State = ModuleState.Active } : m).ToArray() };
        var fit = FitCompiler.Compile(Shared.Data, input);
        var simulation = new Simulation(Admit(fit, Direction).Simulation);
        var expected = reference.RootElement.GetProperty("items").GetProperty("ship");
        var speed = expected.GetProperty("37").GetDouble();
        var inertia = expected.GetProperty("70").GetDouble();
        var mass = expected.GetProperty("4").GetDouble();
        var motion = Admit(fit, Direction).Definition.Ships[0].Fitted!;
        var attributes = simulation.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        Close(speed, attributes.Attribute(Ship, motion.SpeedSlot));
        Close(inertia, attributes.Attribute(Ship, motion.InertiaSlot));
        Close(mass, attributes.Attribute(Ship, motion.MassSlot));
        simulation.AdvanceTo(999_999);
        Assert.Equal(Initial, simulation.Api<SpaceApi>(Space).Read(Ship));
        for (var tick = 1; tick <= 5; tick++)
        {
            simulation.AdvanceTo(tick * 1_000_000L);
            Check(Oracle(Initial, Direction * speed, inertia * mass / 1e6, tick),
                simulation.Api<SpaceApi>(Space).Read(Ship));
        }
    }

    [Theory, InlineData(false), InlineData(true)]
    public void SettledSourceChangesBrakeAndReplayIncludingBetweenTickChanges(bool live)
    {
        var navigation = Shared.Data.TryFindType("Navigation", out var type) ? type : throw new Exception();
        var input = Eft.Parse(Shared.Data, "[Rifter, motion]", new(new Dictionary<int, int> { [navigation] = 5 }, 0));
        var fit = FitCompiler.Compile(Shared.Data, input.Fit!);
        var hull = fit.Items.Single(i => i.Kind == ItemKind.Hull);
        double Base(int attribute) => Shared.Data.TryGetTypeAttribute(Shared.Data.Type(hull.TypeId), attribute,
            out var value) ? value : throw new Exception();
        var speed = Base(37); var inertia = Base(70); var mass = Base(4);
        var skill = fit.Items.Single(i => i.TypeId == navigation && i.Kind == ItemKind.Skill);
        var slots = new[] { fit.Slots[new(skill.Index, 280)], fit.Slots[new(hull.Index, 70)],
            fit.Slots[new(hull.Index, 4)] };
        var session = Admit(fit, Direction, live);
        var definition = session.Definition;
        IModuleFactory[] factories = [
            new NEngine.Rules.Eve.Combat.Capacitor.CapacitorFactory(definition),
            new NEngine.Rules.Eve.Combat.Defense.DefenseFactory(definition), new SpaceFactory(definition),
            new NEngine.Rules.Eve.Combat.Targeting.TargetingFactory(definition),
            new NEngine.Rules.Eve.Combat.Turrets.TurretFactory(definition),
            new NEngine.Rules.Eve.Combat.Repairs.RepairFactory(definition), new FittedFactory(definition) ];
        var changes = new ChangeFactory(slots, inertia * 0.75, mass * 2);
        var admitted = SimulationAdmission.Compile(new(1, 1, EvePhases.Count, 16, 128,
            [.. factories, changes], [], EvePhases.Policies()));
        Assert.True(admitted.Accepted);
        var simulation = new Simulation(admitted.Value!);
        var space = simulation.Api<SpaceApi>(Space);
        simulation.AdvanceTo(1_000_000);
        var saved = simulation.Capture();
        var before = simulation.StateHash();
        var atChange = Oracle(Initial, Direction * (speed * 1.25), inertia * mass / 1e6, 1.5);
        var atBrake = Oracle(atChange, Direction * speed, inertia * 0.75 * mass * 2 / 1e6, 1);
        var expected = Oracle(atBrake, Vec3.Zero, inertia * 0.75 * mass * 2 / 1e6, 1.5);
        simulation.AdvanceTo(4_000_000);
        Check(expected, space.Read(Ship));
        var motion = session.Definition.Ships[0].Fitted!;
        var attributes = simulation.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        Close(speed, attributes.Attribute(Ship, motion.SpeedSlot));
        Close(inertia * 0.75, attributes.Attribute(Ship, motion.InertiaSlot));
        Close(mass * 2, attributes.Attribute(Ship, motion.MassSlot));
        var hash = simulation.StateHash();
        var exact = space.Read(Ship);
        simulation.Restore(saved);
        Assert.Equal(before, simulation.StateHash());
        simulation.AdvanceTo(4_000_000);
        Assert.Equal(hash, simulation.StateHash());
        Assert.Equal(exact, space.Read(Ship));
        var fork = new Simulation(admitted.Value!);
        fork.Restore(saved);
        fork.AdvanceTo(4_000_000);
        Assert.Equal(hash, fork.StateHash());
        simulation.AdvanceTo(5_000_000); // warm the queue before measuring
        long allocated;
        using (var allocation = new NEngine.Host.AllocationMeasurement())
        {
            simulation.AdvanceTo(100_000_000);
            allocated = allocation.AllocatedBytes;
        }
        Assert.Equal(0, allocated);
    }

    [Fact]
    public void AllocationMeasurementStillCountsActualAllocations()
    {
        using var allocation = new NEngine.Host.AllocationMeasurement();
        GC.KeepAlive(new byte[4096]);
        Assert.True(allocation.AllocatedBytes >= 4096);
    }

    [Fact]
    public void StationaryFitAndLegacyShipsStayStationary()
    {
        var fit = FitCompiler.Compile(Shared.Data, Eft.Parse(Shared.Data, "[Rifter, still]",
            SkillProfile.AllFive).Fit!);
        foreach (var compiled in new CompiledFit?[] { null, fit })
        {
            var ship = Input(compiled, Vec3.Zero) with { Velocity = Vec3.Zero };
            var admitted = CombatAdmission.Compile(new(17, [ship]));
            Assert.True(admitted.Accepted);
            var simulation = new Simulation(admitted.Value!.Simulation);
            simulation.AdvanceTo(10_000_000);
            Assert.Equal(new SpaceRow(Initial.Position, Vec3.Zero), simulation.Api<SpaceApi>(Space).Read(Ship));
        }
        Assert.Equal(CombatAdmissionError.UnsupportedMotion,
            CombatAdmission.Compile(new(17, [Input(null, Vec3.Zero)])).Error);
        Assert.Equal(CombatAdmissionError.Value,
            CombatAdmission.Compile(new(17, [Input(fit, new(2, 0, 0))])).Error);
    }

    private static CombatSession Admit(CompiledFit fit, Vec3 thrust, bool live = false)
    {
        var result = CombatAdmission.Compile(new(17, [Input(fit, thrust)]), replayProjection: live);
        Assert.True(result.Accepted, result.Location);
        return result.Value!;
    }

    private static CombatShipInput Input(CompiledFit? fit, Vec3 thrust) =>
        new("r", "a", Initial.Position, Initial.Velocity, 40, 10000, 1, 100, 10, 100, 10,
            new(0, 0, new(1, 1, 1, 1)), new(0, 0, new(1, 1, 1, 1)), new(100, 100, new(1, 1, 1, 1)), [], [],
            fit is null ? null : new(fit, thrust));

    // Independent analytic reference: UniWiki Acceleration oldid=223978, plus the integral of v(t).
    // Uses the platform math library on the cold test path, never the production DetMath implementation.
    internal static SpaceRow Oracle(SpaceRow start, Vec3 desired, double tau, double t)
    {
        var exponential = Math.Exp(-t / tau);
        return new(start.Position + desired * t + (start.Velocity - desired) * (tau * (1 - exponential)),
            desired + (start.Velocity - desired) * exponential);
    }

    internal static void Check(SpaceRow expected, SpaceRow actual)
    {
        Close(expected.Position.X, actual.Position.X); Close(expected.Position.Y, actual.Position.Y);
        Close(expected.Position.Z, actual.Position.Z); Close(expected.Velocity.X, actual.Velocity.X);
        Close(expected.Velocity.Y, actual.Velocity.Y); Close(expected.Velocity.Z, actual.Velocity.Z);
    }

    private static void Close(double expected, double actual) =>
        Assert.True(Math.Abs(expected - actual) <= 1e-9 * Math.Max(1, Math.Abs(expected)),
            $"expected {expected:R}, actual {actual:R}");

    private sealed class ChangeFactory(int[] slots, double inertia, double mass) : IModuleFactory
    {
        public ModuleId Id => new(7);
        public ISimulationModule Create() => new Changes(slots, inertia, mass);
    }

    private sealed class Changes(int[] slots, double inertia, double mass) : ISimulationModule
    {
        private SpaceCommands commands = null!;
        public void Initialize(ModuleContext context)
        {
            context.Schedule(new(1_500_000, new(0), 0, context.Id, 1, Ship, 0, 0));
            context.Schedule(new(2_500_000, new(0), 0, context.Id, 2, Ship, 0, 0));
        }
        public void Bind(ModuleContext context) => commands = SpaceCommands.Bind(context);
        public void Handle(in ScheduledEvent item, ModuleContext context)
        {
            if (item.Data.Code == 2) { commands.SetThrust(Ship, Vec3.Zero); return; }
            commands.SetBase(Ship, slots[0], 0);
            commands.SetBase(Ship, slots[1], inertia);
            commands.SetBase(Ship, slots[2], mass);
        }
        public void Apply(in DeferredCommand command, ModuleContext context) { }
        public void Settle(ModuleContext context) { }
    }
}

[CollectionDefinition(DisableParallelization = true)]
public sealed class MotionAllocationCollection;
