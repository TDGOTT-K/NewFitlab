using System;
using System.Collections.Generic;
using NEngine.Kernel.Attributes;

namespace NEngine.Dogma;

internal sealed class GraphValidation
{
    internal readonly Dictionary<int, AttributeDefinition> Definitions = [];
    internal readonly Dictionary<string, AttributeItem> Items = new(StringComparer.Ordinal);
    internal readonly Dictionary<AttributeKey, List<AttributeModifier>> Modifiers = [];
    internal GraphCompileResult? Error { get; private set; }

    internal bool Validate(AttributeGraph graph)
    {
        if (graph.Items.Count > 2048 || graph.Modifiers.Count > 50000)
            return Fail(GraphError.Identity, "graph");
        for (var i = 0; i < graph.Definitions.Count; i++)
        {
            var definition = graph.Definitions[i];
            if (definition.DefaultValue is double value && !double.IsFinite(value))
                return Fail(GraphError.Definition, "definition:" + definition.Id);
            if (!Definitions.TryAdd(definition.Id, definition))
                return Fail(GraphError.Identity, "definition:" + definition.Id);
        }
        for (var i = 0; i < graph.Definitions.Count; i++)
        {
            var definition = graph.Definitions[i];
            if (!ValidBound(definition.LowerBound) || !ValidBound(definition.UpperBound))
                return Fail(GraphError.BoundReference, "definition:" + definition.Id);
        }
        for (var i = 0; i < graph.Items.Count; i++)
        {
            var item = graph.Items[i];
            if (string.IsNullOrWhiteSpace(item.Id) || item.Id.Contains('/') || !Items.TryAdd(item.Id, item))
                return Fail(GraphError.Identity, "item:" + item.Id);
            foreach (var value in item.Values)
                if (!Definitions.ContainsKey(value.Key) || !double.IsFinite(value.Value))
                    return Fail(GraphError.ItemValue, item.Id + "/" + value.Key);
        }
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < graph.Modifiers.Count; i++)
        {
            var modifier = graph.Modifiers[i];
            if (!ids.Add(modifier.Id)) return Fail(GraphError.Identity, "modifier:" + modifier.Id);
            if (modifier.Operation is < ModifierOperation.PreAssign or > ModifierOperation.PostAssign
                || !Exists(modifier.Source) || !Exists(modifier.Target))
                return Fail(GraphError.ModifierReference, modifier.Id);
            if (modifier.Formula is not null)
            {
                var count = 0;
                if (!ValidFormula(modifier.Formula, 0, ref count)) return Fail(GraphError.Formula, modifier.Id);
            }
            if (!Modifiers.TryGetValue(modifier.Target, out var list)) Modifiers.Add(modifier.Target, list = []);
            list.Add(modifier);
        }
        foreach (var list in Modifiers.Values)
            list.Sort((a, b) => a.Operation != b.Operation ? a.Operation.CompareTo(b.Operation)
                : string.CompareOrdinal(a.Id, b.Id));
        return true;
    }

    internal bool Exists(AttributeKey key) => Items.ContainsKey(key.Item) && Definitions.ContainsKey(key.Attribute);
    private bool ValidBound(int? bound) => bound is null || (bound > 0 && Definitions.ContainsKey(bound.Value));

    private bool ValidFormula(AttributeFormula formula, int depth, ref int count)
    {
        if (depth > 24 || ++count > 128) return false;
        var arguments = formula.Arguments;
        var length = arguments?.Count ?? 0;
        if (formula.Operation == FormulaOp.Constant)
            return formula.Constant is double value && double.IsFinite(value)
                && formula.Reference is null && length == 0;
        if (formula.Operation == FormulaOp.Slot)
            return formula.Reference is AttributeKey key && Exists(key) && formula.Constant is null && length == 0;
        if (formula.Operation is < FormulaOp.Add or > FormulaOp.Maximum || length != 2
            || formula.Constant is not null || formula.Reference is not null) return false;
        return ValidFormula(arguments![0], depth + 1, ref count) && ValidFormula(arguments[1], depth + 1, ref count);
    }

    private bool Fail(GraphError error, string location)
    {
        Error = new(null, error, location);
        return false;
    }
}
