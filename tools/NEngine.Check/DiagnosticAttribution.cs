using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;

namespace NEngine.Check;

/// <summary>Cold diagnostic evidence, applied after comparison. The winning edge is the largest absolute
/// observed target-slot change in canonical initial evaluation, not a root-cause or counterfactual claim.</summary>
internal static class DiagnosticAttribution
{
    public static Outcome Attribute(CompiledFit fit, Outcome outcome)
    {
        var targets = outcome.Mismatches.Concat(outcome.Disputes)
            .Where(f => f.Target.HasValue).Select(f => f.Target!.Value).ToHashSet();
        var edges = fit.Edges.Where(e => targets.Contains(e.Target)).ToArray();
        var needed = edges.Select(e => e.Target).Where(fit.Slots.ContainsKey)
            .Select(t => fit.Slots[t]).ToHashSet();
        AttributeEvaluationReplay? replay = null;
        if (needed.Count > 0 && fit.Program is { } program)
            replay = AttributeEvaluationReplay.ReplayInitialEvaluation(program);
        var leading = replay is null ? new Dictionary<int, Edge>() : Largest(fit, edges, needed, replay.Events);
        return outcome with
        {
            Mismatches = outcome.Mismatches.Select(Project).ToList(),
            Disputes = outcome.Disputes.Select(Project).ToList(),
        };

        Finding Project(Finding finding)
        {
            string label;
            if (finding.Target is not { } target) label = "unattributed/stat";
            else if (fit.Program is null) label = "unattributed/attribute (no program)";
            else if (!fit.Slots.TryGetValue(target, out var slot) || !needed.Contains(slot))
                label = "base/unmodified";
            else if (replay!.Slots[slot].Fault != AttributeFault.None)
                label = "unattributed/attribute (replay fault)";
            else if (leading.TryGetValue(slot, out var edge))
                label = $"effect {edge.EffectId} ({fit.Data.Name(fit.Data.Effect(edge.EffectId))})";
            else label = "base/unmodified";
            return finding with { Cluster = finding.Cluster + " × " + label };
        }
    }

    internal static Dictionary<int, Edge> Largest(CompiledFit fit, Edge[] edges, HashSet<int> needed,
        IReadOnlyList<AttributeReplayEvent> events)
    {
        // Modifier ids are local to a target slot. Join both identities, never parse an id or rank a bonus.
        var byId = edges.Where(e => fit.Slots.ContainsKey(e.Target))
            .ToDictionary(e => (Slot: fit.Slots[e.Target], e.Id));
        var leading = new Dictionary<int, Edge>();
        var sizes = new Dictionary<int, double>();
        foreach (var action in events)
        {
            if (!needed.Contains(action.Slot) || action.Kind != AttributeReplayKind.Apply
                || action.Fault != AttributeFault.None || action.ModifierId is not { } id
                || action.Input is not { } before || action.Result is not { } after) continue;
            var edge = byId[(action.Slot, id)];
            var size = Math.Abs(after - before);
            if (size == 0) continue;
            if (leading.TryGetValue(action.Slot, out var previous))
            {
                var previousSize = sizes[action.Slot];
                if (size < previousSize || (size == previousSize && Compare(edge, previous) >= 0)) continue;
            }
            leading[action.Slot] = edge;
            sizes[action.Slot] = size;
        }
        return leading;
    }

    private static int Compare(Edge left, Edge right)
    {
        var effect = left.EffectId.CompareTo(right.EffectId);
        if (effect != 0) return effect;
        var source = left.SourceItem.CompareTo(right.SourceItem);
        return source != 0 ? source : StringComparer.Ordinal.Compare(left.Id, right.Id);
    }
}

/// <summary>Counts distinct cases per evidence cluster and chooses an ordinal reproducible example.</summary>
internal sealed class DiagnosticClusters
{
    private readonly Dictionary<string, SortedSet<string>> cases = new(StringComparer.Ordinal);

    public void Collect(IEnumerable<Finding> findings, string id)
    {
        foreach (var finding in findings)
        {
            if (!cases.TryGetValue(finding.Cluster, out var ids))
                cases[finding.Cluster] = ids = new(StringComparer.Ordinal);
            ids.Add(id);
        }
    }

    public IEnumerable<(string Key, int Count, string Example)> Top(int count)
        => cases.OrderByDescending(c => c.Value.Count).ThenBy(c => c.Key, StringComparer.Ordinal).Take(count)
            .Select(c => (c.Key, c.Value.Count, c.Value.Min!));
}
