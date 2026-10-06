using NEngine.Kernel.Runtime;

namespace NEngine.Kernel.Attributes;

public sealed partial class AttributeState
{
    /// <summary>Owned mutable state copy; scratch buffers and allocation capacity are not semantic.</summary>
    public sealed class Snapshot
    {
        internal readonly AttributeProgram Program;
        internal readonly double[] BaseValues;
        internal readonly double[] Values;
        internal readonly AttributeFault[] Faults;
        internal readonly bool[] Dirty;
        internal readonly ulong[] Guards;
        internal readonly DynamicEntry[] Dynamics;
        internal readonly int[] Free;
        internal readonly long Recomputations;

        internal Snapshot(AttributeState state)
        {
            Program = state.program;
            BaseValues = (double[])state.baseValues.Clone();
            Values = (double[])state.values.Clone();
            Faults = (AttributeFault[])state.faults.Clone();
            Dirty = (bool[])state.dirty.Clone();
            Guards = (ulong[])state.guards.Clone();
            Dynamics = new DynamicEntry[state.dynamicPool.Count];
            state.dynamicPool.CopyTo(Dynamics);
            Free = new int[state.dynamicFree.Count];
            state.dynamicFree.CopyTo(Free, 0);
            Recomputations = state.RecomputeCount;
        }
    }

    public Snapshot Capture() => new(this);

    public void Restore(Snapshot snapshot)
    {
        if (!ReferenceEquals(program, snapshot.Program)) throw new KernelFaultException(KernelFault.SnapshotMismatch);
        Array.Copy(snapshot.BaseValues, baseValues, baseValues.Length);
        Array.Copy(snapshot.Values, values, values.Length);
        Array.Copy(snapshot.Faults, faults, faults.Length);
        Array.Copy(snapshot.Dirty, dirty, dirty.Length);
        Array.Copy(snapshot.Guards, guards, guards.Length);
        while (pending.Count > 0) pending.Pop();
        for (var i = 0; i < dirty.Length; i++)
        {
            if (dirty[i]) pending.Push(program.TopologicalPosition[i]);
            dynamicBySlot[i]?.Clear();
        }
        dynamicPool.Clear();
        dynamicPool.AddRange(snapshot.Dynamics);
        for (var i = 0; i < dynamicPool.Count; i++)
        {
            var entry = dynamicPool[i];
            if (entry.Alive) (dynamicBySlot[entry.Slot] ??= []).Add(i);
        }
        for (var i = 0; i < dynamicBySlot.Length; i++)
            if (dynamicBySlot[i] is { Count: > 0 } list)
                list.Sort((a, b) => dynamicPool[a].Operation != dynamicPool[b].Operation
                    ? dynamicPool[a].Operation.CompareTo(dynamicPool[b].Operation)
                    : dynamicPool[a].Order.CompareTo(dynamicPool[b].Order));
        dynamicFree.Clear();
        for (var i = snapshot.Free.Length - 1; i >= 0; i--) dynamicFree.Push(snapshot.Free[i]);
        RecomputeCount = snapshot.Recomputations;
    }

    public void WriteState(StateWriter writer)
    {
        program.WriteState(writer);
        for (var i = 0; i < values.Length; i++)
        {
            writer.Double(baseValues[i]);
            writer.Double(values[i]);
            writer.Int32((int)faults[i]);
            writer.Int32(dirty[i] ? 1 : 0);
        }
        writer.Int32(guards.Length);
        for (var i = 0; i < guards.Length; i++) writer.Int64(unchecked((long)guards[i]));
        writer.Int32(dynamicPool.Count);
        for (var i = 0; i < dynamicPool.Count; i++)
        {
            var entry = dynamicPool[i];
            writer.Int64(entry.Generation);
            writer.Int32(entry.Alive ? 1 : 0);
            if (!entry.Alive) continue;
            writer.Int32(entry.Slot);
            writer.Text(entry.Id);
            writer.Int32((int)entry.Operation);
            writer.Int32(entry.PenaltyEligible ? 1 : 0);
            writer.Int32(entry.PenaltyGroup);
            writer.Int64(entry.Order);
            writer.Double(entry.Value);
        }
        writer.Int32(dynamicFree.Count);
        foreach (var index in dynamicFree) writer.Int32(index);
    }
}
