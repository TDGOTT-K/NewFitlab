using System.Text.Json;
using NEngine.Host;

namespace NEngine.Check;

/// <summary>Formula references explicitly authorized by #147, separate from genuine static Pyfa captures.</summary>
internal static class MissileProvenance
{
    public static void Validate(string file, string root, CombatCase scenario, JsonElement reference)
    {
        using var input = JsonDocument.Parse(File.ReadAllText(file));
        using var evidence = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(root, "cases/ref/formula/missile-raw", scenario.Id + ".json")));
        var generator = reference.GetProperty("generator");
        var raw = evidence.RootElement;
        if (CombatProvenance.Hash(input.RootElement, true) != generator.GetProperty("scenarioSha256").GetString()
            || CombatProvenance.Hash(raw, true) != generator.GetProperty("evidenceSha256").GetString()
            || CombatProvenance.Hash(input.RootElement.GetProperty("input"))
                != CombatProvenance.Hash(raw.GetProperty("input"))
            || CombatProvenance.Hash(input.RootElement.GetProperty("observeAtUs"))
                != CombatProvenance.Hash(raw.GetProperty("observeAtUs"))
            || CombatProvenance.Hash(input.RootElement.GetProperty("sources"))
                != CombatProvenance.Hash(raw.GetProperty("sources"))
            || CombatProvenance.Hash(reference.GetProperty("stats")) != CombatProvenance.Hash(raw.GetProperty("stats"))
            || generator.GetProperty("adapter").GetString() != "tools/capture/combat/missile_cases.py"
            || !scenario.Sources!.Contains(
                "https://github.com/TDGOTT-K/NewFitlab/issues/147#issuecomment-6078180121", StringComparer.Ordinal)
            || !ValidRange(raw, scenario))
            throw new InvalidDataException("Invalid #147 missile reference provenance: " + scenario.Id);
    }

    private static bool ValidRange(JsonElement raw, CombatCase scenario)
    {
        var capture = raw.GetProperty("rangeCapture");
        if (raw.GetProperty("kind").GetString() == "synthetic-boundary")
            return capture.ValueKind == JsonValueKind.Null;
        if (raw.GetProperty("kind").GetString() != "fitted-charge"
            || capture.GetProperty("version").GetString() != "075d5c4585b48de6401cb52f74c679c6f994cf19"
            || capture.GetProperty("api").GetString() != "Module.missileMaxRangeData"
            || capture.GetProperty("sourceArchiveSha256").GetString()
                != "72dc648184c57a9b89338ab4139c9c083645a0c81e78e39a12ab85a27d324944") return false;
        var parameters = JsonSerializer.Deserialize<NEngine.Rules.Eve.Combat.MissileParameters>(
            capture.GetProperty("parameters"), CombatCase.JsonOptions);
        if (scenario.Input.Ships.SelectMany(s => s.Modules).Single(m => m.Missile is not null).Missile != parameters)
            return false;
        var range = capture.GetProperty("tuple");
        foreach (var stat in raw.GetProperty("stats").EnumerateObject())
        {
            var index = stat.Name.EndsWith("/rangeLower", StringComparison.Ordinal) ? 0
                : stat.Name.EndsWith("/rangeHigher", StringComparison.Ordinal) ? 1
                : stat.Name.EndsWith("/rangeHigherChance", StringComparison.Ordinal) ? 2 : -1;
            if (index >= 0 && stat.Value.GetDouble() != range[index].GetDouble()) return false;
        }
        return true;
    }
}
