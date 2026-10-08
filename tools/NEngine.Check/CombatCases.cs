using System.Text.Json;
using NEngine.Host;

namespace NEngine.Check;

internal sealed record CombatVerdict(string Id, string Group, string Verdict, Outcome? Outcome);

internal static class CombatCases
{
    public static IEnumerable<CombatVerdict> Run(string root, string? only, Comparer comparer)
    {
        var directory = Path.Combine(root, "cases", "combat");
        if (!Directory.Exists(directory)) yield break;
        foreach (var file in Directory.GetFiles(directory, "*.json").Order(StringComparer.Ordinal))
        {
            if (only is not null && Path.GetFileNameWithoutExtension(file) != only) continue;
            var scenario = CombatCase.Read(file);
            // C1 has actual legacy coverage. Formula provenance remains owned by #134.
            var reference = CaseFiles.ReadReference(root, "legacy", scenario.Id);
            if (reference is null)
            {
                yield return new(scenario.Id, scenario.Group, "no-ref", null);
                continue;
            }
            using var doc = JsonDocument.Parse(File.ReadAllText(
                Path.Combine(root, "cases", "ref", "legacy", scenario.Id + ".json")));
            var generator = doc.RootElement.GetProperty("generator");
            if (doc.RootElement.GetProperty("case").GetString() != scenario.Id
                || generator.GetProperty("tool").GetString() != "legacy"
                || generator.GetProperty("version").GetString() != "53ac75391ce1673a2fb591e676a351d10ef51c26"
                || generator.GetProperty("data").GetString() != "3503375" || reference.Stats.Count == 0)
                throw new InvalidDataException("Invalid combat legacy provenance: " + scenario.Id);
            CombatProvenance.Validate(file, root, scenario.Id, doc.RootElement);
            var outcome = comparer.JudgeStats(CombatCaseRunner.Run(scenario, comparer.Data), [reference]);
            yield return new(scenario.Id, scenario.Group, outcome.Mismatches.Count == 0 ? "pass" : "fail", outcome);
        }
    }
}
