using System.Text.Json.Nodes;

namespace NEngine.Check;

internal sealed record DerivedVerdict(string Id, string Group, string Verdict, int Comparisons,
    int ReferenceGaps, IReadOnlyList<string> Failures);

/// <summary>The existing derived-fixture tests use this absolute-floor relative tolerance, not new answers.</summary>
internal sealed class DerivedComparison
{
    private readonly List<string> failures = [];
    internal int Comparisons { get; private set; }
    internal int ReferenceGaps { get; set; }

    internal void Require(bool condition, string detail)
    {
        if (!condition) failures.Add(detail);
    }

    internal void Number(string field, double? expected, double? actual, bool exact = false)
    {
        if (expected is null) { Require(actual is null, field + ": expected null"); return; }
        Comparisons++;
        Require(actual is { } value && double.IsFinite(value) && double.IsFinite(expected.Value)
            && (exact ? value == expected.Value
                : Math.Abs(value - expected.Value) <= 1e-9 * Math.Max(1, Math.Abs(expected.Value))),
            $"{field}: expected {expected:R}, actual {actual:R}");
    }

    internal void Numbers(JsonNode expected, JsonNode? actual, string path)
    {
        if (expected is JsonObject values)
        {
            foreach (var pair in values) Numbers(pair.Value!, actual?[pair.Key], path + "/" + pair.Key);
        }
        else Number(path, expected.GetValue<double>(), actual?.GetValue<double>());
    }

    internal DerivedVerdict Finish(string id, string group)
        => new(id, group, failures.Count > 0 ? "fail" : Comparisons > 0 ? "pass" : "no-ref",
            Comparisons, ReferenceGaps, failures);
}

internal sealed class DerivedGroup
{
    public int Pass { get; private set; }
    public int Fail { get; private set; }
    public int NoRef { get; private set; }
    public int Comparisons { get; private set; }
    public int ReferenceGaps { get; private set; }

    internal void Add(DerivedVerdict verdict)
    {
        if (verdict.Verdict == "pass") Pass++;
        else if (verdict.Verdict == "fail") Fail++;
        else NoRef++;
        Comparisons += verdict.Comparisons;
        ReferenceGaps += verdict.ReferenceGaps;
    }
}
