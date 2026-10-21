using System.Collections.Generic;
using NEngine.Data;
using NEngine.Kernel.Attributes;

namespace NEngine.Dogma.Fit;

/// <summary>An attribute of one fit item.</summary>
public readonly record struct ItemAttribute(int Item, int Attribute);

/// <summary>One formula node over item attributes, in postfix order. Mirrors <see cref="FormulaNode"/>.</summary>
public readonly record struct Term(FormulaOp Op, double Constant = 0, ItemAttribute Ref = default);

/// <summary>One modifier on one target attribute. Source is either an attribute or a postfix formula.
/// Id orders modifiers of the same operation on the same target. Penalized and PenaltyGroup default to
/// <see cref="StackingRules"/> when null.</summary>
public sealed record Edge(ItemAttribute Target, ModifierOperation Operation, ItemAttribute Source,
    IReadOnlyList<Term>? Formula, int SourceItem, int EffectId, int Ordinal, bool? Penalized = null,
    int? PenaltyGroup = null)
{
    public string Id => $"{SourceItem:D4}.{EffectId:D6}.{Ordinal:D4}";
}

/// <summary>Builds edges for one effect on one item; generic modifiers and special handlers both use it.</summary>
public sealed class EdgeSink(List<Edge> edges, IReadOnlyList<FitItem> items, int source, int effectId)
{
    private int ordinal;

    public IReadOnlyList<FitItem> Items => items;
    public FitItem Source => items[source];

    public void Add(int targetItem, int targetAttribute, ModifierOperation op, int sourceAttribute,
        bool? penalized = null, int? penaltyGroup = null)
        => edges.Add(new(new(targetItem, targetAttribute), op, new(source, sourceAttribute), null, source,
            effectId, ordinal++, penalized,
            penaltyGroup ?? StackingRules.GroupOverride(op, effectId, targetAttribute)));

    public void AddFormula(int targetItem, int targetAttribute, ModifierOperation op, IReadOnlyList<Term> formula,
        bool? penalized = null, int? penaltyGroup = null)
        => edges.Add(new(new(targetItem, targetAttribute), op, default, formula, source, effectId, ordinal++,
            penalized, penaltyGroup ?? StackingRules.GroupOverride(op, effectId, targetAttribute)));

    internal void Skip() => ordinal++;
}

/// <summary>An effect that modifierInfo cannot express. Register in <see cref="SpecialEffects"/>.</summary>
public delegate void EffectHandler(StaticData data, EdgeSink sink);
