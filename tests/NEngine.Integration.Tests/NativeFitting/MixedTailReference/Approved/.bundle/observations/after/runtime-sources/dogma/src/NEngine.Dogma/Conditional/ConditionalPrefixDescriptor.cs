using System;
using System.Collections.Generic;
using NEngine.Kernel.Attributes;

namespace NEngine.Dogma;

public sealed record GraphConditionalPrefixCompileResult(ConditionalPrefixDescriptor? Value,
    GraphRootSegment InvalidSegment, int InvalidRootIndex, GraphError Error, string Location);

/// <summary>Closed physical layout and ordered candidates. Contains no state or successful-prefix claim.</summary>
public sealed class ConditionalPrefixDescriptor
{
    private readonly CompiledAttributeGraph compiled;
    internal ConditionalDependencyTable Table { get; }
    internal int[] Slots { get; }

    internal ConditionalPrefixDescriptor(CompiledAttributeGraph compiled, ConditionalDependencyTable table,
        AttributeKey[] qualification, AttributeKey[] user)
    {
        this.compiled = compiled;
        Table = table;
        Slots = new int[table.Keys.Length];
        for (var i = 0; i < Slots.Length; i++)
            Slots[i] = compiled.TrySlot(table.Keys[i], out var slot) ? slot : -1;
        QualificationCandidates = Array.AsReadOnly(qualification);
        UserCandidates = Array.AsReadOnly(user);
    }

    public AttributeProgram Program => compiled.Program;
    public IReadOnlyList<AttributeKey> QualificationCandidates { get; }
    public IReadOnlyList<AttributeKey> UserCandidates { get; }
    public AttributeKey Key(int slot) => compiled.Key(slot);
    public bool TrySlot(AttributeKey key, out int slot) => compiled.TrySlot(key, out slot);
    public ConditionalRootCursor CreateQualificationCursor() => new(this, Table.Qualification);
    public ConditionalRootCursor CreateUserCursor() => new(this, Table.User);
}

/// <summary>Failed attempts expose no consumable slots. Successful slots are newly eligible postorder.</summary>
public sealed class ConditionalRootResult
{
    internal ConditionalRootResult(GraphError error, string location, int rootSlot, int[] postorder)
    {
        Error = error;
        Location = location;
        RootSlot = rootSlot;
        DependencyPostOrderSlots = Array.AsReadOnly(postorder);
    }

    public bool Succeeded => Error == GraphError.None;
    public GraphError Error { get; }
    public string Location { get; }
    public int RootSlot { get; }
    public IReadOnlyList<int> DependencyPostOrderSlots { get; }
}
