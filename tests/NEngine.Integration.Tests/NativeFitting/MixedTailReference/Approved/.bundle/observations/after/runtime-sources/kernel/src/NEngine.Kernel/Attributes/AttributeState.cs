using NEngine.Kernel.Collections;
using NEngine.Kernel.Diagnostics;

namespace NEngine.Kernel.Attributes;

/// <summary>Handle to a dynamic modifier attached to an <see cref="AttributeState"/>.</summary>
public readonly record struct DynamicModifierHandle(int Index, long Generation);

/// <summary>
/// Mutable attribute values of one entity (§5.4). Owns values, faults, guard bits and dynamic modifiers; the
/// program is shared and immutable. Not thread-safe: one entity is settled by one thread at a time.
/// </summary>
public sealed partial class AttributeState
{
    private readonly AttributeProgram program;
    private readonly double[] baseValues;
    private readonly double[] values;
    private readonly AttributeFault[] faults;
    private readonly bool[] dirty;
    private readonly ulong[] guards;
    private readonly MinHeap pending;
    private readonly List<int>?[] dynamicBySlot;
    private readonly List<DynamicEntry> dynamicPool = [];
    private readonly Stack<int> dynamicFree = new();

    internal struct DynamicEntry
    {
        public int Slot;
        public string Id;
        public ModifierOperation Operation;
        public bool PenaltyEligible;
        public int PenaltyGroup;
        public long Order;
        public double Value;
        public bool Alive;
        public long Generation;
    }

    private readonly AttributeReplayRecorder? replay;

    public AttributeState(AttributeProgram program) : this(program, null) { }

    private AttributeState(AttributeProgram program, AttributeReplayRecorder? replay)
        : this(program, replay, false) { }

    private AttributeState(AttributeProgram program, AttributeReplayRecorder? replay, bool deferredInitial)
    {
        this.replay = replay;
        this.program = program;
        var n = program.SlotCount;
        baseValues = new double[n];
        for (var s = 0; s < n; s++) baseValues[s] = program.Slots[s].BaseValue;
        values = new double[n];
        faults = new AttributeFault[n];
        dirty = new bool[n];
        guards = new ulong[(program.GuardCount + 63) / 64];
        pending = new MinHeap(n);
        dynamicBySlot = new List<int>?[n];
        scratch = new Scratch(program.MaxModifiersPerSlot);
        if (deferredInitial)
        {
            initialized = new bool[n];
            return;
        }
        var order = program.TopologicalOrder;
        for (var i = 0; i < order.Length; i++) Recompute(order[i]);
    }

    public AttributeProgram Program => program;

    internal static AttributeEvaluationReplay ReplayInitial(AttributeProgram program)
    {
        var recorder = new AttributeReplayRecorder(program);
        return recorder.Finish(new AttributeState(program, recorder));
    }

    /// <summary>Number of slot recomputations since construction (deterministic; used by counter gates).</summary>
    public long RecomputeCount { get; private set; }

    /// <summary>Settled value. Reading a faulted slot aborts the run (rule data fault).</summary>
    public double Get(int slot)
    {
        Invariant.Check(!dirty[slot], "attribute read before settle");
        if (faults[slot] != AttributeFault.None) throw new AttributeFaultException(slot, faults[slot]);
        return values[slot];
    }

    public AttributeFault FaultOf(int slot) => faults[slot];

    public bool HasPendingChanges => pending.Count > 0;

    public bool GetGuard(int guard) => (guards[guard >> 6] & (1UL << (guard & 63))) != 0;

    public void SetGuard(int guard, bool on)
    {
        if (GetGuard(guard) == on) return;
        if (on) guards[guard >> 6] |= 1UL << (guard & 63);
        else guards[guard >> 6] &= ~(1UL << (guard & 63));
        for (var i = program.GuardOffsets[guard]; i < program.GuardOffsets[guard + 1]; i++)
            MarkDirty(program.GuardTargets[i]);
    }

    /// <summary>Replaces a slot's base value (runtime-sampled item attributes). Non-finite values fault on
    /// settle.</summary>
    public void SetBase(int slot, double value)
    {
        if (BitConverter.DoubleToInt64Bits(baseValues[slot]) == BitConverter.DoubleToInt64Bits(value)) return;
        baseValues[slot] = value;
        MarkDirty(slot);
    }

    /// <summary>
    /// Attaches a dynamic modifier with a constant source value (old engine: an external runtime item whose only
    /// attribute is the value). <paramref name="id"/> is the old-engine modifier id and fixes the ordinal order
    /// against static modifiers; it must not duplicate any modifier id on the slot.
    /// </summary>
    public DynamicModifierHandle AddDynamic(int slot, string id, ModifierOperation operation, bool penaltyEligible,
        int penaltyGroup, double value)
    {
        int index;
        var entry = new DynamicEntry
        {
            Slot = slot, Id = id, Operation = operation, PenaltyEligible = penaltyEligible,
            PenaltyGroup = penaltyGroup, Value = value, Alive = true, Generation = 1,
        };
        if (dynamicFree.Count > 0)
        {
            index = dynamicFree.Pop();
            entry.Generation = checked(dynamicPool[index].Generation + 1);
            dynamicPool[index] = entry;
        }
        else
        {
            index = dynamicPool.Count;
            dynamicPool.Add(entry);
        }
        var list = dynamicBySlot[slot] ??= [];
        list.Add(index);
        Rekey(slot, list);
        MarkDirty(slot);
        return new DynamicModifierHandle(index, entry.Generation);
    }

    public bool IsDynamicAlive(DynamicModifierHandle handle) => handle.Index >= 0 && handle.Index < dynamicPool.Count
        && dynamicPool[handle.Index].Alive && dynamicPool[handle.Index].Generation == handle.Generation;

    public void SetDynamicValue(DynamicModifierHandle handle, double value)
    {
        var entry = dynamicPool[handle.Index];
        Invariant.Check(IsDynamicAlive(handle), "dynamic modifier handle expired");
        if (BitConverter.DoubleToInt64Bits(entry.Value) == BitConverter.DoubleToInt64Bits(value)) return;
        entry.Value = value;
        dynamicPool[handle.Index] = entry;
        MarkDirty(entry.Slot);
    }

    public void RemoveDynamic(DynamicModifierHandle handle)
    {
        var entry = dynamicPool[handle.Index];
        Invariant.Check(IsDynamicAlive(handle), "dynamic modifier handle expired");
        var list = dynamicBySlot[entry.Slot]!;
        list.Remove(handle.Index);
        entry.Alive = false;
        entry.Id = string.Empty;
        dynamicPool[handle.Index] = entry;
        dynamicFree.Push(handle.Index);
        MarkDirty(entry.Slot);
    }

    /// <summary>Recomputes every dirty slot in topological order; propagates only real (bitwise) changes.</summary>
    public void Settle()
    {
        var order = program.TopologicalOrder;
        while (pending.Count > 0)
        {
            var slot = order[pending.Pop()];
            dirty[slot] = false;
            if (!Recompute(slot)) continue;
            for (var i = program.DependentOffsets[slot]; i < program.DependentOffsets[slot + 1]; i++)
                MarkDirty(program.Dependents[i]);
        }
    }

    private void MarkDirty(int slot)
    {
        if (dirty[slot]) return;
        dirty[slot] = true;
        pending.Push(program.TopologicalPosition[slot]);
    }

    /// <summary>Returns true if the value bits or the fault changed.</summary>
    private bool Recompute(int slot)
    {
        RecomputeCount++;
        replay?.Start(slot, baseValues[slot], program.Slots[slot].HasBase);
        var fault = Evaluate(slot, out var value);
        replay?.End(value, fault);
        if (fault != AttributeFault.None) value = double.NaN;
        var changed = fault != faults[slot]
                      || BitConverter.DoubleToInt64Bits(value) != BitConverter.DoubleToInt64Bits(values[slot]);
        faults[slot] = fault;
        values[slot] = value;
        return changed;
    }

    /// <summary>Re-derives order keys for the slot's dynamic modifiers and keeps them sorted by (op, order).</summary>
    private void Rekey(int slot, List<int> list)
    {
        // Sort by ordinal id first; dynamics that fall between the same two static ids get consecutive keys.
        list.Sort((a, b) => string.CompareOrdinal(dynamicPool[a].Id, dynamicPool[b].Id));
        var previousRank = -1;
        var sequence = 0;
        for (var i = 0; i < list.Count; i++)
        {
            var entry = dynamicPool[list[i]];
            var rank = program.StaticRankBefore(slot, entry.Id);
            sequence = rank == previousRank ? sequence + 1 : 0;
            previousRank = rank;
            entry.Order = ((2L * rank) << 24) | (uint)sequence;
            dynamicPool[list[i]] = entry;
        }
        list.Sort((a, b) =>
        {
            var ea = dynamicPool[a];
            var eb = dynamicPool[b];
            return ea.Operation != eb.Operation
                ? ((int)ea.Operation).CompareTo((int)eb.Operation)
                : ea.Order.CompareTo(eb.Order);
        });
    }
}
