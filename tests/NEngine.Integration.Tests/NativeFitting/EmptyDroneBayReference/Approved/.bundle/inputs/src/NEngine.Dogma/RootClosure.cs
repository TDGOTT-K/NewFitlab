using System.Collections.Generic;

namespace NEngine.Dogma;

/// <summary>Query-order traversal models successful dependency caching; unsupported shapes remain explicit.</summary>
internal sealed class RootClosure(GraphValidation graph)
{
    private readonly HashSet<AttributeKey> visiting = [];
    internal readonly HashSet<AttributeKey> Keys = [];
    private readonly List<AttributeKey> added = [];
    internal GraphCompileResult? Error { get; private set; }

    internal bool TryRoot(AttributeKey key)
    {
        var checkpoint = added.Count;
        if (Visit(key, 0)) return true;
        // A failed root may have visited valid sibling dependencies. None belong to the accepted prefix.
        for (var i = added.Count - 1; i >= checkpoint; i--) Keys.Remove(added[i]);
        added.RemoveRange(checkpoint, added.Count - checkpoint);
        visiting.Clear();
        return false;
    }

    internal bool Visit(AttributeKey key, int depth)
    {
        if (Keys.Contains(key)) return true;
        if (depth >= 128) return Fail(GraphError.UnsupportedQueryDepth, key);
        if (!visiting.Add(key)) return Fail(GraphError.UnsupportedCycle, key);
        if (graph.Modifiers.TryGetValue(key, out var modifiers))
            foreach (var modifier in modifiers)
            {
                if (modifier.Formula is null)
                {
                    if (!Visit(modifier.Source, depth + 1)) return false;
                }
                else if (!Formula(modifier.Formula, depth + 1)) return false;
            }
        var definition = graph.Definitions[key.Attribute];
        if (definition.LowerBound is int lower && !Visit(new(key.Item, lower), depth + 1)) return false;
        if (definition.UpperBound is int upper && !Visit(new(key.Item, upper), depth + 1)) return false;
        visiting.Remove(key);
        Keys.Add(key);
        added.Add(key);
        return true;
    }

    private bool Formula(AttributeFormula formula, int depth)
    {
        if (formula.Reference is AttributeKey key && !Visit(key, depth)) return false;
        if (formula.Arguments is not null)
            for (var i = 0; i < formula.Arguments.Count; i++)
                if (!Formula(formula.Arguments[i], depth)) return false;
        return true;
    }

    private bool Fail(GraphError error, AttributeKey key)
    {
        Error = new(null, error, key.ToString());
        return false;
    }
}
