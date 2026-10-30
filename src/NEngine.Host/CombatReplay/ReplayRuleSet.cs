using System.Text.Json;
using NEngine.Data;
using NEngine.Rules.Eve.Combat.Admission;

namespace NEngine.Host.CombatReplay;

internal static class ReplayRuleSet
{
    internal static CombatRuleSet Load(StaticData data, JsonElement package, string identity)
    {
        if (ReplayJson.Hash(package) != identity) Mismatch("header.manifest.ruleSetId");
        try
        {
            // v1 declared single acquisition; it cannot be reinterpreted as the current concurrent policy.
            if (package.GetProperty("formatVersion").GetString() != CombatRuleSet.FormatVersion)
                Mismatch("header.ruleSet.formatVersion");
            if (package.GetProperty("dataBuild").GetInt32() != data.Build) Mismatch("header.ruleSet.dataBuild");
            if (package.GetProperty("dataSourceSha256").GetString() != data.SourceSha256)
                Mismatch("header.ruleSet.dataSourceSha256");
            var budget = package.GetProperty("parameters").GetProperty("recordBudgetBytes").GetInt64();
            if (budget <= 0) Mismatch("header.ruleSet.parameters.recordBudgetBytes");
            // Only the constructor's budget and effect-disable policy are configurable. Every other parameter and
            // coverage entry must regenerate exactly; a new engine policy cannot silently use defaults.
            var disabled = package.GetProperty("staticCoverage").EnumerateArray()
                .Where(e => e.GetProperty("reason").GetString() ==
                    "disabled by this immutable rule-set coverage policy")
                .Select(e => e.GetProperty("effectId").GetInt32()).ToHashSet();
            foreach (var effect in CombatMechanisms.Effects.Keys)
                if (!package.GetProperty("combatCoverage").TryGetProperty(effect.ToString(), out _))
                    disabled.Add(effect);
            var rules = new CombatRuleSet(data, budget, disabled.Order().ToArray());
            if (ReplayComparison.Difference(rules.Package, package, "header.ruleSet") is { } path) Mismatch(path);
            return rules;
        }
        catch (Exception e) when (e is KeyNotFoundException or InvalidOperationException or FormatException
            or OverflowException)
        {
            throw new ScenarioFault("VERSION_MISMATCH", "header.ruleSet", e.Message);
        }
    }

    private static void Mismatch(string path) => throw new ScenarioFault("VERSION_MISMATCH", path);
}
