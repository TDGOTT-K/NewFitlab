using NEngine.Kernel.Attributes;
using NEngine.Kernel.Runtime;
using Xunit;

namespace NEngine.Kernel.Tests.Attributes.Replay;

public sealed class ReplayOwnershipTests
{
    [Fact]
    public async Task ReplayIsIndependentOfRuntimeAndConcurrentCalls()
    {
        var builder = new AttributeProgramBuilder(); builder.AddSlot(10, true, true);
        builder.AddSlot(2, true, true); builder.AddSlotModifier(0, "a", ModifierOperation.ModAdd, false, 0, 1);
        var program = builder.Build().Program!; var state = new AttributeState(program);
        var expected = AttributeEvaluationReplay.ReplayInitialEvaluation(program);
        var before = Hash(state); var count = state.RecomputeCount;
        var snapshot = state.Capture(); state.SetBase(0, 20); state.Settle();
        var changed = Hash(state);
        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
        {
            var replay = AttributeEvaluationReplay.ReplayInitialEvaluation(program);
            Assert.NotSame(expected.Events, replay.Events); Assert.NotSame(expected.Slots, replay.Slots);
            Assert.Equal(expected.Events, replay.Events); Assert.Equal(expected.Slots, replay.Slots);
            Assert.Throws<NotSupportedException>(() => ((IList<AttributeReplayEvent>)replay.Events).Clear());
            Assert.Throws<NotSupportedException>(() => ((IList<AttributeReplaySlot>)replay.Slots)[0] = default);
        })));
        Assert.Equal(changed, Hash(state)); state.Restore(snapshot);
        Assert.Equal(before, Hash(state)); Assert.Equal(count, state.RecomputeCount);
        ReplayOracleTests.Bits(12, state.Get(0)); ReplayOracleTests.Bits(12, expected.Slots[0].Value);
    }

    [Fact]
    public void ReplayResultsRemainOriginalWhenOtherProgramsAndStatesChange()
    {
        var first = new AttributeProgramBuilder(); first.AddSlot(-0.0, true, true);
        var second = new AttributeProgramBuilder(); second.AddSlot(9, true, true); second.AddSlot(0, false, true);
        var a = AttributeEvaluationReplay.ReplayInitialEvaluation(first.Build().Program!);
        var b = AttributeEvaluationReplay.ReplayInitialEvaluation(second.Build().Program!);
        ReplayOracleTests.Bits(-0.0, a.Slots[0].Value); ReplayOracleTests.Bits(9, b.Slots[0].Value);
        Assert.Equal(AttributeFault.DefaultMissing, b.Slots[1].Fault);
        Assert.Null(b.Slots[1].Value); Assert.Equal(2, b.Events.Count(e => e.Slot == 1));
        Assert.Single(a.Slots); Assert.Equal(2, a.Events.Count);
    }

    private static string Hash(AttributeState state)
    {
        using var writer = new StateWriter(); state.WriteState(writer); return writer.Finish();
    }
}
