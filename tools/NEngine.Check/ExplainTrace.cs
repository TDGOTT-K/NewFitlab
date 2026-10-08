using System.Globalization;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;

namespace NEngine.Check;

/// <summary>Cold projection of canonical initial evaluation; never evaluates explanation arithmetic.</summary>
internal static class ExplainTrace
{
    public static void Write(CompiledFit fit, FitResult result, string what, TextWriter output)
    {
        var colon = what.LastIndexOf(':');
        if (colon <= 0 || !int.TryParse(what[(colon + 1)..], NumberStyles.Integer,
                CultureInfo.InvariantCulture, out var attribute))
        {
            output.WriteLine($"explain {what}: unavailable (expected PATH:ATTR)");
            return;
        }
        var path = what[..colon];
        var item = fit.Items.SingleOrDefault(i => i.Path == path);
        output.Write($"explain {what}");
        if (item is null)
        {
            output.WriteLine(": unavailable (item not admitted)");
            return;
        }
        output.Write($" item={item.Index} type={item.TypeId} ({Name(fit, item)}) final=");
        double? final = result.Items.TryGetValue(path, out var values)
            && values.TryGetValue(attribute, out var value) ? value : null;
        output.WriteLine(Number(final));
        if (fit.Program is not { } program)
        {
            output.WriteLine("  unavailable (no compiled program)");
            foreach (var issue in fit.Issues) output.WriteLine($"  {issue.Code}: {issue.Message}");
            return;
        }
        var target = new ItemAttribute(item.Index, attribute);
        if (!fit.Slots.TryGetValue(target, out var slot))
        {
            output.WriteLine("  unavailable (target has no compiled slot)");
            return;
        }
        var replay = AttributeEvaluationReplay.ReplayInitialEvaluation(program);
        var edges = fit.Edges.Where(e => e.Target == target).ToDictionary(e => e.Id);
        var identities = fit.Slots.ToDictionary(p => p.Value, p => p.Key);
        output.WriteLine($"  canonical initial replay slot={slot} stackable={program.Slot(slot).Stackable}");
        output.WriteLine("  sourceEligible is compiler policy; stackable targets do not receive penalties.");
        output.WriteLine("  '-' means unavailable/not used; ranks are zero-based; steps follow replay order.");
        var step = 0;
        foreach (var action in replay.Events)
        {
            if (action.Slot != slot) continue;
            output.Write($"  step {++step} {action.Kind}");
            if (action.ModifierId is { } id)
            {
                output.Write($" modifier={id}");
                if (edges.TryGetValue(id, out var edge))
                {
                    var source = fit.Items[edge.SourceItem];
                    output.Write($" from={Item(source)} ({Name(fit, source)}) effect={edge.EffectId} " +
                        $"({fit.Data.Name(fit.Data.Effect(edge.EffectId))}) operation={edge.Operation}");
                    if (action.Kind == AttributeReplayKind.Source)
                    {
                        // Reuse the compiler's policy, reporting configuration rather than inferring a rank.
                        var eligible = edge.Penalized ?? StackingRules.Penalized(source, edge.Operation);
                        var group = edge.PenaltyGroup ?? StackingRules.Group(edge.Operation);
                        output.Write($" sourceEligible={eligible} configuredGroup={group}");
                    }
                }
                else output.Write(" attribution=unavailable");
            }
            if (action.SourceKind is { } kind) output.Write($" sourceKind={kind}");
            if (action.RelatedSlot is { } related)
            {
                var key = identities[related];
                output.Write($" read={Item(fit.Items[key.Item])}:{key.Attribute} slot={related}");
            }
            if (action.NodeIndex is { } node) output.Write($" node={node} formula={action.FormulaOperation}");
            if (action.Group is { } groupId) output.Write($" group={groupId}");
            if (action.Rank is { } rank) output.Write($" rank={rank}");
            output.WriteLine($" input={Number(action.Input)} operand={Number(action.Operand)} " +
                $"factor={Number(action.Factor)} coefficient={Number(action.Penalty)} " +
                $"result={Number(action.Result)} fault={action.Fault}");
        }
        var end = replay.Slots[slot];
        if (end.Fault != AttributeFault.None)
            output.WriteLine($"  unavailable (replay fault={end.Fault})");
        else if (end.Value is { } replayValue && final is { } finalValue)
            output.WriteLine($"  replay final={Number(replayValue)} matches final bits=" +
                (BitConverter.DoubleToInt64Bits(replayValue) == BitConverter.DoubleToInt64Bits(finalValue)));
        else output.WriteLine($"  replay final={Number(end.Value)}; evaluated final unavailable");
        if (!replay.Events.Any(e => e.Slot == slot && e.Kind == AttributeReplayKind.Apply)
            && end.Fault == AttributeFault.None)
            output.WriteLine("  unmodified target (no applied modifiers; base/bounds evidence above)");
    }

    private static string Number(double? value) => value?.ToString("R", CultureInfo.InvariantCulture) ?? "-";
    private static string Item(FitItem item) => item.Path ?? $"{item.Kind}[{item.Index},type={item.TypeId}]";
    private static string Name(CompiledFit fit, FitItem item)
        => item.TypeId >= 0 ? fit.Data.Name(fit.Data.Type(item.TypeId)) : item.Kind.ToString();
}
