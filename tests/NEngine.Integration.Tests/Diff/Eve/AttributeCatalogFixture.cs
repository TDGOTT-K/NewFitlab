using NEngine.Host.Admission;
using NEngine.Core.Dogma;
using NEngine.Dogma;
using NEngine.Host;
using NEngine.Integration.Tests.Dogma;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Sample;
using NEngine.Testing;
using Xunit;

namespace NEngine.Integration.Tests.Diff.Eve;

// The same graph, operations and four boundaries as AttributeBoundaryDifferentialTests.
// These are test adapters over the frozen evaluator and the real compiled Sample runtime.
internal sealed class AttributeCatalogFixture
{
    internal static readonly ProjectionSchema Schema = new("attribute-root-v1",
        new(new FieldDefinition("value", ScalarKind.DoubleBits)));
    private readonly GraphFixture graph = new();
    private readonly EngineSession session;
    private readonly int rootSlot;

    internal AttributeCatalogFixture()
    {
        graph.Attribute(1, 10);
        graph.Attribute(2, 2);
        graph.Modifier("source", 2, 1, 2);
        var compilation = DogmaProgramCompiler.Compile(graph.Input(), [graph.Root]);
        Assert.NotNull(compilation.Value);
        var compiled = compilation.Value!;
        Assert.True(compiled.TrySlot(new("ship", 2), out var inputSlot));
        rootSlot = compiled.RootSlot(0);
        var seeds = new[]
        {
            Seed(1, AttributeSampleOperation.SetBase, 4), Seed(2, AttributeSampleOperation.AddDynamic, 3),
            Seed(3, AttributeSampleOperation.ChangeDynamic, 5), Seed(4, AttributeSampleOperation.RemoveDynamic, 0)
        };
        var admitted = EngineSession.Create(new SimulationInput(1, 1, 1, 16, 100,
            [new AttributeRelayFactory(new(0), new(1), compiled.Program, inputSlot, rootSlot, 1),
             new AccumulatorFactory(new(1), new(1))], seeds));
        Assert.NotNull(admitted.Session);
        session = admitted.Session;
    }

    internal double OracleValue(long timeUs)
    {
        graph.Oracle.Definitions[2] = graph.Oracle.Definitions[2] with { DefaultValue = 4 };
        graph.Oracle.Modifiers.RemoveAll(m => m.Id == "sample.external");
        if (timeUs is 2 or 3)
        {
            graph.Oracle.Definitions[3] = new(3, "external", null, timeUs == 2 ? 3 : 5, true);
            graph.Oracle.Modifiers.Add(new("sample.external", "ship", 3, "ship", 1, 2, false, 0));
        }
        return new DogmaEvaluator(graph.Oracle).Evaluate("ship", 1).Value;
    }

    internal double CandidateValue(long timeUs)
    {
        session.AdvanceTo(timeUs);
        return session.ReadAttributes(new(0), 0).Get(new(0, 0), rootSlot);
    }

    internal static BoundaryProjection Project(long timeUs, double value) =>
        new(timeUs, Schema, new(("value", Scalar.Number(value))));
    internal IBoundaryAdapter Oracle => new ValueAdapter(OracleValue);
    internal IBoundaryAdapter Candidate => new ValueAdapter(CandidateValue);

    private static EventSeed Seed(long time, AttributeSampleOperation operation, double value) =>
        new(time, new(0), 0, new(0), (int)operation, new(0, 0), 0, value);
    private sealed class ValueAdapter(Func<long, double> value) : IBoundaryAdapter
    {
        public BoundaryProjection AdvanceAndProject(long timeUs) => Project(timeUs, value(timeUs));
    }
}
