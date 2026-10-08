using NEngine.Kernel.Admission;
using NEngine.Kernel.Runtime;
using System.Text.Json;
using Xunit;

namespace NEngine.Integration.Tests.Runtime;

public sealed class PhasePlanTests
{
    [Fact]
    public void DependenciesTakePrecedenceAndRegistrationOrderDoesNotMatter()
    {
        var specs = new PhaseSpec[]
        {
            new("damage", default, ["arrival"], -100), new("arrival", default, ["pulse"]),
            new("pulse", new(PhaseCommit.AfterEvent, CommandOrder.Emission), [])
        };
        var a = PhasePlanCompiler.Compile(specs).Value!;
        var b = PhasePlanCompiler.Compile(specs.Reverse().ToArray()).Value!;
        Assert.Equal(new[] { "pulse", "arrival", "damage" }, a.Names);
        Assert.Equal(a.Names, b.Names);
        Assert.True(a.TryResolve("arrival", out var id));
        Assert.Equal(new PhaseId(1), id);
        Assert.Equal(PhaseCommit.AfterEvent, a.Policies[0].Commit);
    }

    [Fact]
    public void PriorityAndOrdinalNamesBreakOnlyUnconstrainedTies()
    {
        var result = PhasePlanCompiler.Compile([
            new("b", default, []), new("a", default, []), new("c", default, [], -1)]).Value!;
        Assert.Equal(new[] { "c", "a", "b" }, result.Names);
    }

    [Fact]
    public void BrokenStageGraphsAreRejectedBeforeRuntime()
    {
        Assert.Equal(PhasePlanError.Empty, PhasePlanCompiler.Compile([]).Error);
        Assert.Equal(PhasePlanError.MissingDependency,
            PhasePlanCompiler.Compile([new("a", default, ["missing"])]).Error);
        Assert.Equal(PhasePlanError.Cycle, PhasePlanCompiler.Compile([
            new("a", default, ["b"]), new("b", default, ["a"])]).Error);
        Assert.Equal(PhasePlanError.DuplicateName, PhasePlanCompiler.Compile([
            new("a", default, []), new("a", default, [])]).Error);
    }

    [Fact]
    public void FrozenSourceSkeletonCanBeResolvedWithoutInventingRuntimePolicies()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory!.FullName, "NEngine.slnx"))) directory = directory.Parent;
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(directory.FullName,
            "docs/contracts/phase-contract.json")));
        var stages = json.RootElement.GetProperty("stages").EnumerateArray().Select(s => new PhaseSpec(
            s.GetProperty("name").GetString()!, default,
            s.GetProperty("after").EnumerateArray().Select(x => x.GetString()!).ToArray())).ToArray();
        var compiled = PhasePlanCompiler.Compile(stages.Reverse().ToArray()).Value!;
        Assert.Equal(stages.Select(s => s.Name), compiled.Names);
        // Default policies here are test data, not an accepted EVE pipeline.
        Assert.False(json.RootElement.GetProperty("runtime_registration_enabled").GetBoolean());
    }

    [Theory]
    [InlineData(PhaseCommit.AfterPhase, CommandOrder.SourceThenProducer, 13, 0)]
    [InlineData(PhaseCommit.AfterPhase, CommandOrder.Emission, 31, 0)]
    [InlineData(PhaseCommit.AfterEvent, CommandOrder.Emission, 31, 31)]
    public void ExplicitBarrierAndCommandOrderControlSameTimeVisibility(
        PhaseCommit commit, CommandOrder order, double expectedSum, double expectedObserved)
    {
        var input = new SimulationInput(3, 3, 1, 8, 100,
            [new ProbeFactory(new(0)), new ProbeFactory(new(1)), new ProbeFactory(new(2))],
            [Seed(0, 0, 2, 3), Seed(1, 0, 0, 1), Seed(2, 2, 0, 0)], [new(commit, order)]);
        var admission = SimulationAdmission.Compile(input);
        var simulation = new Simulation(admission.Value!);
        simulation.AdvanceTo(1);
        Assert.Equal(expectedSum, simulation.ReadTable<Row>(new(1), 0).Read(new(0, 0)).Value);
        Assert.Equal(expectedObserved, simulation.ReadTable<Row>(new(2), 0).Read(new(0, 0)).Value);
    }

    private static EventSeed Seed(long order, int module, int source, double value) =>
        new(1, new(0), order, new(module), 0, new(source, 0), 0, value);
    private readonly record struct Row(double Value);
    private sealed class Codec : IRowCodec<Row>
    {
        public void Write(StateWriter writer, in Row row) => writer.Double(row.Value);
    }
    private sealed class ProbeFactory(ModuleId id) : IModuleFactory
    {
        public ModuleId Id => id;
        public ISimulationModule Create() => new Probe(id);
    }
    private sealed class Probe(ModuleId id) : ISimulationModule
    {
        private TableWriter<Row> table = null!;
        private ITableView<Row> sink = null!;
        public void Initialize(ModuleContext context) => table = context.CreateTable(new Codec());
        public void Bind(ModuleContext context) => sink = context.ReadTable<Row>(new(1), 0);
        public void Handle(in ScheduledEvent item, ModuleContext context)
        {
            if (id.Value == 0)
                context.Send(new(1), new(item.Data.Entity, new(0, 0), EntityId.None, 0, 0, item.Data.Value));
            else table.Write(new(0, 0), sink.Read(new(0, 0)));
        }
        public void Apply(in DeferredCommand command, ModuleContext context) =>
            table.Write(new(0, 0), new Row(table.Read(new(0, 0)).Value * 10 + command.Data.Value));
        public void Settle(ModuleContext context) { }
    }
}
