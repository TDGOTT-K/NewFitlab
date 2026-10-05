using NEngine.Core.Dogma;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Kernel.Tests.Attributes.DeferredInitial;

internal static class DeferredInitialAssertions
{
    internal static AttributeInitialTrace Check(AttributeProgram program, params int[] postorder)
    {
        var recorder = new AttributeReplayRecorder(program);
        var state = AttributeState.CreateDeferredInitial(program, recorder);
        var untraced = AttributeState.CreateDeferredInitial(program, null);
        Assert.Equal(0, state.RecomputeCount);
        state.InitializeInitialSlots(postorder);
        untraced.InitializeInitialSlots(postorder);
        var trace = recorder.FinishInitialized(state);
        var selected = postorder.Distinct().ToArray();
        Assert.Equal(selected.Length, state.RecomputeCount);
        Assert.Equal(selected.Length, untraced.RecomputeCount);
        Assert.Equal(selected.Order(), trace.Slots.Select(s => s.Slot));
        Assert.Equal(selected, trace.Events.Where(e => e.Kind == AttributeReplayKind.SlotStart).Select(e => e.Slot));
        Assert.Equal(selected, trace.Events.Where(e => e.Kind == AttributeReplayKind.SlotEnd).Select(e => e.Slot));
        var eager = new AttributeState(program);
        var replay = AttributeEvaluationReplay.ReplayInitialEvaluation(program);
        foreach (var slot in trace.Slots)
        {
            Assert.Equal(eager.FaultOf(slot.Slot), slot.Fault);
            Assert.Equal(slot.Fault, untraced.FaultOf(slot.Slot));
            if (slot.Fault == AttributeFault.None)
            {
                Bits(eager.Get(slot.Slot), slot.Value);
                Bits(eager.Get(slot.Slot), untraced.Get(slot.Slot));
            }
            else Assert.Null(slot.Value);
            Events(replay.Events.Where(e => e.Slot == slot.Slot), trace.Events.Where(e => e.Slot == slot.Slot));
        }
        return trace;
    }

    internal static void Oracle(OracleCase fixture, AttributeInitialTrace trace, int target)
    {
        var expected = new DogmaEvaluator(fixture.Graph).Evaluate("ship", target + 1);
        Bits(expected.Value, Assert.Single(trace.Slots, s => s.Slot == target).Value);
        var apply = trace.Events.Where(e => e.Slot == target && e.Kind == AttributeReplayKind.Apply).ToArray();
        // Bound steps have their own event kinds; this helper is for modifier-only fixtures.
        Assert.Equal(expected.Steps.Count, apply.Length);
        for (var i = 0; i < apply.Length; i++)
        {
            var step = expected.Steps[i];
            Assert.Equal(step.ModifierId, apply[i].ModifierId);
            Assert.Equal((ModifierOperation)step.Operation, apply[i].Operation);
            Bits(step.SourceValue, apply[i].Operand);
            Bits(step.Before, apply[i].Input);
            Bits(step.After, apply[i].Result);
            Bits(step.Penalty, apply[i].Penalty);
        }
    }

    internal static void Events(IEnumerable<AttributeReplayEvent> expected, IEnumerable<AttributeReplayEvent> actual)
    {
        var left = expected.ToArray();
        var right = actual.ToArray();
        Assert.Equal(left.Length, right.Length);
        for (var i = 0; i < left.Length; i++)
        {
            var a = left[i]; var b = right[i];
            Assert.Equal(a with { Input = null, Operand = null, Factor = null, Penalty = null, Result = null },
                b with { Input = null, Operand = null, Factor = null, Penalty = null, Result = null });
            NullableBits(a.Input, b.Input); NullableBits(a.Operand, b.Operand);
            NullableBits(a.Factor, b.Factor); NullableBits(a.Penalty, b.Penalty); NullableBits(a.Result, b.Result);
        }
    }

    internal static void Bits(double expected, double? actual)
    {
        Assert.True(actual.HasValue);
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected), BitConverter.DoubleToInt64Bits(actual.Value));
    }

    private static void NullableBits(double? expected, double? actual)
    {
        Assert.Equal(expected.HasValue, actual.HasValue);
        if (expected.HasValue) Bits(expected.Value, actual);
    }
}
