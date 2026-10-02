using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using NEngine.Admission.Static;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.Static;

public sealed class StaticSnapshotQueryTests
{
    private static readonly string[] Cases =
    [
        "rifter-example-skills",
        "rifter-all-skills",
        "caracal-heavy-example-skills",
        "caracal-heavy-all-skills",
    ];

    [Theory]
    [InlineData("rifter-example-skills")]
    [InlineData("rifter-all-skills")]
    [InlineData("caracal-heavy-example-skills")]
    [InlineData("caracal-heavy-all-skills")]
    public void FourNativeSnapshotsMatchFrozenBaseInBoundedBatches(string id)
    {
        var path = Path.Combine(FixtureDirectory(), id + ".snapshot.json");
        var json = File.ReadAllText(path);
        var snapshot = Wire.Read<EveFittingGraphSnapshot>(path);
        var expected = Binding(snapshot);
        var reference = snapshot.EvaluateBase(snapshot.Source);
        var keys = snapshot.EvaluationKeys.ToArray();
        for (var offset = 0; offset < keys.Length; offset += 256)
        {
            var count = Math.Min(256, keys.Length - offset);
            var queries = new StaticAttributeQuery[count];
            for (var i = 0; i < count; i++) queries[i] = Query(keys[offset + i]);
            var admission = StaticSnapshotAdmission.Compile(json, expected, queries);
            Assert.True(admission.Accepted, admission.Error + " at " + admission.Location);
            var evaluation = admission.Value!.Evaluate();
            Assert.Equal(count, evaluation.Count);
            for (var i = 0; i < count; i++)
            {
                var result = evaluation[i];
                var key = keys[offset + i];
                Assert.Equal(i, result.RequestIndex);
                Assert.Equal(StaticQueryStatus.Success, result.Status);
                Assert.Equal(BitConverter.DoubleToInt64Bits(reference[key].Value), result.ValueBits);
                AssertMetadata(snapshot, result, key);
            }
        }
    }

    [Fact]
    public void BindingAndDocumentIdentityAreSeparateAndStrict()
    {
        var id = Cases[0];
        var path = Path.Combine(FixtureDirectory(), id + ".snapshot.json");
        var json = File.ReadAllText(path);
        var snapshot = Wire.Read<EveFittingGraphSnapshot>(path);
        var query = new[] { Query(snapshot.EvaluationKeys[0]) };
        var expected = Binding(snapshot);
        var accepted = StaticSnapshotAdmission.Compile(json, expected, query);
        Assert.True(accepted.Accepted);
        Assert.Equal(Hash(json), accepted.Value!.Snapshot.DocumentSha256);

        var withWhitespace = "\n" + json;
        var changedDocument = StaticSnapshotAdmission.Compile(withWhitespace, expected, query);
        Assert.True(changedDocument.Accepted);
        Assert.NotEqual(accepted.Value.Snapshot.DocumentSha256, changedDocument.Value!.Snapshot.DocumentSha256);
        Assert.Equal(snapshot.GraphHash, changedDocument.Value.Snapshot.GraphHash);

        var wrongBinding = expected with { GraphHash = new string('0', 64) };
        var rejected = StaticSnapshotAdmission.Compile(json, wrongBinding, query);
        Assert.Equal(StaticAdmissionError.BindingMismatch, rejected.Error);
    }

    [Fact]
    public void PreScreenedRowsKeepIndicesAndDoNotHideLaterSuccess()
    {
        var path = Path.Combine(FixtureDirectory(), Cases[0] + ".snapshot.json");
        var json = File.ReadAllText(path);
        var snapshot = Wire.Read<EveFittingGraphSnapshot>(path);
        var baseline = snapshot.EvaluationKeys.ToHashSet(StringComparer.Ordinal);
        var defaultKey = FindUnrequestedDefault(snapshot, baseline);
        var missingKey = FindUnrequestedMissing(snapshot, baseline);
        var queryList = new List<StaticAttributeQuery>
        {
            new("unknown-item", 3),
            Query(defaultKey),
        };
        if (missingKey is not null) queryList.Add(Query(missingKey));
        queryList.Add(Query(snapshot.EvaluationKeys[0]));
        var queries = queryList.ToArray();
        var result = StaticSnapshotAdmission.Compile(json, Binding(snapshot), queries);
        Assert.True(result.Accepted, result.Error + " at " + result.Location);
        var rows = result.Value!.Evaluate();
        Assert.Equal(StaticQueryStatus.UnknownItem, rows[0].Status);
        Assert.Equal(StaticQueryStatus.DefaultNotAllowed, rows[1].Status);
        if (missingKey is not null) Assert.Equal(StaticQueryStatus.MissingValue, rows[2].Status);
        var success = rows[^1];
        Assert.Equal(StaticQueryStatus.Success, success.Status);
        Assert.Equal(queries.Length - 1, success.RequestIndex);
    }

    [Fact]
    public void AdmittedStateMutationChangesAnExplicitInstanceBitPattern()
    {
        var path = Path.Combine(FixtureDirectory(), Cases[0] + ".snapshot.json");
        var json = File.ReadAllText(path);
        var snapshot = Wire.Read<EveFittingGraphSnapshot>(path);
        var key = FindMutableKey(snapshot);
        var query = Query(key);
        var admission = StaticSnapshotAdmission.Compile(json, Binding(snapshot), new[] { query });
        Assert.True(admission.Accepted, admission.Error + " at " + admission.Location);
        var admitted = admission.Value!;
        var before = admitted.Evaluate()[0];
        Assert.True(before.Available);
        var state = admitted.CreateState();
        var changed = before.Value!.Value + 1;
        Assert.True(state.TrySetBase(query, changed));
        var after = admitted.Evaluate(state)[0];
        Assert.True(after.Available);
        Assert.NotEqual(before.ValueBits, after.ValueBits);
        Assert.Equal(before.Origin, after.Origin);
    }

    [Fact]
    public void ControlledFaultsKeepPrefixOrderAndIndependentStatuses()
    {
        var snapshot = ControlledSnapshot();
        var json = Wire.Encode(snapshot);
        var expected = Binding(snapshot);
        var prefix = StaticSnapshotAdmission.Compile(json, expected,
            [new("ship", 1), new("ship", 2), new("ship", 6)]);
        Assert.True(prefix.Accepted, prefix.Error + " at " + prefix.Location);
        var rows = prefix.Value!.Evaluate();
        Assert.Equal(StaticQueryStatus.Success, rows[0].Status);
        Assert.Equal(StaticQueryStatus.ArithmeticFault, rows[1].Status);
        Assert.Equal(AttributeFault.DivideByZero, rows[1].Fault);
        Assert.Equal(StaticQueryStatus.NotEvaluated, rows[2].Status);
        Assert.Equal(1, rows.FirstFaultIndex);
        Assert.Equal(1, rows.CompletedRootCount);

        AssertStatus(json, expected, 3, StaticQueryStatus.MissingValue, AttributeFault.DefaultMissing);
        AssertStatus(json, expected, 4, StaticQueryStatus.ArithmeticFault,
            AttributeFault.AssignmentConflict);
        AssertStatus(json, expected, 5, StaticQueryStatus.ArithmeticFault,
            AttributeFault.FormulaDomain);
        AssertStatus(json, expected, 8, StaticQueryStatus.MissingValue, AttributeFault.DefaultMissing);
    }

    private static void AssertMetadata(EveFittingGraphSnapshot snapshot, StaticQueryResult result, string key)
    {
        var slash = key.LastIndexOf('/');
        var itemId = key[..slash];
        var attributeId = int.Parse(key[(slash + 1)..], CultureInfo.InvariantCulture);
        var item = snapshot.Graph.Items.Single(item => item.Id == itemId);
        var definition = snapshot.Graph.Definitions[attributeId];
        Assert.Equal(definition.UnitId, result.UnitId);
        Assert.Equal(item.OtherId, result.OtherId);
        if (item.Attributes.TryGetValue(attributeId, out var explicitValue))
            Assert.Equal(explicitValue.Origin, result.Origin);
        else
            Assert.Null(result.Origin);
        var modifiers = snapshot.Graph.Modifiers.Where(m => m.TargetId == itemId
            && m.TargetAttribute == attributeId).ToArray();
        Assert.Equal(modifiers.Length, result.Modifiers.Count);
        for (var i = 0; i < modifiers.Length; i++) Assert.Equal(modifiers[i].EffectId, result.Modifiers[i].EffectId);
    }

    private static string FindUnrequestedDefault(EveFittingGraphSnapshot snapshot, ISet<string> baseline)
    {
        foreach (var item in snapshot.Graph.Items)
            foreach (var definition in snapshot.Graph.Definitions.Values)
                if (definition.DefaultValue is not null && !item.Attributes.ContainsKey(definition.Id)
                    && !baseline.Contains(item.Id + "/" + definition.Id)
                    && !snapshot.Graph.Modifiers.Any(m => m.TargetId == item.Id
                        && m.TargetAttribute == definition.Id))
                    return item.Id + "/" + definition.Id;
        throw new InvalidOperationException("No unrequested declared default in fixture.");
    }

    private static string? FindUnrequestedMissing(EveFittingGraphSnapshot snapshot, ISet<string> baseline)
    {
        foreach (var item in snapshot.Graph.Items)
            foreach (var definition in snapshot.Graph.Definitions.Values)
                if (definition.DefaultValue is null && !item.Attributes.ContainsKey(definition.Id)
                    && !baseline.Contains(item.Id + "/" + definition.Id))
                    return item.Id + "/" + definition.Id;
        return null;
    }

    private static string FindMutableKey(EveFittingGraphSnapshot snapshot)
    {
        foreach (var key in snapshot.EvaluationKeys)
        {
            var slash = key.LastIndexOf('/');
            var item = snapshot.Graph.Items.Single(i => i.Id == key[..slash]);
            var attribute = int.Parse(key[(slash + 1)..], CultureInfo.InvariantCulture);
            if (item.Attributes.ContainsKey(attribute)
                && !snapshot.Graph.Modifiers.Any(m => m.TargetId == item.Id && m.TargetAttribute == attribute))
                return key;
        }
        throw new InvalidOperationException("No mutable explicit value in fixture.");
    }

    private static void AssertStatus(
        string json,
        StaticSnapshotBinding expected,
        int attribute,
        StaticQueryStatus status,
        AttributeFault fault)
    {
        var admission = StaticSnapshotAdmission.Compile(json, expected,
            [new StaticAttributeQuery("ship", attribute)]);
        Assert.True(admission.Accepted, admission.Error + " at " + admission.Location);
        var result = admission.Value!.Evaluate()[0];
        Assert.Equal(fault, result.Fault);
        Assert.Equal(status, result.Status);
    }

    private static EveFittingGraphSnapshot ControlledSnapshot()
    {
        var source = Wire.Read<EveFittingGraphSnapshot>(
            Path.Combine(FixtureDirectory(), Cases[0] + ".snapshot.json"));
        var graph = new DogmaGraph();
        for (var id = 1; id <= 11; id++)
            graph.Definitions.Add(id, new DogmaAttribute(id, "a" + id, 1, id == 3 ? null : 1, true));
        graph.Items.Add(new DogmaItem
        {
            Id = "ship", OwnerId = "owner", ShipId = "ship",
            Attributes = new()
            {
                [1] = new(2, "fixture"), [2] = new(3, "fixture"), [4] = new(1, "fixture"),
                [5] = new(1, "fixture"), [6] = new(2, "fixture"), [7] = new(0d, "positive"),
                [8] = new(1, "left-fault"), [9] = new(0, "zero"),
                [10] = new(BitConverter.Int64BitsToDouble(long.MinValue), "negative"),
            },
        });
        graph.Modifiers.Add(new("divide", "ship", 9, "ship", 2, 5, true, 1, "fault"));
        graph.Modifiers.Add(new("assign-positive", "ship", 7, "ship", 4, 7, true, 2, "assign"));
        graph.Modifiers.Add(new("assign-negative", "ship", 10, "ship", 4, 7, true, 3, "assign"));
        graph.Modifiers.Add(new("domain", "ship", 1, "ship", 5, 2, true, 4, "domain",
            new() { Operation = "constant", Constant = 0, RequirePositive = true }));
        graph.Modifiers.Add(new("left-fault", "ship", 1, "ship", 8, 2, true, 5, "left",
            new()
            {
                Operation = "divide",
                Arguments =
                [new() { Operation = "reference", ItemId = "ship", AttributeId = 3 },
                    new() { Operation = "constant", Constant = 0 }],
            }));
        return source with
        {
            FitHash = new string('a', 64),
            GraphHash = Wire.Hash(graph),
            BaseTracesHash = new string('b', 64),
            EvaluationKeys = ["ship/1", "ship/2", "ship/3", "ship/4", "ship/5", "ship/6", "ship/8"],
            Graph = graph,
        };
    }

    private static StaticSnapshotBinding Binding(EveFittingGraphSnapshot snapshot) => new(snapshot.Version,
        new(snapshot.Source.BuildNumber, snapshot.Source.ArchiveSha256, snapshot.Source.IndexSha256,
            snapshot.Source.RuleVersion), snapshot.FitHash, snapshot.GraphHash);

    private static StaticAttributeQuery Query(string key)
    {
        var slash = key.LastIndexOf('/');
        return new(key[..slash], int.Parse(key[(slash + 1)..], CultureInfo.InvariantCulture));
    }

    private static string Hash(string value) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private static string FixtureDirectory()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "NEngine.slnx"))
            && !File.Exists(Path.Combine(root.FullName, "global.json"))) root = root.Parent!;
        return Path.Combine(root.FullName, "tests", "NEngine.Integration.Tests", "Dogma", "Fixtures");
    }
}
