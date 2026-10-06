using System.Collections.Generic;

namespace NEngine.Dogma;

/// <summary>Owned ordered node graph, including cyclic candidates omitted from the physical program.</summary>
internal sealed class ConditionalDependencyTable
{
    private readonly Dictionary<AttributeKey, int> nodes = [];
    internal AttributeKey[] Keys { get; }
    internal int[][] Dependencies { get; }
    internal int[] Qualification { get; }
    internal int[] User { get; }

    internal ConditionalDependencyTable(GraphValidation graph, AttributeKey[] qualification, AttributeKey[] user)
    {
        var keys = new List<AttributeKey>();
        Qualification = Roots(qualification);
        User = Roots(user);
        var dependencies = new List<int[]>();
        // Discover each reachable node once, without graph-depth recursion or retaining input DTOs.
        for (var i = 0; i < keys.Count; i++)
        {
            var key = keys[i];
            var ordered = new List<int>();
            if (graph.Modifiers.TryGetValue(key, out var modifiers))
                foreach (var modifier in modifiers)
                    if (modifier.Formula is null) ordered.Add(Node(modifier.Source));
                    else Formula(modifier.Formula, ordered);
            var definition = graph.Definitions[key.Attribute];
            if (definition.LowerBound is int lower) ordered.Add(Node(new(key.Item, lower)));
            if (definition.UpperBound is int upper) ordered.Add(Node(new(key.Item, upper)));
            dependencies.Add(ordered.ToArray());
        }
        Keys = keys.ToArray();
        Dependencies = dependencies.ToArray();

        int Node(AttributeKey key)
        {
            if (nodes.TryGetValue(key, out var node)) return node;
            node = keys.Count;
            nodes.Add(key, node);
            keys.Add(key);
            return node;
        }

        int[] Roots(AttributeKey[] roots)
        {
            var result = new int[roots.Length];
            for (var i = 0; i < result.Length; i++) result[i] = Node(roots[i]);
            return result;
        }

        void Formula(AttributeFormula formula, List<int> ordered)
        {
            if (formula.Reference is AttributeKey key) ordered.Add(Node(key));
            if (formula.Arguments is not null)
                for (var i = 0; i < formula.Arguments.Count; i++) Formula(formula.Arguments[i], ordered);
        }
    }

    internal HashSet<AttributeKey> CollectPhysicalKeys()
    {
        var included = new bool[Keys.Length];
        var visiting = new bool[Keys.Length];
        var added = new List<int>();
        var stack = new List<(int Node, int Next)>();
        Collect(Qualification);
        Collect(User);
        var result = new HashSet<AttributeKey>();
        for (var i = 0; i < added.Count; i++) result.Add(Keys[added[i]]);
        return result;

        void Collect(int[] candidates)
        {
            for (var i = 0; i < candidates.Length; i++)
            {
                var checkpoint = added.Count;
                if (Visit(candidates[i])) continue;
                for (var j = added.Count - 1; j >= checkpoint; j--) included[added[j]] = false;
                added.RemoveRange(checkpoint, added.Count - checkpoint);
                for (var j = 0; j < stack.Count; j++) visiting[stack[j].Node] = false;
                stack.Clear();
            }
        }

        bool Visit(int root)
        {
            if (included[root]) return true;
            visiting[root] = true;
            stack.Add((root, 0));
            while (stack.Count > 0)
            {
                var frame = stack[^1];
                var dependencies = Dependencies[frame.Node];
                if (frame.Next < dependencies.Length)
                {
                    var child = dependencies[frame.Next];
                    stack[^1] = (frame.Node, frame.Next + 1);
                    if (included[child]) continue;
                    if (visiting[child]) return false;
                    visiting[child] = true;
                    stack.Add((child, 0));
                }
                else
                {
                    visiting[frame.Node] = false;
                    included[frame.Node] = true;
                    added.Add(frame.Node);
                    stack.RemoveAt(stack.Count - 1);
                }
            }
            return true;
        }
    }
}
