using System.Text.Json;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;

// Cold diagnostics only. Never edits reference values or the check comparer's dispute policy.
internal static class OverloadVerdict
{
    private static readonly double[] Coefficients =
        [1, 0.8691199808003975, 0.5705831435105602, 0.28295515402326116];

    internal static void Verify(string diagnostic, string id, StaticData data, FitInput input,
        CompiledFit fit, AttributeEvaluationReplay replay)
    {
        var armor = id.Contains("armor", StringComparison.Ordinal);
        var path = armor ? "low:0" : "med:0";
        var amount = armor ? 84 : 68;
        var effect = armor ? 3200 : 3201;
        var name = armor ? "armorDamageAmount" : "shieldBonus";
        var stat = armor ? "repair.armor_hp_s" : "repair.shield_hp_s";
        var overload = input.Modules.Single(m => FitInput.Path(m) == path).State == ModuleState.Overload;
        var result = fit.Evaluate();
        foreach (var tool in new[] { "pyfa", "legacy" })
        {
            using var reference = JsonDocument.Parse(File.ReadAllText(
                Path.Combine(diagnostic, $"cases/ref/{tool}/{id}.json")));
            var item = reference.RootElement.GetProperty("items").GetProperty(path);
            var expectedAmount = item.GetProperty(amount.ToString()).GetDouble();
            var duration = item.GetProperty("73").GetDouble();
            Near(result.Attribute(path, 73), duration);
            Near(reference.RootElement.GetProperty("stats").GetProperty(stat).GetDouble(),
                expectedAmount / (duration / 1000));
            if (tool == "legacy" && overload)
                Require(expectedAmount > result.Attribute(path, amount), "legacy must retain disputed amount");
            else Near(result.Attribute(path, amount), expectedAmount);
        }
        Near(result.Stats[stat], result.Attribute(path, amount) / (result.Attribute(path, 73) / 1000));
        using var raw = JsonDocument.Parse(File.ReadAllText(Path.Combine(diagnostic, $"raw/pyfa/{id}.json")));
        var affected = raw.RootElement.GetProperty("affectedBy").GetProperty(path);
        Near(affected.GetProperty(name).GetProperty("final").GetDouble(), result.Attribute(path, amount));
        // Active shield duration has no afflictions, so Pyfa does not emit an affected-by record for it.
        if (armor || overload)
            Near(affected.GetProperty("duration").GetProperty("final").GetDouble(), result.Attribute(path, 73));
        var calls = raw.RootElement.GetProperty("penaltyCalls").EnumerateArray().ToArray();
        Require(calls.All(c => c.GetProperty("attribute").GetString() != "duration"), "Pyfa duration penalty");
        var amountCalls = calls.Where(c => c.GetProperty("attribute").GetString() == name).ToArray();
        Require(amountCalls.Length == (overload ? 2 : 1), "actual Pyfa amount ranks");
        foreach (var call in amountCalls)
        {
            Require(call.GetProperty("group").GetString() == "default", "Pyfa amount group");
            Near(call.GetProperty("penalty").GetDouble(), Coefficients[call.GetProperty("rank").GetInt32()]);
        }
        CheckRanks(fit, replay, path, amount, effect, overload ? 1 : null, overload ? 2 : 1);
        if (!overload) return;
        // In-memory probes are not new captures or accepted cases. They exercise the approved rank example.
        var bonus = input.Modules.Single(m => FitInput.Path(m) != path);
        for (var count = 0; count <= 3; count++)
        {
            var modules = new List<FitModule> { input.Modules.Single(m => FitInput.Path(m) == path) };
            for (var index = 0; index < count; index++)
                modules.Add(bonus with { Index = bonus.Rack == Rack.Rig ? index : index + 1 });
            var normal = FitCompiler.Compile(data, input with { Modules = modules });
            var reverse = FitCompiler.Compile(data, input with
                { Modules = modules.AsEnumerable().Reverse().ToArray() });
            foreach (var probe in new[] { normal, reverse })
            {
                Require(!probe.Issues.Any(i => i.Severity == IssueSeverity.Error), "probe fitting error");
                var trace = AttributeEvaluationReplay.ReplayInitialEvaluation(probe.Program!);
                CheckRanks(probe, trace, path, amount, effect, count, count + 1);
                Near(probe.Evaluate().Attribute(path, 73), result.Attribute(path, 73));
                var active = FitCompiler.Compile(data, input with
                {
                    Modules = modules.Select(m => FitInput.Path(m) == path ? m with { State = ModuleState.Active } : m)
                        .ToArray(),
                }).Evaluate();
                Near(probe.Evaluate().Attribute(path, amount) / active.Attribute(path, amount),
                    1 + 0.1 * Coefficients[count]);
                Near(probe.Evaluate().Attribute(path, 73) / active.Attribute(path, 73), 0.85);
            }
            Near(normal.Evaluate().Attribute(path, amount), reverse.Evaluate().Attribute(path, amount));
        }
        Console.WriteLine($"{id}: amount={result.Attribute(path, amount):R}, " +
            $"duration_ms={result.Attribute(path, 73):R}");
    }

    private static void CheckRanks(CompiledFit fit, AttributeEvaluationReplay replay, string path,
        int amount, int effect, int? overloadRank, int count)
    {
        var item = fit.Items.Single(i => i.Path == path).Index;
        var amountSlot = fit.Slots.Single(s => s.Key.Item == item && s.Key.Attribute == amount).Value;
        var durationSlot = fit.Slots.Single(s => s.Key.Item == item && s.Key.Attribute == 73).Value;
        Require(!fit.Program!.Slot(amountSlot).Stackable, "SDE amount must be non-stackable");
        Require(fit.Program.Slot(durationSlot).Stackable, "SDE duration must be stackable");
        var penalties = replay.Events.Where(e => e.Slot == amountSlot && e.Kind == AttributeReplayKind.Penalty)
            .OrderBy(e => e.Rank).ToArray();
        Require(penalties.Length == count, "amount penalty count (hull/skill exempt)");
        for (var rank = 0; rank < count; rank++)
        {
            Require(penalties[rank].Group == 2 && penalties[rank].Rank == rank, "canonical amount rank/group");
            Near(penalties[rank].Penalty!.Value, Coefficients[rank]);
        }
        if (overloadRank is { } expectedRank)
        {
            var edge = fit.Edges.Single(e => e.Target.Item == item && e.Target.Attribute == amount
                && e.EffectId == effect);
            Require(edge.Operation == ModifierOperation.PostPercent, "overload amount operation");
            Require(penalties.Single(e => e.ModifierId == edge.Id).Rank == expectedRank, "overload rank");
        }
        Require(!replay.Events.Any(e => e.Slot == durationSlot && e.Kind == AttributeReplayKind.Penalty),
            "duration must not use amount penalties");
        foreach (var step in replay.Events.Where(e => e.Slot == durationSlot && e.Kind == AttributeReplayKind.Apply))
            Near(step.Penalty!.Value, 1);
    }

    private static void Near(double actual, double expected)
        => Require(Math.Abs(actual - expected) <= 1e-12 * Math.Max(1, Math.Abs(expected)),
            $"capture/rule mismatch: actual={actual:R}, expected={expected:R}");

    private static void Require(bool valid, string reason)
    {
        if (!valid) throw new InvalidOperationException(reason);
    }
}
