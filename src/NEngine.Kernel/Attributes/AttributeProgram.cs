using NEngine.Kernel.Diagnostics;

namespace NEngine.Kernel.Attributes;

/// <summary>
/// An immutable, compiled attribute program for one entity kind/fit (§5.4). Built once at admission by
/// <see cref="AttributeProgramBuilder"/>, shared by every <see cref="AttributeState"/> instance, never copied.
/// Arithmetic is checked against frozen Dogma fixtures; full product coverage is tracked separately.
/// </summary>
public sealed partial class AttributeProgram
{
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
}
