using NEngine.Admission;
using NEngine.Core.Dogma;
using NEngine.Dogma;
using NEngine.Host;
using NEngine.Integration.Tests.Dogma;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Sample;
using NEngine.Testing;
using Xunit;

namespace NEngine.Integration.Tests.Diff;

/// <summary>Uses the real frozen evaluator for expected values, through the reusable boundary runner.</summary>
public sealed class AttributeBoundaryDifferentialTests
{
    private static readonly ProjectionSchema Schema = new("attribute-root-v1",
        new(new FieldDefinition("value", ScalarKind.DoubleBits)));

    [Fact]
    public void FourBoundariesCompareFrozenGraphToCompiledModuleRuntime()
    {
        var fixture = new GraphFixture();
        fixture.Attribute(1, 10);
        fixture.Attribute(2, 2);
        fixture.Modifier("source", 2, 1, 2);
        var compiled = DogmaProgramCompiler.Compile(fixture.Input(), [fixture.Root]).Value!;
        Assert.True(compiled.TrySlot(new("ship", 2), out var inputSlot));
        var seeds = new[]
        {
            Seed(1, AttributeSampleOperation.SetBase, 4), Seed(2, AttributeSampleOperation.AddDynamic, 3),
            Seed(3, AttributeSampleOperation.ChangeDynamic, 5), Seed(4, AttributeSampleOperation.RemoveDynamic, 0)
        };
        var session = EngineSession.Create(new SimulationInput(1, 1, 1, 16, 100,
            [new AttributeRelayFactory(new(0), new(1), compiled.Program, inputSlot, compiled.RootSlot(0), 1),
             new AccumulatorFactory(new(1), new(1))], seeds)).Session!;
        var oracle = new Oracle(fixture);
        var candidate = new Candidate(session, compiled.RootSlot(0));
        var result = DifferentialRun.Compare("attribute-relay-four-boundaries",
            "d45e7547f6daba2a9d94707ac30d85b2e60b59c8", oracle, candidate, [1, 2, 3, 4], TimeSpan.FromSeconds(5));
        Assert.True(result.Difference.Equal, string.Join("\n", result.Difference.Details));
        Assert.Equal(4, result.ComparedBoundaries);
        Assert.Null(result.FirstFailedBoundary);
    }

    private static EventSeed Seed(long time, AttributeSampleOperation operation, double value) =>
        new(time, new(0), 0, new(0), (int)operation, new(0, 0), 0, value);

    private sealed class Candidate(EngineSession session, int slot) : IBoundaryAdapter
    {
        public BoundaryProjection AdvanceAndProject(long timeUs)
        {
            session.AdvanceTo(timeUs);
            var value = session.ReadAttributes(new(0), 0).Get(new(0, 0), slot);
            return new(timeUs, Schema, new(("value", Scalar.Number(value))));
        }
    }

    private sealed class Oracle(GraphFixture fixture) : IBoundaryAdapter
    {
        public BoundaryProjection AdvanceAndProject(long timeUs)
        {
            fixture.Oracle.Definitions[2] = fixture.Oracle.Definitions[2] with { DefaultValue = 4 };
            fixture.Oracle.Modifiers.RemoveAll(m => m.Id == "sample.external");
            if (timeUs is 2 or 3)
            {
                fixture.Oracle.Definitions[3] = new(3, "external", null, timeUs == 2 ? 3 : 5, true);
                fixture.Oracle.Modifiers.Add(new("sample.external", "ship", 3, "ship", 1, 2, false, 0));
            }
            var value = new DogmaEvaluator(fixture.Oracle).Evaluate("ship", 1).Value;
            return new(timeUs, Schema, new(("value", Scalar.Number(value))));
        }
    }
}
