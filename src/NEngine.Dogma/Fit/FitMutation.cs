using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

/// <summary>Admitted complete raw rolls, before skills and fitting effects. Created from pinned SDE rules.</summary>
public sealed class FitMutation
{
    private FitMutation(int basis, int mutaplasmid, int result, SortedDictionary<int, double> values)
    {
        BaseTypeId = basis; MutaplasmidTypeId = mutaplasmid; ResultTypeId = result;
        Values = new ReadOnlyDictionary<int, double>(values);
    }

    public int BaseTypeId { get; }
    public int MutaplasmidTypeId { get; }
    public int ResultTypeId { get; }
    public IReadOnlyDictionary<int, double> Values { get; }

    public static bool TryCreate(StaticData data, int basis, int mutaplasmid,
        IReadOnlyList<TypeAttribute> rolls, out FitMutation? mutation, out string error)
    {
        mutation = null;
        error = "MUTATION_PAIR: unsupported mutaplasmid/base pairing";
        if (!data.TryGetType(basis, out var baseType) || !data.TryGetMutaplasmid(mutaplasmid, out var rule))
            return false;
        var result = -1;
        foreach (var map in data.MutaMappings(rule))
            if (map.InputTypeId == basis) { result = map.ResultTypeId; break; }
        if (result < 0) return false;
        var values = new SortedDictionary<int, double>();
        foreach (var roll in rolls)
        {
            error = $"MUTATION_ATTRIBUTE: duplicate, unknown or non-finite attribute {roll.AttributeId}";
            if (!double.IsFinite(roll.Value) || !values.TryAdd(roll.AttributeId, roll.Value)) return false;
        }
        var ranges = data.MutaRanges(rule);
        error = "MUTATION_ATTRIBUTE: require exactly the mutaplasmid's complete attribute set";
        if (values.Count != ranges.Length) return false;
        foreach (var range in ranges)
        {
            error = "MUTATION_ATTRIBUTE: require exactly the mutaplasmid's complete attribute set";
            if (!values.TryGetValue(range.AttributeId, out var value)
                || !data.TryGetTypeAttribute(baseType, range.AttributeId, out var own)) return false;
            var a = own * range.Min;
            var b = own * range.Max;
            error = FormattableString.Invariant($"MUTATION_RANGE: attribute {range.AttributeId}, roll {value}, ")
                + FormattableString.Invariant($"range [{Math.Min(a, b)}, {Math.Max(a, b)}]");
            if (value < Math.Min(a, b) || value > Math.Max(a, b)) return false;
        }
        mutation = new(basis, mutaplasmid, result, values);
        error = "";
        return true;
    }

    /// <summary>Pyfa precedence: raw roll, result declaration, inherited base declaration, SDE default.</summary>
    internal double Value(StaticData data, int attribute)
        => Values.TryGetValue(attribute, out var roll) ? roll
            : data.TryGetTypeAttribute(data.Type(ResultTypeId), attribute, out var result) ? result
            : data.TryGetTypeAttribute(data.Type(BaseTypeId), attribute, out var basis) ? basis
            : data.Attribute(attribute).DefaultValue;

    internal static bool Matches(int type, FitMutation? mutation, string path, List<FitIssue> issues)
    {
        if (mutation is null || type == mutation.ResultTypeId) return true;
        issues.Add(new(IssueSeverity.Error, "MUTATION_PAIR", path, "item does not match admitted mutation result"));
        return false;
    }

    internal IEnumerable<SkillRequirement> Requirements(StaticData data)
    {
        // Inherited requirements survive unless the result explicitly overrides that slot (as mutated drones do).
        foreach (var (skill, level) in new[] { (182, 277), (183, 278), (184, 279),
                     (1285, 1286), (1289, 1287), (1290, 1288) })
        {
            var id = (int)Value(data, skill);
            if (id > 0) yield return new(id, (int)Value(data, level));
        }
    }
}
