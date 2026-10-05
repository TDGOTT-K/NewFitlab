using System.Collections.Generic;

namespace NEngine.Dogma;

/// <summary>Session-local logical cache. Only explicit attempts can prime it, independent of physical slots.</summary>
public sealed class ConditionalRootCursor
{
    private readonly ConditionalPrefixDescriptor descriptor;
    private readonly int[] candidates;
    private readonly bool[] successful;
    private readonly bool[] visiting;
    private readonly List<int> added = [];
    private readonly List<(int Node, int Next)> stack = [];

    internal ConditionalRootCursor(ConditionalPrefixDescriptor descriptor, int[] candidates)
    {
        this.descriptor = descriptor;
        this.candidates = candidates;
        successful = new bool[descriptor.Table.Keys.Length];
        visiting = new bool[successful.Length];
    }

    public ConditionalRootResult TryRoot(int candidateOrdinal)
    {
        var root = candidates[candidateOrdinal];
        var checkpoint = added.Count;
        var error = Enter(root);
        while (error is null && stack.Count > 0)
        {
            var frame = stack[^1];
            var dependencies = descriptor.Table.Dependencies[frame.Node];
            if (frame.Next < dependencies.Length)
            {
                stack[^1] = (frame.Node, frame.Next + 1);
                error = Enter(dependencies[frame.Next]);
            }
            else
            {
                visiting[frame.Node] = false;
                successful[frame.Node] = true;
                added.Add(frame.Node);
                stack.RemoveAt(stack.Count - 1);
            }
        }
        if (error is not null)
        {
            for (var i = added.Count - 1; i >= checkpoint; i--) successful[added[i]] = false;
            added.RemoveRange(checkpoint, added.Count - checkpoint);
            for (var i = 0; i < stack.Count; i++) visiting[stack[i].Node] = false;
            stack.Clear();
            return error;
        }
        var postorder = new int[added.Count - checkpoint];
        for (var i = 0; i < postorder.Length; i++) postorder[i] = descriptor.Slots[added[checkpoint + i]];
        return new(GraphError.None, "", descriptor.Slots[root], postorder);
    }

    private ConditionalRootResult? Enter(int node)
    {
        if (successful[node]) return null;
        if (stack.Count >= 128) return Failure(GraphError.UnsupportedQueryDepth, node);
        if (visiting[node]) return Failure(GraphError.UnsupportedCycle, node);
        visiting[node] = true;
        stack.Add((node, 0));
        return null;
    }

    private ConditionalRootResult Failure(GraphError error, int node) =>
        new(error, descriptor.Table.Keys[node].ToString(), -1, []);
}
