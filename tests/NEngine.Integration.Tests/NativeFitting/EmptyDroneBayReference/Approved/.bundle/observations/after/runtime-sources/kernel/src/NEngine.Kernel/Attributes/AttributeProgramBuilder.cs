using NEngine.Kernel.Collections;

namespace NEngine.Kernel.Attributes;

/// <summary>Result of <see cref="AttributeProgramBuilder.Build"/>. Errors are admission rejections, not
/// exceptions.</summary>
public readonly record struct AttributeBuildResult(AttributeProgram? Program, AttributeBuildError Error, int Slot);

public enum AttributeBuildError : byte
{
    None = 0,

    /// <summary>A dependency cycle (old engine: DOGMA_CYCLE on evaluation). <see cref="AttributeBuildResult.Slot"/>
    /// is the lowest slot index that could not be ordered.</summary>
    Cycle,
}

/// <summary>
/// Admission-time builder for <see cref="AttributeProgram"/>. Modifier ids are the old engine's ids; they only
/// determine order (ordinal), exactly as the old evaluator's <c>OrderBy(Operation).ThenBy(Id, Ordinal)</c>.
/// </summary>
public sealed class AttributeProgramBuilder
{
    private readonly List<SlotDefinition> slots = [];
    private readonly List<PendingModifier> modifiers = [];
    private readonly List<FormulaNode> formulaNodes = [];

    private readonly record struct PendingModifier(
        int Target, string Id, ModifierOperation Operation, bool PenaltyEligible, int PenaltyGroup,
        ModifierSourceKind Kind, int Source, int SourceLength, double Constant, int Guard);

    public int SlotCount => slots.Count;

    /// <summary>Adds a slot. <paramref name="hasBase"/> false means: no item value and no declared default
    /// (evaluating it faults <see cref="AttributeFault.DefaultMissing"/>).</summary>
    public int AddSlot(double baseValue, bool hasBase, bool stackable)
    {
        slots.Add(new SlotDefinition(baseValue, hasBase, stackable, -1, -1, 0, 0));
        return slots.Count - 1;
    }

    /// <summary>Attribute bounds (definition MinAttributeId / MaxAttributeId on the same item); -1 for none.</summary>
    public void SetBounds(int slot, int lowerBoundSlot, int upperBoundSlot) =>
        slots[slot] = slots[slot] with { LowerBoundSlot = lowerBoundSlot, UpperBoundSlot = upperBoundSlot };

    public void AddSlotModifier(int target, string id, ModifierOperation operation, bool penaltyEligible,
        int penaltyGroup, int sourceSlot, int guard = 0) =>
        modifiers.Add(new(target, id, operation, penaltyEligible, penaltyGroup, ModifierSourceKind.Slot,
            sourceSlot, 0, 0, guard));

    public void AddConstantModifier(int target, string id, ModifierOperation operation, bool penaltyEligible,
        int penaltyGroup, double constant, int guard = 0) =>
        modifiers.Add(new(target, id, operation, penaltyEligible, penaltyGroup, ModifierSourceKind.Constant,
            0, 0, constant, guard));

    /// <summary>Formula source in postfix order (children before parent, left before right).</summary>
    public void AddFormulaModifier(int target, string id, ModifierOperation operation, bool penaltyEligible,
        int penaltyGroup, IReadOnlyList<FormulaNode> postfix, int guard = 0)
    {
        var start = formulaNodes.Count;
        for (var i = 0; i < postfix.Count; i++) formulaNodes.Add(postfix[i]);
        modifiers.Add(new(target, id, operation, penaltyEligible, penaltyGroup, ModifierSourceKind.Formula,
            start, postfix.Count, 0, guard));
    }

    public AttributeBuildResult Build()
    {
        var slotCount = slots.Count;
        var order = new int[modifiers.Count];
        for (var i = 0; i < order.Length; i++) order[i] = i;
        Array.Sort(order, (a, b) =>
        {
            var ma = modifiers[a];
            var mb = modifiers[b];
            if (ma.Target != mb.Target) return ma.Target.CompareTo(mb.Target);
            if (ma.Operation != mb.Operation) return ((int)ma.Operation).CompareTo((int)mb.Operation);
            return string.CompareOrdinal(ma.Id, mb.Id);
        });

        var compiled = new CompiledModifier[order.Length];
        var ids = new string[order.Length];
        var slotArray = new SlotDefinition[slotCount];
        slots.CopyTo(slotArray);
        var slotIdsSorted = new int[slotCount][];
        var maxPerSlot = 0;
        for (var i = 0; i < order.Length;)
        {
            var target = modifiers[order[i]].Target;
            var end = i;
            while (end < order.Length && modifiers[order[end]].Target == target) end++;
            AssignSlot(order, i, end, compiled, ids, slotIdsSorted);
            slotArray[target] = slotArray[target] with { FirstModifier = i, ModifierCount = end - i };
            maxPerSlot = Math.Max(maxPerSlot, end - i);
            i = end;
        }
        for (var s = 0; s < slotCount; s++) slotIdsSorted[s] ??= [];

        var (depOffsets, deps) = BuildDependents(slotArray, compiled);
        var topo = new int[slotCount];
        var depth = new int[slotCount];
        var orderedCount = TopologicalSort(slotArray, depOffsets, deps, topo, out var cycleSlot);
        if (orderedCount != slotCount) return new AttributeBuildResult(null, AttributeBuildError.Cycle, cycleSlot);

        var maxDepth = ComputeDepth(topo, depOffsets, deps, depth);
        var (guardCount, guardOffsets, guardTargets) = BuildGuards(compiled, slotArray);
        var program = new AttributeProgram(slotArray, compiled, ids, Copy(formulaNodes), topo,
            depOffsets, deps, guardOffsets, guardTargets, slotIdsSorted, guardCount, maxDepth, maxPerSlot);
        return new AttributeBuildResult(program, AttributeBuildError.None, -1);
    }

    private void AssignSlot(int[] order, int start, int end, CompiledModifier[] compiled, string[] ids,
        int[][] slotIdsSorted)
    {
        // Rank of each id among this slot's ids (ordinal) gives the order key used for penalty tie-breaks and
        // for interleaving dynamic modifiers, exactly matching ThenBy(Id, StringComparer.Ordinal).
        var count = end - start;
        var byId = new int[count];
        for (var k = 0; k < count; k++) byId[k] = start + k;
        Array.Sort(byId, (a, b) => string.CompareOrdinal(modifiers[order[a]].Id, modifiers[order[b]].Id));
        var rank = new int[count];
        for (var r = 0; r < count; r++) rank[byId[r] - start] = r;
        for (var k = 0; k < count; k++)
        {
            var m = modifiers[order[start + k]];
            compiled[start + k] = new CompiledModifier(m.Operation, m.PenaltyEligible, m.PenaltyGroup,
                StaticOrder(rank[k]), m.Kind, m.Source, m.SourceLength, m.Constant, m.Guard);
            ids[start + k] = m.Id;
        }
        slotIdsSorted[modifiers[order[start]].Target] = byId;
    }

    internal static long StaticOrder(int rank) => (2L * rank + 1) << 24;

    private (int[] Offsets, int[] Dependents) BuildDependents(SlotDefinition[] slotArray, CompiledModifier[] compiled)
    {
        var edges = new List<(int From, int To)>();
        for (var s = 0; s < slotArray.Length; s++)
        {
            var def = slotArray[s];
            for (var k = def.FirstModifier; k < def.FirstModifier + def.ModifierCount; k++)
            {
                var m = compiled[k];
                if (m.SourceKind == ModifierSourceKind.Slot) edges.Add((m.Source, s));
                else if (m.SourceKind == ModifierSourceKind.Formula)
                    for (var n = m.Source; n < m.Source + m.SourceLength; n++)
                        if (formulaNodes[n].Op == FormulaOp.Slot) edges.Add((formulaNodes[n].Slot, s));
            }
            if (def.LowerBoundSlot >= 0) edges.Add((def.LowerBoundSlot, s));
            if (def.UpperBoundSlot >= 0) edges.Add((def.UpperBoundSlot, s));
        }
        edges.Sort();
        var offsets = new int[slotArray.Length + 1];
        var unique = new List<int>(edges.Count);
        for (var i = 0; i < edges.Count; i++)
        {
            if (i > 0 && edges[i] == edges[i - 1]) continue;
            offsets[edges[i].From + 1]++;
            unique.Add(edges[i].To);
        }
        for (var s = 0; s < slotArray.Length; s++) offsets[s + 1] += offsets[s];
        return (offsets, Copy(unique));
    }

    private static int TopologicalSort(SlotDefinition[] slotArray, int[] offsets, int[] deps, int[] topo,
        out int cycleSlot)
    {
        var indegree = new int[slotArray.Length];
        for (var i = 0; i < deps.Length; i++) indegree[deps[i]]++;
        var ready = new MinHeap(slotArray.Length);
        for (var s = 0; s < slotArray.Length; s++) if (indegree[s] == 0) ready.Push(s);
        var count = 0;
        while (ready.Count > 0)
        {
            var s = ready.Pop();
            topo[count++] = s;
            for (var e = offsets[s]; e < offsets[s + 1]; e++) if (--indegree[deps[e]] == 0) ready.Push(deps[e]);
        }
        cycleSlot = -1;
        if (count != slotArray.Length)
            for (var s = 0; s < slotArray.Length && cycleSlot < 0; s++) if (indegree[s] > 0) cycleSlot = s;
        return count;
    }

    private static int ComputeDepth(int[] topo, int[] offsets, int[] deps, int[] depth)
    {
        var max = 0;
        for (var i = 0; i < topo.Length; i++)
        {
            var s = topo[i];
            depth[s] = Math.Max(depth[s], 1);
            max = Math.Max(max, depth[s]);
            for (var e = offsets[s]; e < offsets[s + 1]; e++) depth[deps[e]] = Math.Max(depth[deps[e]], depth[s] + 1);
        }
        return max;
    }

    private static (int Count, int[] Offsets, int[] Targets) BuildGuards(CompiledModifier[] compiled,
        SlotDefinition[] slotArray)
    {
        var pairs = new List<(int Guard, int Slot)>();
        var guardCount = 0;
        for (var s = 0; s < slotArray.Length; s++)
            for (var k = slotArray[s].FirstModifier; k < slotArray[s].FirstModifier + slotArray[s].ModifierCount; k++)
            {
                var g = compiled[k].Guard;
                if (g == 0) continue;
                var bit = g > 0 ? g - 1 : -g - 1;
                guardCount = Math.Max(guardCount, bit + 1);
                pairs.Add((bit, s));
            }
        pairs.Sort();
        var offsets = new int[guardCount + 1];
        var targets = new List<int>(pairs.Count);
        for (var i = 0; i < pairs.Count; i++)
        {
            if (i > 0 && pairs[i] == pairs[i - 1]) continue;
            offsets[pairs[i].Guard + 1]++;
            targets.Add(pairs[i].Slot);
        }
        for (var g = 0; g < guardCount; g++) offsets[g + 1] += offsets[g];
        return (guardCount, offsets, Copy(targets));
    }

    private static T[] Copy<T>(List<T> list)
    {
        var array = new T[list.Count];
        list.CopyTo(array);
        return array;
    }
}
