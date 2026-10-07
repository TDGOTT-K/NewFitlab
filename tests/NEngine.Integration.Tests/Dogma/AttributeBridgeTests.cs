using NEngine.Host.Admission;
using NEngine.Dogma;
using NEngine.Host;
using NEngine.Kernel.Attributes;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Sample;
using Xunit;

namespace NEngine.Integration.Tests.Dogma;

public sealed class AttributeBridgeTests
{
    [Fact]
    public void CompiledGraphThroughModuleSettleMessagesAndForkMatchesFreshReplay()
    {
        var f = new GraphFixture();
        f.Attribute(1, 10);
        f.Attribute(2, 2);
        f.Modifier("source", 2, 1, 2);
        var graph = DogmaProgramCompiler.Compile(f.Input(), [f.Root]).Value!;
        Assert.True(graph.TrySlot(new("ship", 2), out var inputSlot));
        var outputSlot = graph.RootSlot(0);
        var input = new SimulationInput(2, 1, 1, 16, 100,
            [new AttributeRelayFactory(new(0), new(1), graph.Program, inputSlot, outputSlot, 1),
             new AccumulatorFactory(new(1), new(1))],
            [Seed(1, AttributeSampleOperation.SetBase, 4), Seed(2, AttributeSampleOperation.AddDynamic, 3),
             Seed(3, AttributeSampleOperation.ChangeDynamic, 5), Seed(4, AttributeSampleOperation.RemoveDynamic, 0)]);
        var session = EngineSession.Create(input).Session!;
        session.AdvanceTo(2);
        Assert.Equal(17, session.ReadAttributes(new(0), 0).Get(new(0, 0), outputSlot));
        Assert.False((object)session.ReadAttributes(new(0), 0) is AttributeTableWriter);
        var checkpoint = session.Checkpoint();
        var fork = session.Fork(checkpoint);
        Assert.Equal(session.StateHash(), fork.StateHash());
        session.AdvanceTo(4);
        Assert.Equal(17, fork.ReadAttributes(new(0), 0).Get(new(0, 0), outputSlot));
        fork.AdvanceTo(4);
        var replay = EngineSession.Create(input).Session!;
        replay.AdvanceTo(4);
        Assert.Equal(14 + 17 + 19 + 14, session.ReadTable<AccumulatorRow>(new(1), 0).Read(new(0, 0)).Value);
        Assert.Equal(session.StateHash(), fork.StateHash());
        Assert.Equal(session.StateHash(), replay.StateHash());
    }

    private static EventSeed Seed(long time, AttributeSampleOperation code, double value) =>
        new(time, new(0), 0, new(0), (int)code, new(0, 0), 0, value);

    [Fact]
    public void FailedUnsettledRunCannotContaminateEarlierCheckpoint()
    {
        var f = new GraphFixture();
        f.Attribute(1, 0);
        f.Attribute(2, double.MaxValue);
        f.Modifier("multiply", 2, 1, 4);
        var graph = DogmaProgramCompiler.Compile(f.Input(), [f.Root]).Value!;
        var slot = graph.RootSlot(0);
        var input = new SimulationInput(1, 1, 1, 16, 100,
            [new AttributeRelayFactory(new(0), new(1), graph.Program, slot, slot, 1),
             new AccumulatorFactory(new(1), new(1))], [Seed(1, AttributeSampleOperation.SetBase, 2)]);
        var session = EngineSession.Create(input).Session!;
        var checkpoint = session.Checkpoint();
        var expected = session.StateHash();
        Assert.Throws<AttributeFaultException>(() => session.AdvanceTo(1));
        Assert.Throws<KernelFaultException>(() => session.Checkpoint());
        var fork = session.Fork(checkpoint);
        Assert.Equal(expected, fork.StateHash());
        Assert.Throws<AttributeFaultException>(() => fork.AdvanceTo(1));
    }
}
