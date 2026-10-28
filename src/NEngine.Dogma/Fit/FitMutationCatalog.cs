using System;
using System.Collections.Generic;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

public sealed record FitMutationRollRange(int AttributeId, double MultiplierMin, double MultiplierMax,
    double? BaseValue, double? Minimum, double? Maximum);
public sealed record FitMutationPair(int MutaplasmidTypeId, int ResultTypeId, bool HasCompleteBaseAttributes,
    IReadOnlyList<FitMutationRollRange> Attributes);

/// <summary>Explicit SDE pairs and native input intervals, not generated rolls or physical fitting admission.</summary>
public static class FitMutationCatalog
{
    public static IReadOnlyList<FitMutationPair> ForBase(StaticData data, in TypeRow basis)
    {
        var pairs = new List<FitMutationPair>();
        foreach (var type in data.Types)
        {
            if (!data.TryGetMutaplasmid(type.TypeId, out var rule)) continue;
            foreach (var mapping in data.MutaMappings(rule))
            {
                if (mapping.InputTypeId != basis.TypeId) continue;
                var ranges = data.MutaRanges(rule);
                var attributes = new FitMutationRollRange[ranges.Length];
                var complete = true;
                for (var i = 0; i < ranges.Length; i++)
                {
                    var range = ranges[i];
                    if (data.TryGetTypeAttribute(basis, range.AttributeId, out var own))
                    {
                        var (minimum, maximum) = NativeBounds(own, range);
                        attributes[i] = new(range.AttributeId, range.Min, range.Max, own, minimum, maximum);
                    }
                    else
                    {
                        complete = false;
                        attributes[i] = new(range.AttributeId, range.Min, range.Max, null, null, null);
                    }
                }
                Array.Sort(attributes, (a, b) => a.AttributeId.CompareTo(b.AttributeId));
                pairs.Add(new(type.TypeId, mapping.ResultTypeId, complete, attributes));
                // TryCreate uses the first matching imported mapping, not a guessed alternative result.
                break;
            }
        }
        pairs.Sort((a, b) => a.MutaplasmidTypeId != b.MutaplasmidTypeId
            ? a.MutaplasmidTypeId.CompareTo(b.MutaplasmidTypeId) : a.ResultTypeId.CompareTo(b.ResultTypeId));
        return pairs;
    }

    internal static (double Minimum, double Maximum) NativeBounds(double basis, MutaRange range)
    {
        var a = basis * range.Min;
        var b = basis * range.Max;
        return (Math.Min(a, b), Math.Max(a, b));
    }
}
