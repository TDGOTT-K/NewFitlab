using NEngine.Kernel.Attributes;
using NEngine.Kernel.Runtime;
using System.Security.Cryptography;
using Xunit;

namespace NEngine.Kernel.Tests.Attributes;

public sealed class AttributeSnapshotTests
{
    [Fact]
    public void DirtyBaseGuardAndDynamicsSurviveSnapshotWithoutPrematureSettle()
    {
        var program = Program();
        var original = new AttributeState(program);
        original.SetBase(0, 30);
        original.SetGuard(0, true);
        var handle = original.AddDynamic(0, "b", ModifierOperation.ModAdd, false, 0, 3);
        var snapshot = original.Capture();
        var restored = new AttributeState(program);
        restored.Restore(snapshot);
        Assert.True(restored.HasPendingChanges);
        Assert.True(restored.IsDynamicAlive(handle));
        Assert.Equal(Hash(original), Hash(restored));
        original.Settle();
        restored.Settle();
        Assert.Equal(35, restored.Get(0));
        Assert.Equal(Hash(original), Hash(restored));
        Assert.Equal(original.RecomputeCount, restored.RecomputeCount);
    }

    [Fact]
    public void RemovalGapsKeepExactOrderKeysAcrossRestore()
    {
        var original = new AttributeState(Program());
        var first = original.AddDynamic(0, "b1", ModifierOperation.ModAdd, false, 0, 1);
        original.AddDynamic(0, "b2", ModifierOperation.ModAdd, false, 0, 2);
        original.RemoveDynamic(first);
        original.Settle();
        var restored = new AttributeState(original.Program);
        restored.Restore(original.Capture());
        Assert.Equal(Hash(original), Hash(restored));
    }

    [Fact]
    public void FreeListOrderAndHandleGenerationsResumeExactly()
    {
        var original = new AttributeState(Program());
        var a = original.AddDynamic(0, "a1", ModifierOperation.ModAdd, false, 0, 1);
        Assert.False(original.IsDynamicAlive(default));
        var b = original.AddDynamic(0, "b1", ModifierOperation.ModAdd, false, 0, 1);
        original.RemoveDynamic(a);
        original.RemoveDynamic(b);
        var restored = new AttributeState(original.Program);
        restored.Restore(original.Capture());
        var next = original.AddDynamic(0, "c1", ModifierOperation.ModAdd, false, 0, 1);
        var restoredNext = restored.AddDynamic(0, "c1", ModifierOperation.ModAdd, false, 0, 1);
        Assert.Equal(next, restoredNext);
        Assert.Equal(b.Index, next.Index);
        Assert.NotEqual(b.Generation, next.Generation);
        Assert.False(restored.IsDynamicAlive(b));
        Assert.True(restored.IsDynamicAlive(next));
        Assert.Equal(Hash(original), Hash(restored));
    }

    [Fact]
    public void SnapshotsAreReusableAndDoNotAliasForks()
    {
        var original = new AttributeState(Program());
        var h = original.AddDynamic(0, "b", ModifierOperation.ModAdd, false, 0, 3);
        original.Settle();
        var snapshot = original.Capture();
        var expected = Hash(original);
        original.SetDynamicValue(h, 99);
        original.Settle();
        original.Restore(snapshot);
        Assert.Equal(expected, Hash(original));
        original.RemoveDynamic(h);
        original.Settle();
        original.Restore(snapshot);
        Assert.Equal(expected, Hash(original));
    }

    [Fact]
    public void FaultedValuesAndRecoverySurviveSnapshot()
    {
        var original = new AttributeState(Program());
        original.SetBase(0, double.PositiveInfinity);
        original.Settle();
        var restored = new AttributeState(original.Program);
        restored.Restore(original.Capture());
        Assert.Equal(AttributeFault.NonFinite, restored.FaultOf(0));
        Assert.Throws<AttributeFaultException>(() => restored.Get(0));
        Assert.Equal(Hash(original), Hash(restored));
        restored.SetBase(0, 10);
        restored.Settle();
        Assert.Equal(10, restored.Get(0));
    }

    [Fact]
    public void EqualCurrentValuesWithDifferentFutureBehaviorHaveDifferentHash()
    {
        var a = new AttributeState(Program());
        var builder = new AttributeProgramBuilder();
        builder.AddSlot(10, true, true);
        var b = new AttributeState(builder.Build().Program!);
        Assert.Equal(a.Get(0), b.Get(0));
        Assert.NotEqual(Hash(a), Hash(b));
        var original = Hash(a);
        var handle = a.AddDynamic(0, "b", ModifierOperation.ModAdd, false, 0, 0);
        a.Settle();
        Assert.Equal(10, a.Get(0));
        Assert.NotEqual(original, Hash(a));
        a.RemoveDynamic(handle);
        a.Settle();
        Assert.NotEqual(original, Hash(a)); // Allocator history determines future handle identity.
    }

    [Fact]
    public void ProgramMismatchIsRejected()
    {
        var first = new AttributeState(Program());
        var second = new AttributeState(Program());
        Assert.Equal(KernelFault.SnapshotMismatch,
            Assert.Throws<KernelFaultException>(() => second.Restore(first.Capture())).Fault);
    }

    [Fact]
    public void CanonicalProgramBytesAreCompleteAndStablePerProgram()
    {
        var first = Program();
        var second = Program();
        Assert.NotSame(first, second);
        Assert.Equal(Canonical(first), Canonical(second));
        Assert.NotEqual(Canonical(first), Canonical(Program("different-id")));
        var bytes = first.CanonicalState.ToArray();
        Assert.Equal(Expected(first), bytes);
        using var writer = new StateWriter();
        writer.Bytes(bytes);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(bytes)), writer.Finish());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(127)]
    [InlineData(128)]
    [InlineData(129)]
    public void UnicodeFormulaAndDoubleBitsMatchIndependentBytesAcrossWriterBoundaries(int padding)
    {
        var builder = new AttributeProgramBuilder();
        for (var i = 0; i < padding; i++) builder.AddSlot(i, true, false);
        var slot = builder.AddSlot(-0.0, true, false);
        builder.AddConstantModifier(slot, "\0Ω\ud800😀", ModifierOperation.ModAdd, true, 17,
            BitConverter.Int64BitsToDouble(unchecked((long)0xfff8000000001234)), 1);
        builder.AddFormulaModifier(slot, "formula", ModifierOperation.ModAdd, false, 0,
            [new(FormulaOp.Constant, BitConverter.Int64BitsToDouble(1), -1, false)], 1);
        var program = builder.Build().Program!;
        var expected = Expected(program);
        Assert.Equal(expected, program.CanonicalState.ToArray());
        using var writer = new StateWriter();
        writer.Int32(123);
        program.WriteState(writer);
        writer.Int64(-456);
        using var stream = new MemoryStream();
        using var binary = new BinaryWriter(stream);
        binary.Write(123); binary.Write(expected); binary.Write(-456L);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(stream.ToArray())), writer.Finish());
        Assert.Equal(Convert.ToHexString(SHA256.HashData([])), writer.Finish());
    }

    [Fact]
    public void HistoricalUnicodeProgramHashesKeepDirtyDynamicAndSnapshotIdentity()
    {
        var builder = new AttributeProgramBuilder();
        builder.AddSlot(-0.0, true, true);
        builder.AddSlot(2, true, false);
        builder.SetBounds(0, -1, 1);
        builder.AddConstantModifier(0, "\0Ω\ud800😀", ModifierOperation.ModAdd, true, 17, 1, 1);
        builder.AddSlotModifier(0, "slot", ModifierOperation.ModAdd, false, 0, 1, -1);
        builder.AddFormulaModifier(0, "formula", ModifierOperation.ModAdd, false, 0,
            [new(FormulaOp.Constant, BitConverter.Int64BitsToDouble(1), -1, false)], 1);
        var state = new AttributeState(builder.Build().Program!);
        Assert.Equal("7C83DAA79AEB7AC57508C43E50A329393861321EBDED5683ABE4BCB7DCA0016F", Hash(state));
        state.SetBase(0, 7);
        var handle = state.AddDynamic(0, "dynamic-Ω😀", ModifierOperation.ModAdd, false, 3, -0.0);
        state.SetGuard(0, true);
        var snapshot = state.Capture();
        var dirty = Hash(state);
        Assert.Equal("0987FD82FC87C91A3287D32FF4EAF337CEC7DB0167FBA87D79A79A3D35F9D126", dirty);
        state.Settle();
        Assert.Equal("7317275D0A8A7CB6D4CD80A97C9FCBD5557BF395DC6CC8380F3F03ABF4DFE8DC", Hash(state));
        state.SetDynamicValue(handle, 11);
        state.Settle();
        Assert.Equal("8673C80D4A16B12A5D818A5F7FCDFAD607DD8EF9BD08A17954D55760A9173186", Hash(state));
        state.RemoveDynamic(handle);
        state.Settle();
        Assert.Equal("0193606BD56239C6743F7275A28A07E4F90DBE9E17DE315BBA548E18CE2762BD", Hash(state));
        state.Restore(snapshot);
        Assert.Equal(dirty, Hash(state));
    }

    private static byte[] Canonical(AttributeProgram program) => program.CanonicalState.ToArray();

    private static byte[] Expected(AttributeProgram program)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(1); writer.Write(program.Slots.Length); writer.Write(program.GuardCount);
        foreach (var slot in program.Slots)
        {
            writer.Write(slot.BaseValue); writer.Write(slot.HasBase ? 1 : 0); writer.Write(slot.Stackable ? 1 : 0);
            writer.Write(slot.LowerBoundSlot); writer.Write(slot.UpperBoundSlot);
            writer.Write(slot.FirstModifier); writer.Write(slot.ModifierCount);
        }
        writer.Write(program.Modifiers.Length);
        for (var i = 0; i < program.Modifiers.Length; i++)
        {
            var modifier = program.Modifiers[i];
            writer.Write(program.ModifierIds[i].Length);
            foreach (var character in program.ModifierIds[i]) writer.Write((int)character);
            writer.Write((int)modifier.Operation); writer.Write(modifier.PenaltyEligible ? 1 : 0);
            writer.Write(modifier.PenaltyGroup); writer.Write(modifier.Order); writer.Write((int)modifier.SourceKind);
            writer.Write(modifier.Source); writer.Write(modifier.SourceLength); writer.Write(modifier.Constant);
            writer.Write(modifier.Guard);
        }
        writer.Write(program.FormulaNodes.Length);
        foreach (var formula in program.FormulaNodes)
        {
            writer.Write((int)formula.Op); writer.Write(formula.Constant); writer.Write(formula.Slot);
            writer.Write(formula.RequirePositive ? 1 : 0);
        }
        return stream.ToArray();
    }

    private static AttributeProgram Program(string modifierId = "a")
    {
        var builder = new AttributeProgramBuilder();
        builder.AddSlot(10, true, true);
        builder.AddSlot(2, true, true);
        builder.AddSlotModifier(0, modifierId, ModifierOperation.ModAdd, false, 0, 1, 1);
        return builder.Build().Program!;
    }

    private static string Hash(AttributeState state)
    {
        using var writer = new StateWriter();
        state.WriteState(writer);
        return writer.Finish();
    }
}
