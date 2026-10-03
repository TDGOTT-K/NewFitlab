using System.Text.Json.Nodes;
using NEngine.Admission.Static;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.Static;

public sealed class StaticSnapshotAdmissionTests
{
    [Fact]
    public void MalformedPrimitiveFieldsAreRejectedWithLocations()
    {
        var (snapshot, json) = NativeFixture();
        var query = new[] { Query(snapshot.EvaluationKeys[0]) };
        var wrongSource = JsonNode.Parse(json)!.AsObject();
        wrongSource["source"]!["buildNumber"] = "3503375";
        var sourceResult = Compile(wrongSource.ToJsonString(), snapshot, query);
        Assert.Equal(StaticAdmissionError.InvalidDocument, sourceResult.Error);
        Assert.Contains("buildNumber", sourceResult.Location, StringComparison.Ordinal);

        var wrongKey = JsonNode.Parse(json)!.AsObject();
        wrongKey["evaluationKeys"]![0] = 17;
        var keyResult = Compile(wrongKey.ToJsonString(), snapshot, query);
        Assert.Equal(StaticAdmissionError.InvalidDocument, keyResult.Error);
        Assert.Contains("evaluationKeys", keyResult.Location, StringComparison.Ordinal);

        var overflow = JsonNode.Parse(json)!.AsObject();
        overflow["source"]!["buildNumber"] = long.MaxValue;
        var overflowResult = Compile(overflow.ToJsonString(), snapshot, query);
        Assert.Equal(StaticAdmissionError.InvalidDocument, overflowResult.Error);
        Assert.Contains("buildNumber", overflowResult.Location, StringComparison.Ordinal);
    }

    [Fact]
    public void BindingChecksEveryIdentityField()
    {
        var (snapshot, json) = NativeFixture();
        var query = new[] { Query(snapshot.EvaluationKeys[0]) };
        var expected = Binding(snapshot);
        var cases = new[]
        {
            ("version", expected with { Version = "other-version" }),
            ("source.buildNumber", expected with { Source = expected.Source with { BuildNumber = 1 } }),
            ("source.archiveSha256", expected with { Source = expected.Source with { ArchiveSha256 = Zeros() } }),
            ("source.indexSha256", expected with { Source = expected.Source with { IndexSha256 = Zeros() } }),
            ("source.ruleVersion", expected with { Source = expected.Source with { RuleVersion = "other" } }),
            ("fitHash", expected with { FitHash = Zeros() }),
            ("graphHash", expected with { GraphHash = Zeros() }),
        };
        foreach (var item in cases)
        {
            var result = StaticSnapshotAdmission.Compile(json, item.Item2, query);
            Assert.Equal(StaticAdmissionError.BindingMismatch, result.Error);
            Assert.Equal(item.Item1, result.Location);
        }
    }

    [Fact]
    public void SingletonModifierMetadataCannotBeMutatedThroughReadOnlyInterface()
    {
        var (snapshot, json) = NativeFixture();
        var modifier = snapshot.Graph.Modifiers
            .GroupBy(item => item.TargetId + "/" + item.TargetAttribute)
            .First(group => group.Count() == 1)
            .Single();
        var query = new[] { new StaticAttributeQuery(modifier.TargetId, modifier.TargetAttribute) };
        var admission = StaticSnapshotAdmission.Compile(json, Binding(snapshot), query);
        Assert.True(admission.Accepted, admission.Error + " at " + admission.Location);
        var modifiers = admission.Value!.Evaluate()[0].Modifiers;
        var list = Assert.IsAssignableFrom<IList<StaticModifierMetadata>>(modifiers);
        Assert.Throws<NotSupportedException>(() => list[0] = list[0]);
    }

    [Fact]
    public void QueryArrayIsCopiedAtAdmission()
    {
        var (snapshot, json) = NativeFixture();
        var original = Query(snapshot.EvaluationKeys[0]);
        var queries = new[] { original };
        var admission = StaticSnapshotAdmission.Compile(json, Binding(snapshot), queries);
        Assert.True(admission.Accepted, admission.Error + " at " + admission.Location);
        queries[0] = new("different", 99);
        Assert.Equal(original, admission.Value!.Queries[0]);
    }

    [Fact]
    public void PreScreeningCannotSkipStructuralGraphValidation()
    {
        var (snapshot, _) = NativeFixture();
        var graph = snapshot.Graph;
        graph.Modifiers[0] = graph.Modifiers[0] with { SourceAttribute = 999999 };
        var malformed = snapshot with { Graph = graph, GraphHash = Wire.Hash(graph) };
        var json = Wire.Encode(malformed);
        var result = StaticSnapshotAdmission.Compile(json, Binding(malformed),
            [new StaticAttributeQuery("missing-item", 1)]);
        Assert.Equal(StaticAdmissionError.GraphInvalid, result.Error);
        Assert.Equal(graph.Modifiers[0].Id, result.Location);
    }

    [Fact]
    public void GraphHashUsesFrozenTypedDefaultsAndCanonicalObjectOrder()
    {
        var snapshot = HashNormalizationSnapshot();
        var node = JsonNode.Parse(Wire.Encode(snapshot))!.AsObject();
        var graph = node["graph"]!.AsObject();
        var definitions = graph["definitions"]!.AsObject();
        var optionalDefinition = definitions["6"]!.AsObject();
        optionalDefinition.Remove("name");
        optionalDefinition.Remove("unitId");
        optionalDefinition.Remove("defaultValue");
        var emptyItem = graph["items"]!.AsArray().OfType<JsonObject>()
            .Single(item => item["id"]!.GetValue<string>() == "empty");
        emptyItem.Remove("requiredSkills");
        emptyItem.Remove("attributes");
        foreach (var field in new[] { "typeId", "groupId", "categoryId", "online", "overheated" })
            emptyItem.Remove(field);
        definitions["7"]!.AsObject().Remove("stackable");
        var defaultModifier = graph["modifiers"]!.AsArray().OfType<JsonObject>()
            .Single(item => item["id"]!.GetValue<string>() == "default-fields");
        foreach (var field in new[] { "operation", "penaltyEligible", "effectId" })
            defaultModifier.Remove(field);
        var formulaModifier = graph["modifiers"]!.AsArray().OfType<JsonObject>()
            .Single(item => item["id"]!.GetValue<string>() == "formula");
        var formula = formulaModifier["formula"]!.AsObject();
        formula.Remove("constant");
        formula.Remove("itemId");
        formula.Remove("attributeId");
        formula.Remove("requirePositive");

        var reordered = new JsonObject
        {
            ["modifiers"] = graph["modifiers"]!.DeepClone(),
            ["items"] = graph["items"]!.DeepClone(),
            ["definitions"] = graph["definitions"]!.DeepClone(),
        };
        node["graph"] = reordered;
        Assert.Equal(snapshot.GraphHash, Wire.Hash(Wire.Parse<DogmaGraph>(reordered.ToJsonString())));
        var query = new[] { new StaticAttributeQuery("ship", 1) };
        var accepted = StaticSnapshotAdmission.Compile(
            node.ToJsonString(), Binding(snapshot), query);
        Assert.True(accepted.Accepted, accepted.Error + " at " + accepted.Location);
        var admitted = accepted.Value!.Snapshot;
        var empty = admitted.Items["empty"];
        Assert.Equal(0, empty.TypeId);
        Assert.Equal(0, empty.GroupId);
        Assert.Equal(0, empty.CategoryId);
        Assert.True(empty.Online);
        Assert.False(empty.Overheated);
        Assert.False(admitted.Definitions[7].Stackable);
        var modifier = admitted.Modifiers.Single(item => item.Id == "default-fields");
        Assert.Equal(0, modifier.Operation);
        Assert.Equal(0, modifier.EffectId);
        Assert.False(modifier.PenaltyEligible);

        foreach (var wrongKind in new JsonNode?[] { null, JsonValue.Create("true") })
        {
            var invalid = node.DeepClone().AsObject();
            var invalidItem = invalid["graph"]!["items"]!.AsArray().OfType<JsonObject>()
                .Single(item => item["id"]!.GetValue<string>() == "empty");
            invalidItem["online"] = wrongKind?.DeepClone();
            var rejection = StaticSnapshotAdmission.Compile(invalid.ToJsonString(), Binding(snapshot), query);
            Assert.Equal(StaticAdmissionError.InvalidDocument, rejection.Error);
            Assert.Contains("online", rejection.Location, StringComparison.Ordinal);
        }

        var equivalentDouble = ReplaceFirst(node.ToJsonString(), "\"value\":0", "\"value\":0.0");
        var lexicalAccepted = StaticSnapshotAdmission.Compile(
            equivalentDouble, Binding(snapshot), query);
        Assert.True(lexicalAccepted.Accepted,
            lexicalAccepted.Error + " at " + lexicalAccepted.Location);

        var wrongHash = JsonNode.Parse(node.ToJsonString())!.AsObject();
        wrongHash["graphHash"] = Zeros();
        var rejected = StaticSnapshotAdmission.Compile(
            wrongHash.ToJsonString(), Binding(snapshot), query);
        Assert.Equal(StaticAdmissionError.GraphHashMismatch, rejected.Error);
    }

    [Fact]
    public void DefaultPermissionSignedZeroAndUnsupportedCycleRemainDistinct()
    {
        var snapshot = MinimalSnapshot();
        var json = Wire.Encode(snapshot);
        var binding = Binding(snapshot);
        var roots = StaticSnapshotAdmission.Compile(json, binding,
            [new("ship", 1), new("ship", 2)]);
        Assert.True(roots.Accepted, roots.Error + " at " + roots.Location);
        var rows = roots.Value!.Evaluate();
        Assert.Equal(0L, rows[0].ValueBits);
        Assert.Equal(long.MinValue, rows[1].ValueBits);

        var denied = StaticSnapshotAdmission.Compile(json, binding, [new("ship", 3)]);
        Assert.True(denied.Accepted);
        Assert.Equal(StaticQueryStatus.DefaultNotAllowed, denied.Value!.Evaluate()[0].Status);
        var allowed = StaticSnapshotAdmission.Compile(json, binding,
            [new("ship", 3, true)]);
        Assert.True(allowed.Accepted);
        Assert.Equal(StaticQueryStatus.Success, allowed.Value!.Evaluate()[0].Status);
        Assert.Equal(BitConverter.DoubleToInt64Bits(7d), allowed.Value.Evaluate()[0].ValueBits);

        var cycle = StaticSnapshotAdmission.Compile(json, binding, [new("ship", 4)]);
        Assert.True(cycle.Accepted);
        var cycleResult = cycle.Value!.Evaluate()[0];
        Assert.Equal(StaticQueryStatus.UnsupportedCycle, cycleResult.Status);
        Assert.Equal(AttributeFault.None, cycleResult.Fault);
    }

    private static (EveFittingGraphSnapshot Snapshot, string Json) NativeFixture()
    {
        var path = Path.Combine(FixtureDirectory(), "rifter-example-skills.snapshot.json");
        return (Wire.Read<EveFittingGraphSnapshot>(path), File.ReadAllText(path));
    }

    private static EveFittingGraphSnapshot MinimalSnapshot()
    {
        var source = NativeFixture().Snapshot;
        var graph = new DogmaGraph();
        graph.Definitions.Add(1, new(1, "positive-zero", 1, null, true));
        graph.Definitions.Add(2, new(2, "negative-zero", 1, null, true));
        graph.Definitions.Add(3, new(3, "declared-default", 1, 7, true));
        graph.Definitions.Add(4, new(4, "cycle-left", 1, 1, true));
        graph.Definitions.Add(5, new(5, "cycle-right", 1, 1, true));
        graph.Items.Add(new DogmaItem
        {
            Id = "ship", OwnerId = "owner", ShipId = "ship", Attributes = new()
            {
                [1] = new(0d, "positive-zero"),
                [2] = new(BitConverter.Int64BitsToDouble(long.MinValue), "negative-zero"),
            },
        });
        graph.Modifiers.Add(new("cycle-left", "ship", 5, "ship", 4, 1, true, 1, "cycle"));
        graph.Modifiers.Add(new("cycle-right", "ship", 4, "ship", 5, 1, true, 2, "cycle"));
        return source with
        {
            FitHash = new string('a', 64),
            GraphHash = Wire.Hash(graph),
            BaseTracesHash = new string('b', 64),
            EvaluationKeys = ["ship/1", "ship/2"],
            Graph = graph,
        };
    }

    private static EveFittingGraphSnapshot HashNormalizationSnapshot()
    {
        var snapshot = MinimalSnapshot();
        var graph = snapshot.Graph;
        graph.Definitions.Add(6,
            new DogmaAttribute(6, string.Empty, null, null, true) with { Name = null! });
        graph.Items.Add(new DogmaItem { Id = "empty", OwnerId = "owner", ShipId = "ship" });
        graph.Definitions.Add(7, new(7, "not-stackable", null, 1, false));
        graph.Modifiers.Add(new("default-fields", "ship", 1, "ship", 7, 0, false, 0));
        graph.Modifiers.Add(new("formula", "ship", 1, "ship", 1, 1, true, 3, "formula",
            new() { Operation = "add", Arguments =
            [new() { Operation = "constant", Constant = 1 },
                new() { Operation = "constant", Constant = 1 }] }));
        return snapshot with { Graph = graph, GraphHash = Wire.Hash(graph) };
    }

    private static StaticAdmissionResult Compile(
        string json,
        EveFittingGraphSnapshot snapshot,
        IReadOnlyList<StaticAttributeQuery> queries) =>
        StaticSnapshotAdmission.Compile(json, Binding(snapshot), queries);

    private static StaticSnapshotBinding Binding(EveFittingGraphSnapshot snapshot) => new(snapshot.Version,
        new(snapshot.Source.BuildNumber, snapshot.Source.ArchiveSha256, snapshot.Source.IndexSha256,
            snapshot.Source.RuleVersion), snapshot.FitHash, snapshot.GraphHash);

    private static StaticAttributeQuery Query(string key)
    {
        var slash = key.LastIndexOf('/');
        return new(key[..slash], int.Parse(key[(slash + 1)..]));
    }

    private static string Zeros() => new('0', 64);

    private static string ReplaceFirst(string text, string oldValue, string newValue)
    {
        var index = text.IndexOf(oldValue, StringComparison.Ordinal);
        Assert.True(index >= 0, "Expected JSON number token was not found.");
        return text[..index] + newValue + text[(index + oldValue.Length)..];
    }

    private static string FixtureDirectory()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "NEngine.slnx"))
            && !File.Exists(Path.Combine(root.FullName, "global.json"))) root = root.Parent!;
        return Path.Combine(root.FullName, "tests", "NEngine.Integration.Tests", "Dogma", "Fixtures");
    }
}
