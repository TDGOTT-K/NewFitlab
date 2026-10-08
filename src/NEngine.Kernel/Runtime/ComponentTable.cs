using System;
using NEngine.Kernel.Diagnostics;

namespace NEngine.Kernel.Runtime;

/// <summary>Cross-module read capability. Values are copied by value, never exposed as writable refs.</summary>
public interface ITableView<T> where T : unmanaged
{
    T Read(EntityId entity);
}

internal interface ITableState
{
    int Capacity { get; }
    void Settle() { }
    object Capture();
    void Restore(object state);
    void WriteState(StateWriter writer);
    void Clear(int index);
}

/// <summary>Only the declaring module receives this writer; other modules receive a distinct view object.</summary>
public sealed class TableWriter<T> where T : unmanaged
{
    private readonly T[] rows;
    private readonly IRowCodec<T> codec;
    private readonly EntityRegistry entities;
    internal TableWriter(int capacity, IRowCodec<T> codec, EntityRegistry entities)
    {
        rows = new T[capacity];
        this.codec = codec;
        this.entities = entities;
        View = new Reader(this);
        State = new Storage(this);
    }

    /// <summary>Stable, distinct read capability for this exact table, independent of registration order.</summary>
    public ITableView<T> View { get; }
    internal ITableState State { get; }
    public T Read(EntityId entity)
    {
        Invariant.Check(entities.IsAlive(entity), "table read requires a live admitted entity");
        return rows[entity.Index];
    }
    public void Write(EntityId entity, in T value)
    {
        Invariant.Check(entities.IsAlive(entity), "table write requires a live admitted entity");
        rows[entity.Index] = value;
    }

    private sealed class Reader(TableWriter<T> table) : ITableView<T>
    {
        public T Read(EntityId entity) => table.Read(entity);
    }

    private sealed class Storage(TableWriter<T> table) : ITableState
    {
        public int Capacity => table.rows.Length;
        public object Capture() => table.rows.Clone();
        public void Clear(int index) => table.rows[index] = default;
        public void Restore(object state) => Array.Copy((T[])state, table.rows, table.rows.Length);
        public void WriteState(StateWriter writer)
        {
            writer.Int32(table.rows.Length);
            for (var i = 0; i < table.rows.Length; i++) table.codec.Write(writer, table.rows[i]);
        }
    }
}
