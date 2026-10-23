using System.Buffers.Binary;
using NEngine.Kernel.Diagnostics;

namespace NEngine.Kernel.Attributes;

/// <summary>
/// An immutable, compiled attribute program for one entity kind/fit (§5.4). Built once at admission by
/// <see cref="AttributeProgramBuilder"/>, shared by every <see cref="AttributeState"/> instance, never copied.
/// Arithmetic is checked against frozen Dogma fixtures; full product coverage is tracked separately.
/// </summary>
public sealed partial class AttributeProgram
{
    private readonly Lazy<byte[]> canonicalState;
    internal AttributeProgram(
        SlotDefinition[] slots,
        CompiledModifier[] modifiers,
        string[] modifierIds,
        FormulaNode[] formulaNodes,
        int[] topologicalOrder,
        int[] dependentOffsets,
        int[] dependents,
        int[] guardOffsets,
        int[] guardTargets,
        int[][] slotIdsSorted,
        int guardCount,
        int maxDepth,
        int maxModifiersPerSlot)
    {
        Slots = slots;
        Modifiers = modifiers;
        ModifierIds = modifierIds;
        FormulaNodes = formulaNodes;
        TopologicalOrder = topologicalOrder;
        DependentOffsets = dependentOffsets;
        Dependents = dependents;
        GuardOffsets = guardOffsets;
        GuardTargets = guardTargets;
        SlotIdsSorted = slotIdsSorted;
        GuardCount = guardCount;
        MaxDepth = maxDepth;
        MaxModifiersPerSlot = maxModifiersPerSlot;
        TopologicalPosition = new int[slots.Length];
        for (var i = 0; i < topologicalOrder.Length; i++) TopologicalPosition[topologicalOrder[i]] = i;
        // Most fitting-only programs are never hashed. Pay for the full encoding on first use only;
        // all states/snapshots sharing this exact program then share its one immutable byte array.
        canonicalState = new Lazy<byte[]>(EncodeCanonicalState);
    }

    public int SlotCount => Slots.Length;

    /// <summary>Number of guard bits this program reads (charge/mode/online/heat variants).</summary>
    public int GuardCount { get; }

    /// <summary>Longest dependency chain in slots (old engine faults DOGMA_CYCLE beyond 128 nested
    /// evaluations).</summary>
    public int MaxDepth { get; }

    internal int MaxModifiersPerSlot { get; }

    internal SlotDefinition[] Slots { get; }

    internal CompiledModifier[] Modifiers { get; }

    /// <summary>Old-engine modifier ids, parallel to <see cref="Modifiers"/>. Admission/explain only.</summary>
    internal string[] ModifierIds { get; }

    internal FormulaNode[] FormulaNodes { get; }

    internal int[] TopologicalOrder { get; }

    internal int[] TopologicalPosition { get; }

    internal int[] DependentOffsets { get; }

    internal int[] Dependents { get; }

    internal int[] GuardOffsets { get; }

    internal int[] GuardTargets { get; }

    /// <summary>Per slot: indices into <see cref="ModifierIds"/> sorted by ordinal id (for dynamic merge
    /// keys).</summary>
    internal int[][] SlotIdsSorted { get; }

    public SlotDefinition Slot(int slot) => Slots[slot];

    /// <summary>
    /// Order key for a dynamic modifier id on <paramref name="slot"/>: the number of static modifier ids on that
    /// slot that sort ordinally before <paramref name="id"/>. Admission-time cost only (string compares).
    /// </summary>
    internal int StaticRankBefore(int slot, string id)
    {
        var sorted = SlotIdsSorted[slot];
        int lo = 0, hi = sorted.Length;
        while (lo < hi)
        {
            var mid = (lo + hi) >>> 1;
            var c = string.CompareOrdinal(ModifierIds[sorted[mid]], id);
            Invariant.Check(c != 0, "dynamic modifier id duplicates a static modifier id");
            if (c < 0) lo = mid + 1;
            else hi = mid;
        }
        return lo;
    }

    internal ReadOnlySpan<byte> CanonicalState => canonicalState.Value;

    private byte[] EncodeCanonicalState()
    {
        var length = 12 + Slots.Length * 32 + 4 + FormulaNodes.Length * 20 + 4;
        for (var i = 0; i < ModifierIds.Length; i++)
            length += 48 + 4 * ModifierIds[i].Length;
        var bytes = new byte[length];
        var offset = 0;
        void Int32(int value) { BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(offset, 4), value); offset += 4; }
        void Int64(long value) { BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(offset, 8), value); offset += 8; }
        void Double(double value) => Int64(BitConverter.DoubleToInt64Bits(value));
        void Text(string value)
        {
            Int32(value.Length);
            for (var i = 0; i < value.Length; i++) Int32(value[i]);
        }
        Int32(1); Int32(Slots.Length); Int32(GuardCount);
        for (var i = 0; i < Slots.Length; i++)
        {
            var slot = Slots[i];
            Double(slot.BaseValue); Int32(slot.HasBase ? 1 : 0); Int32(slot.Stackable ? 1 : 0);
            Int32(slot.LowerBoundSlot); Int32(slot.UpperBoundSlot);
            Int32(slot.FirstModifier); Int32(slot.ModifierCount);
        }
        Int32(Modifiers.Length);
        for (var i = 0; i < Modifiers.Length; i++)
        {
            var modifier = Modifiers[i];
            Text(ModifierIds[i]); Int32((int)modifier.Operation); Int32(modifier.PenaltyEligible ? 1 : 0);
            Int32(modifier.PenaltyGroup); Int64(modifier.Order); Int32((int)modifier.SourceKind);
            Int32(modifier.Source); Int32(modifier.SourceLength); Double(modifier.Constant); Int32(modifier.Guard);
        }
        Int32(FormulaNodes.Length);
        for (var i = 0; i < FormulaNodes.Length; i++)
        {
            var formula = FormulaNodes[i];
            Int32((int)formula.Op); Double(formula.Constant); Int32(formula.Slot);
            Int32(formula.RequirePositive ? 1 : 0);
        }
        Invariant.Check(offset == bytes.Length, "attribute program canonical encoding length");
        return bytes;
    }
}
