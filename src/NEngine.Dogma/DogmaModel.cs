using System;
using System.Collections.Generic;
using NEngine.Kernel.Attributes;

namespace NEngine.Dogma;

public readonly record struct AttributeKey(string Item, int Attribute);

public sealed record AttributeDefinition(int Id, double? DefaultValue, bool Stackable,
    int? LowerBound = null, int? UpperBound = null);

public sealed record AttributeItem(string Id, IReadOnlyDictionary<int, double> Values);

public sealed record AttributeFormula(FormulaOp Operation, double? Constant = null, AttributeKey? Reference = null,
    bool RequirePositive = false, IReadOnlyList<AttributeFormula>? Arguments = null);

public sealed record AttributeModifier(string Id, AttributeKey Source, AttributeKey Target,
    ModifierOperation Operation, bool PenaltyEligible = false, string PenaltyGroup = "default",
    AttributeFormula? Formula = null);

/// <summary>Cold input DTO. Compilation takes ownership of values; later DTO edits cannot alter a program.</summary>
public sealed record AttributeGraph(IReadOnlyList<AttributeDefinition> Definitions,
    IReadOnlyList<AttributeItem> Items, IReadOnlyList<AttributeModifier> Modifiers);

public enum GraphError : byte
{
    None, Identity, Definition, BoundReference, ItemValue, ModifierReference, Formula,
    RootReference, UnsupportedCycle, UnsupportedQueryDepth,
}

/// <summary>Unsupported describes the compiler's capability, never a fabricated oracle error.</summary>
public sealed record GraphCompileResult(CompiledAttributeGraph? Value, GraphError Error, string Location)
{
    public bool Compiled => Error == GraphError.None;
}

/// <summary>Value is the supported prefix, even when a later root hits an unsupported shape.</summary>
public sealed record GraphPrefixCompileResult(CompiledAttributeGraph? Value, int StoppedRootIndex,
    GraphError Error, string Location);

public sealed class CompiledAttributeGraph
{
    private readonly AttributeKey[] keys;
    private readonly int[] roots;
    private readonly Dictionary<AttributeKey, int> slots;

    internal CompiledAttributeGraph(AttributeProgram program, AttributeKey[] keys, int[] roots)
    {
        Program = program;
        this.keys = keys;
        this.roots = roots;
        slots = new Dictionary<AttributeKey, int>();
        for (var i = 0; i < keys.Length; i++) slots.Add(keys[i], i);
    }

    public AttributeProgram Program { get; }
    public int RootCount => roots.Length;
    public AttributeKey Key(int slot) => keys[slot];
    public int RootSlot(int index) => roots[index];
    public AttributeKey RootKey(int index) => keys[roots[index]];
    public bool TrySlot(AttributeKey key, out int slot) => slots.TryGetValue(key, out slot);
    public AttributeState CreateState() => new(Program);

    /// <summary>Queries fail in requested root order; unused slots may fault without invalidating a root.</summary>
    public int FirstFaultedRoot(AttributeState state)
    {
        if (!ReferenceEquals(state.Program, Program)) throw new ArgumentException("Different attribute program.");
        for (var i = 0; i < roots.Length; i++) if (state.FaultOf(roots[i]) != AttributeFault.None) return i;
        return -1;
    }
}
