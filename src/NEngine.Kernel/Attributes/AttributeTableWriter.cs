using NEngine.Kernel.Collections;
using NEngine.Kernel.Diagnostics;
using NEngine.Kernel.Runtime;

namespace NEngine.Kernel.Attributes;

public interface IAttributeView
{
    double Get(EntityId entity, int slot);
    AttributeFault FaultOf(EntityId entity, int slot);
    bool GetGuard(EntityId entity, int guard);
    double DynamicMagnitude(EntityId entity, DynamicModifierHandle handle);
}

/// <summary>Registered, owned mutable attribute state. World snapshots and hashes include it automatically.</summary>
public sealed class AttributeTableWriter
{
    private readonly AttributeState?[] rows;
    private readonly EntityRegistry entities;
    private readonly MinHeap pending;
    private readonly bool[] queued;

    internal AttributeTableWriter(int capacity, EntityRegistry entities)
    {
        rows = new AttributeState?[capacity];
        this.entities = entities;
        pending = new MinHeap(capacity);
        queued = new bool[capacity];
        View = new Reader(this);
        State = new Storage(this);
    }

    internal IAttributeView View { get; }
    internal ITableState State { get; }

    public void Attach(EntityId entity, AttributeProgram program)
    {
        Invariant.Check(entities.IsAlive(entity) && rows[entity.Index] is null, "attach once to a live entity");
        rows[entity.Index] = new AttributeState(program);
    }

    public double Get(EntityId entity, int slot) => Row(entity).Get(slot);
    public double DynamicMagnitude(EntityId entity, DynamicModifierHandle handle) =>
        Row(entity).DynamicMagnitude(handle);
    public AttributeFault FaultOf(EntityId entity, int slot) => Row(entity).FaultOf(slot);
    public void SetBase(EntityId entity, int slot, double value) { Row(entity).SetBase(slot, value); Touch(entity); }
    public void SetGuard(EntityId entity, int guard, bool value) { Row(entity).SetGuard(guard, value); Touch(entity); }

    public DynamicModifierHandle AddDynamic(EntityId entity, int slot, string id, ModifierOperation operation,
        bool penaltyEligible, int penaltyGroup, double value)
    {
        var handle = Row(entity).AddDynamic(slot, id, operation, penaltyEligible, penaltyGroup, value);
        Touch(entity);
        return handle;
    }

    public bool IsDynamicAlive(EntityId entity, DynamicModifierHandle handle) => Row(entity).IsDynamicAlive(handle);
    public void SetDynamicValue(EntityId entity, DynamicModifierHandle handle, double value)
    {
        Row(entity).SetDynamicValue(handle, value);
        Touch(entity);
    }

    public void RemoveDynamic(EntityId entity, DynamicModifierHandle handle)
    {
        Row(entity).RemoveDynamic(handle);
        Touch(entity);
    }

    private AttributeState Row(EntityId entity)
    {
        Invariant.Check(entities.IsAlive(entity) && rows[entity.Index] is not null, "entity has admitted attributes");
        return rows[entity.Index]!;
    }

    private void Touch(EntityId entity)
    {
        if (queued[entity.Index] || !rows[entity.Index]!.HasPendingChanges) return;
        queued[entity.Index] = true;
        pending.Push(entity.Index);
    }

    private sealed class Reader(AttributeTableWriter table) : IAttributeView
    {
        public double Get(EntityId entity, int slot) => table.Get(entity, slot);
        public AttributeFault FaultOf(EntityId entity, int slot) => table.FaultOf(entity, slot);
        public bool GetGuard(EntityId entity, int guard) => table.Row(entity).GetGuard(guard);
        public double DynamicMagnitude(EntityId entity, DynamicModifierHandle handle) =>
            table.DynamicMagnitude(entity, handle);
    }

    private sealed class Storage(AttributeTableWriter table) : ITableState
    {
        public int Capacity => table.rows.Length;
        public void Settle()
        {
            while (table.pending.Count > 0)
            {
                var index = table.pending.Pop();
                table.queued[index] = false;
                table.rows[index]?.Settle();
            }
        }

        public void Clear(int index) => table.rows[index] = null;

        public object Capture()
        {
            var snapshots = new AttributeState.Snapshot?[table.rows.Length];
            for (var i = 0; i < snapshots.Length; i++) snapshots[i] = table.rows[i]?.Capture();
            return snapshots;
        }

        public void Restore(object state)
        {
            var snapshots = (AttributeState.Snapshot?[])state;
            while (table.pending.Count > 0) table.pending.Pop();
            Array.Clear(table.queued);
            for (var i = 0; i < snapshots.Length; i++)
            {
                var snapshot = snapshots[i];
                if (snapshot is null) { table.rows[i] = null; continue; }
                var row = table.rows[i];
                if (row is null || !ReferenceEquals(row.Program, snapshot.Program))
                    table.rows[i] = row = new AttributeState(snapshot.Program);
                row.Restore(snapshot);
                if (!row.HasPendingChanges) continue;
                table.queued[i] = true;
                table.pending.Push(i);
            }
        }

        public void WriteState(StateWriter writer)
        {
            writer.Int32(table.rows.Length);
            for (var i = 0; i < table.rows.Length; i++)
            {
                writer.Int32(table.rows[i] is null ? 0 : 1);
                table.rows[i]?.WriteState(writer);
            }
        }
    }
}
