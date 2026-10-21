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
            if (Path.GetFileNameWithoutExtension(file) == StationCombatCase.CaseId)
            {
                var station = StationCombatCase.Read(file);
                var failures = station.Failures(comparer.Data);
                var stationOutcome = new Outcome(failures.Select(f => new Finding("C9 rules #340", f)).ToList(),
                    [], 0, []);
                yield return new(station.Id, station.Group, failures.Count == 0 ? "pass" : "fail", stationOutcome);
                continue;
            }
            var scenario = CombatCase.Read(file);
            // C1/C2 retain genuine legacy captures; #147 explicitly authorizes cited C3 formula answers.
            var source = scenario.SchemaVersion == 3 ? "formula" : "legacy";
            var reference = CaseFiles.ReadReference(root, source, scenario.Id);
            if (reference is null)
            {
                yield return new(scenario.Id, scenario.Group, "no-ref", null);
                continue;
            }
            using var doc = JsonDocument.Parse(File.ReadAllText(
                Path.Combine(root, "cases", "ref", source, scenario.Id + ".json")));
            var generator = doc.RootElement.GetProperty("generator");
            if (doc.RootElement.GetProperty("case").GetString() != scenario.Id
                || generator.GetProperty("tool").GetString() != source
                || generator.GetProperty("version").GetString() != (source == "formula" ? "user-decision-147-v1"
                    : "53ac75391ce1673a2fb591e676a351d10ef51c26")
                || generator.GetProperty("data").GetString() != "3503375" || reference.Stats.Count == 0)
                throw new InvalidDataException("Invalid combat reference provenance: " + scenario.Id);
            if (source == "formula") MissileProvenance.Validate(file, root, scenario, doc.RootElement);
            else CombatProvenance.Validate(file, root, scenario.Id, doc.RootElement);
            var outcome = comparer.JudgeStats(CombatCaseRunner.Run(scenario, comparer.Data), [reference]);
            yield return new(scenario.Id, scenario.Group, outcome.Mismatches.Count == 0 ? "pass" : "fail", outcome);
        }
        foreach (var file in Directory.GetFiles(Path.Combine(directory, "commands"), "combat-heat-*.json")
            .Order(StringComparer.Ordinal))
        {
            var heat = HeatCombatCase.Read(file);
            if (only is not null && heat.Id != only) continue;
            var reference = CaseFiles.ReadReference(root, "legacy", heat.Id);
            if (reference is null) { yield return new(heat.Id, heat.Group, "no-ref", null); continue; }
            using var doc = JsonDocument.Parse(File.ReadAllText(
                Path.Combine(root, "cases/ref/legacy", heat.Id + ".json")));
            var generator = doc.RootElement.GetProperty("generator");
            if (generator.GetProperty("tool").GetString() != "legacy"
                || generator.GetProperty("version").GetString() != "53ac75391ce1673a2fb591e676a351d10ef51c26"
                || generator.GetProperty("data").GetString() != "3503375"
                || doc.RootElement.GetProperty("case").GetString() != heat.Id || reference.Stats.Count == 0)
                throw new InvalidDataException("Invalid heat reference provenance: " + heat.Id);
            CombatProvenance.Validate(file, root, heat.Id, doc.RootElement);
            var outcome = comparer.JudgeStats(heat.Run(comparer.Data), [reference]);
            yield return new(heat.Id, heat.Group, outcome.Mismatches.Count == 0 ? "pass" : "fail", outcome);
        }
    }
}
