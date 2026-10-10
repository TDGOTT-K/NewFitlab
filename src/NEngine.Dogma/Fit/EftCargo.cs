using System;
using System.Text.RegularExpressions;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

/// <summary>Classify whole quantity sections before dispatching individual item categories.</summary>
internal static partial class EftCargo
{
    public static bool IsMarker(string line) => line.Equals("[Cargo]", StringComparison.OrdinalIgnoreCase);

    public static bool[] Classify(StaticData data, string[] lines)
    {
        var result = new bool[lines.Length];
        var droneBay = false;
        var fighterBay = false;
        var cargoHold = false;
        var explicitCargo = false;
        var afterCharacter = false;
        for (var start = 1; start < lines.Length;)
        {
            if (lines[start].Trim().Length == 0) { start++; continue; }
            var end = start;
            while (end < lines.Length && lines[end].Trim().Length != 0) end++;
            var drones = false;
            var fighters = false;
            var otherQuantity = false;
            var character = false;
            for (var i = start; i < end; i++)
            {
                var line = lines[i].Trim();
                if (IsMarker(line)) { explicitCargo = true; continue; }
                var quantity = Stack().Match(ItemLine(line));
                if (!quantity.Success)
                {
                    if (data.TryFindType(ItemLine(line), out var installed))
                        character |= data.Type(installed).CategoryId == 20;
                    continue;
                }
                var category = data.TryFindType(quantity.Groups[1].Value, out var id)
                    ? data.Type(id).CategoryId : -1;
                if (category == 18) drones = true;
                else if (category == 87) fighters = true;
                else otherQuantity = true;
            }
            var cargo = explicitCargo || cargoHold || afterCharacter || otherQuantity
                || (drones && droneBay) || (fighters && fighterBay);
            for (var i = start; i < end; i++)
                result[i] = explicitCargo || (cargo && Stack().IsMatch(ItemLine(lines[i].Trim())));
            if (cargo) cargoHold = true;
            else { droneBay |= drones; fighterBay |= fighters; }
            afterCharacter |= character;
            start = end;
        }
        return result;
    }

    private static string ItemLine(string line)
    {
        line = MutationSuffix().Replace(line, "");
        return line.EndsWith("/offline", StringComparison.OrdinalIgnoreCase)
            ? line[..^"/offline".Length].TrimEnd() : line;
    }

    [GeneratedRegex(@"^(.+) x(\d+)$")]
    private static partial Regex Stack();

    [GeneratedRegex(@"\s+\[\d+\]$")]
    private static partial Regex MutationSuffix();
}
