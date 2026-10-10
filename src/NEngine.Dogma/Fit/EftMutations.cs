using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

internal static partial class EftMutations
{
    public static Dictionary<int, FitMutation> Read(StaticData data, string[] lines, List<string> errors)
    {
        var result = new Dictionary<int, FitMutation>();
        Dictionary<string, int>? names = null;
        for (var n = 1; n < lines.Length; n++)
        {
            var header = Block().Match(lines[n].Trim());
            if (!header.Success) continue;
            if (names is null)
            {
                names = new(StringComparer.Ordinal);
                foreach (var attribute in data.Attributes) names.TryAdd(data.Name(attribute), attribute.AttributeId);
            }
            if (!int.TryParse(header.Groups[1].Value, CultureInfo.InvariantCulture, out var reference)
                || n + 2 >= lines.Length)
            {
                errors.Add($"line {n + 1}: MUTATION_BLOCK: incomplete block or invalid reference");
                lines[n] = "";
                continue;
            }
            var basisName = header.Groups[2].Value;
            var mutaName = lines[n + 1].Trim();
            var values = lines[n + 2].Trim();
            lines[n] = lines[n + 1] = lines[n + 2] = "";
            if (!data.TryFindType(basisName, out var basis) || !data.TryFindType(mutaName, out var muta))
            {
                errors.Add($"line {n + 1}: MUTATION_BLOCK: unknown base or mutaplasmid");
                continue;
            }
            var rolls = new List<TypeAttribute>();
            var valid = true;
            foreach (var pair in values.Split(','))
            {
                var parts = pair.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length != 2 || !names.TryGetValue(parts[0], out var attribute)
                    || !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
                {
                    errors.Add($"line {n + 3}: MUTATION_ATTRIBUTE: invalid name/value '{pair.Trim()}'");
                    valid = false;
                    continue;
                }
                rolls.Add(new(attribute, value));
            }
            if (!valid) continue;
            if (!FitMutation.TryCreate(data, basis, muta, rolls, out var mutation, out var error))
                errors.Add($"line {n + 1}: {error}");
            else if (!result.TryAdd(reference, mutation!))
                errors.Add($"line {n + 1}: MUTATION_BLOCK: duplicate reference {reference}");
        }
        return result;
    }

    public static bool Bind(Dictionary<int, FitMutation> mutations, HashSet<int> used,
        ref string line, out FitMutation? mutation, out string error)
    {
        mutation = null;
        error = "";
        var match = Suffix().Match(line);
        if (!match.Success) return true;
        line = match.Groups[1].Value.TrimEnd();
        if (!int.TryParse(match.Groups[2].Value, CultureInfo.InvariantCulture, out var reference)
            || !mutations.TryGetValue(reference, out mutation))
        {
            error = "MUTATION_REFERENCE: missing or invalid mutation block";
            return false;
        }
        used.Add(reference);
        return true;
    }

    [GeneratedRegex(@"^\[(\d+)\]\s+(.+)$")]
    private static partial Regex Block();

    [GeneratedRegex(@"^(.+)\s+\[(\d+)\]$")]
    private static partial Regex Suffix();
}
