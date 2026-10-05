using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Kernel.Tests.Attributes.DeferredInitial;

public sealed class DeferredInitialTests
{
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void ConstructionAndEmptyClosurePerformNoEvaluation(bool emptyProgram)
    {
        var builder = new AttributeProgramBuilder();
        if (!emptyProgram) builder.AddSlot(0, false, true);
        var program = builder.Build().Program!;
        var recorder = new AttributeReplayRecorder(program);
        var state = AttributeState.CreateDeferredInitial(program, recorder);
        state.InitializeInitialSlots([]);
        Assert.Equal(0, state.RecomputeCount);
        Assert.Equal(0, state.InitializedSlotCount);
        Assert.False(state.HasPendingChanges);
        var trace = recorder.FinishInitialized(state);
        Assert.Empty(trace.Events); Assert.Empty(trace.Slots);
    }

    [Fact]
    public void UnselectedExclusiveFaultTailHasNoComputationOrEvents()
    {
        var builder = new AttributeProgramBuilder();
        builder.AddSlot(12, true, true); // Selected branch root.
        builder.AddSlot(0, false, true); // Exclusive faulted tail dependency.
        builder.AddSlot(1, true, true); // Exclusive tail consumer.
        builder.AddSlotModifier(2, "missing", ModifierOperation.ModAdd, false, 0, 1);
        var program = builder.Build().Program!;
        var recorder = new AttributeReplayRecorder(program);
        var state = AttributeState.CreateDeferredInitial(program, recorder);
        state.InitializeInitialSlots([0]);
        var first = recorder.FinishInitialized(state);
        Assert.Equal(1, state.RecomputeCount);
        Assert.Equal(0, Assert.Single(first.Slots).Slot);
        DeferredInitialAssertions.Bits(12, first.Slots[0].Value);
        Assert.All(first.Events, e => Assert.Equal(0, e.Slot));
        Assert.False(state.IsInitialSlotInitialized(1)); Assert.False(state.IsInitialSlotInitialized(2));
        // Selecting that same physical tail later now computes and exposes its fault.
        state.InitializeInitialSlots([1, 2]);
        var second = recorder.FinishInitialized(state);
        Assert.Equal(3, state.RecomputeCount);
        Assert.Equal(AttributeFault.DefaultMissing, second.Slots[1].Fault);
        Assert.Equal(AttributeFault.DefaultMissing, second.Slots[2].Fault);
        Assert.Null(second.Slots[1].Value); Assert.Null(second.Slots[2].Value);
        Assert.Single(first.Slots); Assert.Equal(2, first.Events.Count);
    }

    [Fact]
    public void DuplicateAndOverlappingClosuresComputeEachSlotOnlyOnceInActualOrder()
    {
        var builder = new AttributeProgramBuilder();
        builder.AddSlot(10, true, true); builder.AddSlot(20, true, true); builder.AddSlot(3, true, true);
        builder.AddSlotModifier(0, "a", ModifierOperation.ModAdd, false, 0, 2);
        builder.AddSlotModifier(1, "b", ModifierOperation.ModAdd, false, 0, 2);
        var program = builder.Build().Program!;
        var recorder = new AttributeReplayRecorder(program);
        var state = AttributeState.CreateDeferredInitial(program, recorder);
        state.InitializeInitialSlots([2, 0, 2, 0]);
        var first = recorder.FinishInitialized(state);
        Assert.Equal(new[] { 0, 2 }, first.Slots.Select(s => s.Slot));
        Assert.Equal(2, state.RecomputeCount);
        state.InitializeInitialSlots([2, 1, 0, 1]);
        var second = recorder.FinishInitialized(state);
        Assert.Equal(3, state.RecomputeCount);
        Assert.Equal(new[] { 2, 0, 1 },
            second.Events.Where(e => e.Kind == AttributeReplayKind.SlotStart).Select(e => e.Slot));
        foreach (var slot in second.Slots)
        {
            Assert.Single(second.Events, e => e.Slot == slot.Slot && e.Kind == AttributeReplayKind.SlotStart);
            Assert.Single(second.Events, e => e.Slot == slot.Slot && e.Kind == AttributeReplayKind.SlotEnd);
        }
        DeferredInitialAssertions.Bits(13, second.Slots[0].Value);
        DeferredInitialAssertions.Bits(23, second.Slots[1].Value);
        DeferredInitialAssertions.Events(first.Events, second.Events.Take(first.Events.Count));
        Assert.Equal(2, first.Slots.Count);
    }

    [Fact]
    public void InterleavedSessionsAndReturnedTracesOwnIndependentClosedData()
    {
        var builder = new AttributeProgramBuilder();
        builder.AddSlot(-0.0, true, true); builder.AddSlot(9, true, true);
        var program = builder.Build().Program!;
        var recorderA = new AttributeReplayRecorder(program); var recorderB = new AttributeReplayRecorder(program);
        var a = AttributeState.CreateDeferredInitial(program, recorderA);
        var b = AttributeState.CreateDeferredInitial(program, recorderB);
        a.InitializeInitialSlots([0]); b.InitializeInitialSlots([1]);
        var first = recorderA.FinishInitialized(a); var other = recorderB.FinishInitialized(b);
        Assert.Equal(0, Assert.Single(first.Slots).Slot); Assert.Equal(1, Assert.Single(other.Slots).Slot);
        DeferredInitialAssertions.Bits(-0.0, first.Slots[0].Value);
        DeferredInitialAssertions.Bits(9, other.Slots[0].Value);
        Assert.False(a.IsInitialSlotInitialized(1)); Assert.False(b.IsInitialSlotInitialized(0));
        Assert.Throws<NotSupportedException>(() => ((IList<AttributeReplayEvent>)first.Events).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<AttributeReplaySlot>)first.Slots)[0] = default);
        a.InitializeInitialSlots([1]); b.InitializeInitialSlots([0]);
        var finalA = recorderA.FinishInitialized(a); var finalB = recorderB.FinishInitialized(b);
        Assert.Equal(2, a.RecomputeCount); Assert.Equal(2, b.RecomputeCount);
        Assert.Equal(2, first.Events.Count); Assert.Single(first.Slots);
        Assert.Equal(2, other.Events.Count); Assert.Single(other.Slots);
        Assert.Equal(new[] { 0, 1 }, finalA.Slots.Select(s => s.Slot));
        Assert.Equal(new[] { 0, 1 }, finalB.Slots.Select(s => s.Slot));
        Assert.NotSame(first.Events, finalA.Events); Assert.NotSame(first.Slots, finalA.Slots);
        Assert.Equal(new[] { 1, 0 },
            finalB.Events.Where(e => e.Kind == AttributeReplayKind.SlotStart).Select(e => e.Slot));
        var again = recorderA.FinishInitialized(a);
        Assert.NotSame(finalA.Events, again.Events);
        DeferredInitialAssertions.Events(finalA.Events, again.Events);
        Assert.Equal(finalA.Slots, again.Slots);
    }

    [Fact]
    public void InitialGuardBitsAndSignedZeroMatchOriginalEagerPath()
    {
        var builder = new AttributeProgramBuilder();
        builder.AddSlot(10, true, true); builder.AddSlot(2, true, true); builder.AddSlot(-0.0, true, true);
        builder.AddSlotModifier(0, "off", ModifierOperation.ModAdd, false, 0, 1, -1);
        builder.AddSlotModifier(0, "on", ModifierOperation.ModAdd, false, 0, 1, 1);
        var trace = DeferredInitialAssertions.Check(builder.Build().Program!, 1, 0, 2);
        DeferredInitialAssertions.Bits(-0.0, trace.Slots[2].Value);
        DeferredInitialAssertions.Bits(12, trace.Slots[0].Value);
        Assert.Equal("off", Assert.Single(trace.Events, e => e.Kind == AttributeReplayKind.Apply).ModifierId);
    }
}
