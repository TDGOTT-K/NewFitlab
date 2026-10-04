using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Dogma;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.Dogma.Segmented;

internal static class SegmentedChecks
{
    internal static AttributeKey Key(int id) => new("ship", id);

    internal static GraphFixture Chain()
    {
        var f = new GraphFixture();
        for (var i = 1; i <= 129; i++)
        {
            f.Attribute(i, 1);
            if (i > 1) f.Modifier("m" + i, i - 1, i, 7);
        }
        return f;
    }

    internal static void Check(GraphFixture fixture, GraphSegmentedPrefixCompileResult result)
    {
        var compiled = Assert.IsType<CompiledAttributeGraph>(result.Value);
        var state = compiled.CreateState();
        var replay = AttributeEvaluationReplay.ReplayInitialEvaluation(compiled.Program);
        Assert.Equal(compiled.Program.SlotCount, state.RecomputeCount);
        Assert.Equal(compiled.Program.SlotCount, replay.Slots.Count);
        var keys = Enumerable.Range(0, compiled.Program.SlotCount).Select(compiled.Key).ToArray();
        var baseline = DogmaProgramCompiler.Compile(fixture.Input(), keys);
        Assert.Equal(GraphError.None, baseline.Error);
        var oldState = baseline.Value!.CreateState();
        for (var i = 0; i < keys.Length; i++)
        {
            Assert.Equal(keys[i], baseline.Value.Key(i));
            Assert.Equal(oldState.FaultOf(i), state.FaultOf(i));
            Assert.Equal(state.FaultOf(i), replay.Slots[i].Fault);
            Assert.Single(replay.Events, e => e.Slot == i && e.Kind == AttributeReplayKind.SlotStart);
            Assert.Single(replay.Events, e => e.Slot == i && e.Kind == AttributeReplayKind.SlotEnd);
            if (state.FaultOf(i) == AttributeFault.None)
            {
                Bits(oldState.Get(i), state.Get(i));
                Bits(state.Get(i), replay.Slots[i].Value!.Value);
            }
            else Assert.Null(replay.Slots[i].Value);
        }
        CheckRoots(result.QualificationRootSlots);
        CheckRoots(Enumerable.Range(0, compiled.RootCount).Select(compiled.RootSlot));
        Assert.Equal(compiled.Program.SlotCount, state.RecomputeCount);

        void CheckRoots(IEnumerable<int> slots)
        {
            var oracle = new DogmaEvaluator(fixture.Oracle);
            foreach (var slot in slots)
            {
                var key = compiled.Key(slot);
                double expected = 0;
                var exception = Record.Exception(() => expected = oracle.Evaluate(key.Item, key.Attribute).Value);
                if (exception is EngineException failure)
                    Assert.Equal(Code(state.FaultOf(slot)), failure.Code);
                else
                {
                    Assert.Null(exception);
                    Assert.Equal(AttributeFault.None, state.FaultOf(slot));
                    Bits(expected, state.Get(slot));
                }
            }
        }
    }

    internal static void Bits(double expected, double actual) =>
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected), BitConverter.DoubleToInt64Bits(actual));

    private static string Code(AttributeFault fault) => fault switch
    {
        AttributeFault.DefaultMissing => "DOGMA_DEFAULT_MISSING",
        AttributeFault.DivideByZero => "DOGMA_DIVIDE_BY_ZERO",
        _ => throw new InvalidOperationException("Unexpected fault: " + fault),
    };
}
