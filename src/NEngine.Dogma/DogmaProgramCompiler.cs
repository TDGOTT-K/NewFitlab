using System;
using System.Collections.Generic;
using NEngine.Kernel.Attributes;

namespace NEngine.Dogma;

/// <summary>Static DAG bridge. No guards or external modifiers are inferred from input naming conventions.</summary>
public static partial class DogmaProgramCompiler
{
    public static GraphCompileResult Compile(AttributeGraph graph, IReadOnlyList<AttributeKey> roots)
    {
        var validated = new GraphValidation();
        if (!validated.Validate(graph)) return validated.Error!;
        var closure = new RootClosure(validated);
        for (var i = 0; i < roots.Count; i++)
        {
            if (!validated.Exists(roots[i])) return new(null, GraphError.RootReference, roots[i].ToString());
            if (!closure.Visit(roots[i], 0)) return closure.Error!;
        }
        return Build(validated, closure, roots);
    }

    /// <summary>Validate once, retain successful root-order caching, and build the supported prefix once.</summary>
    public static GraphPrefixCompileResult CompilePrefix(AttributeGraph graph, IReadOnlyList<AttributeKey> roots)
    {
        var validated = new GraphValidation();
        if (!validated.Validate(graph))
            return new(null, -1, validated.Error!.Error, validated.Error.Location);
        var closure = new RootClosure(validated);
        var accepted = new List<AttributeKey>();
        for (var i = 0; i < roots.Count; i++)
        {
            if (!validated.Exists(roots[i])) return new(null, i, GraphError.RootReference, roots[i].ToString());
            if (!closure.TryRoot(roots[i]))
                return new(Build(validated, closure, accepted).Value, i, closure.Error!.Error, closure.Error.Location);
            accepted.Add(roots[i]);
        }
        return new(Build(validated, closure, accepted).Value, -1, GraphError.None, "");
    }

    private static GraphCompileResult Build(GraphValidation validated, RootClosure closure,
        IReadOnlyList<AttributeKey> roots)
        => Build(validated, closure.Keys, roots);

    private static GraphCompileResult Build(GraphValidation validated, HashSet<AttributeKey> included,
        IReadOnlyList<AttributeKey> roots)
    {
        var keys = new AttributeKey[included.Count];
        included.CopyTo(keys);
        Array.Sort(keys, (a, b) => a.Item != b.Item ? string.CompareOrdinal(a.Item, b.Item)
            : a.Attribute.CompareTo(b.Attribute));
        var slots = new Dictionary<AttributeKey, int>();
        var builder = new AttributeProgramBuilder();
        for (var i = 0; i < keys.Length; i++)
        {
            slots.Add(keys[i], i);
            var definition = validated.Definitions[keys[i].Attribute];
            var hasValue = validated.Items[keys[i].Item].Values.TryGetValue(keys[i].Attribute, out var value);
            builder.AddSlot(hasValue ? value : definition.DefaultValue ?? 0,
                hasValue || definition.DefaultValue.HasValue, definition.Stackable);
        }
        var groups = new SortedSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < keys.Length; i++)
            if (validated.Modifiers.TryGetValue(keys[i], out var list))
                foreach (var modifier in list) groups.Add(modifier.PenaltyGroup);
        var groupIds = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var group in groups) groupIds.Add(group, groupIds.Count);
        for (var i = 0; i < keys.Length; i++)
        {
            var key = keys[i];
            var definition = validated.Definitions[key.Attribute];
            builder.SetBounds(i, Bound(definition.LowerBound), Bound(definition.UpperBound));
            int Bound(int? id) => id is int attribute ? slots[new AttributeKey(key.Item, attribute)] : -1;
            if (!validated.Modifiers.TryGetValue(key, out var list)) continue;
            foreach (var modifier in list)
            {
                var group = groupIds[modifier.PenaltyGroup];
                if (modifier.Formula is null)
                    builder.AddSlotModifier(i, modifier.Id, modifier.Operation, modifier.PenaltyEligible,
                        group, slots[modifier.Source]);
                else
                {
                    var formula = new List<FormulaNode>();
                    Emit(modifier.Formula, formula, slots);
                    builder.AddFormulaModifier(i, modifier.Id, modifier.Operation, modifier.PenaltyEligible,
                        group, formula);
                }
            }
        }
        var rootSlots = new int[roots.Count];
        for (var i = 0; i < roots.Count; i++) rootSlots[i] = slots[roots[i]];
        var built = builder.Build();
        if (built.Error != AttributeBuildError.None) throw new InvalidOperationException("Validated DAG has a cycle.");
        return new(new CompiledAttributeGraph(built.Program!, keys, rootSlots), GraphError.None, "");
    }

    private static void Emit(AttributeFormula formula, List<FormulaNode> nodes, Dictionary<AttributeKey, int> slots)
    {
        if (formula.Arguments is not null)
            for (var i = 0; i < formula.Arguments.Count; i++) Emit(formula.Arguments[i], nodes, slots);
        nodes.Add(new(formula.Operation, formula.Constant ?? 0,
            formula.Reference is AttributeKey key ? slots[key] : 0, formula.RequirePositive));
    }
}
