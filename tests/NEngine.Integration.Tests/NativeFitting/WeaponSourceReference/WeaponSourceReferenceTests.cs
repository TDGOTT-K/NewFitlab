using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;

public sealed class WeaponSourceReferenceTests
{
    public static TheoryData<string> Cases => new(WeaponCases.All.Select(c => c.Id));
    private static string DirectoryPath => Path.Combine(StaticDataFixture.Root,
        "tests/NEngine.Integration.Tests/NativeFitting/WeaponSourceReference");
    private static JsonNode Expected(string name) => JsonNode.Parse(File.ReadAllBytes(
        Path.Combine(DirectoryPath, name + ".json")))!;

    [Theory]
    [MemberData(nameof(Cases))]
    public void Complete_public_analysis_and_independent_baseline_match_frozen_bytes(string id)
    {
        var c = WeaponCases.All.Single(c => c.Id == id);
        var changes = new JsonArray();
        var files = WeaponCases.Files(c, changes);
        using var fixture = new WeaponFixture(files, WeaponCases.Input(c));
        var actual = WeaponCapture.Observe(fixture, c, changes);
        HullJson.Equal(Expected(id), actual, id);
        Assert.True(actual["PublicAnalyzeExecuted"]!.GetValue<bool>());
        Assert.True(actual["BaselineExecuted"]!.GetValue<bool>());
        Assert.False(actual["NoPlan"]!.GetValue<bool>());
        Assert.Null(actual["T113Failure"]); Assert.Null(actual["T114Failure"]);
    }

    [Fact]
    public void Original_files_requests_sources_core_pdb_and_locks_retain_identity()
    {
        HullCapture.CheckOriginals();
        HullJson.Equal(Expected("identity"), JsonNode.Parse(System.Text.Json.JsonSerializer.Serialize(
            WeaponCapture.Identity(), QualificationReference.CalibrationCapture.Options)), "identity");
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Controls_change_only_the_unique_field_in_every_original_occurrence(string id)
    {
        var c = WeaponCases.All.Single(c => c.Id == id);
        var original = new StaticDataFixture();
        var changes = new JsonArray();
        var files = WeaponCases.Files(c, changes);
        var targetTable = c.Unit ? "dogmaAttributes" : "typeDogma";
        var targetId = c.Unit ? c.Attribute : c.Type;
        var occurrences = c.Attribute == 0 ? 0 : original.Content
            .Where(p => Path.GetFileNameWithoutExtension(p.Key) == targetTable)
            .Sum(p => StaticDataFixture.Lines(p.Value).Count(line =>
                JsonNode.Parse(line)!["_key"]!.GetValue<int>() == targetId));
        Assert.Equal(occurrences, changes.Count);
        foreach (var entry in changes)
        {
            var before = entry!["OriginalRecord"]!.DeepClone();
            var after = entry["AlteredRecord"]!.DeepClone();
            if (c.Unit)
            {
                Assert.Equal(107, after["unitID"]!.GetValue<int>());
                after["unitID"] = before["unitID"]!.DeepClone();
            }
            else
            {
                JsonNode Value(JsonNode row) => row["dogmaAttributes"]!.AsArray().Single(a =>
                    a!["attributeID"]!.GetValue<int>() == c.Attribute)!;
                Assert.Equal(c.Value, Value(after)["value"]!.GetValue<int>());
                Value(after)["value"] = Value(before)["value"]!.DeepClone();
            }
            HullJson.Equal(before, after, id + "/unchanged-fields");
        }
        foreach (var (path, bytes) in original.Content)
        {
            if (changes.Any(entry => entry!["File"]!.GetValue<string>() == path)) continue;
            var prefix = path[..(path.LastIndexOf('/') + 1)];
            var affected = changes.Where(entry => entry!["File"]!.GetValue<string>()
                .StartsWith(prefix, StringComparison.Ordinal)).ToArray();
            if (path.EndsWith("provenance.json", StringComparison.Ordinal) && affected.Length != 0)
            {
                var before = JsonNode.Parse(bytes)!;
                var after = JsonNode.Parse(files.Content[path])!;
                foreach (var changedPath in affected.Select(entry =>
                    entry!["File"]!.GetValue<string>()).Distinct())
                {
                    var table = Path.GetFileNameWithoutExtension(changedPath);
                    var target = after["tables"] is null ? after : after["tables"]![table]!;
                    var source = before["tables"] is null ? before : before["tables"]![table]!;
                    Assert.Equal(StaticDataFixture.Hash(files.Content[changedPath]),
                        target["sha256"]!.GetValue<string>());
                    target["sha256"] = source["sha256"]!.DeepClone();
                }
                HullJson.Equal(before, after, id + "/provenance-preserved");
                continue;
            }
            Assert.Equal(bytes, files.Content[path]);
        }
        Assert.Equal(Expected(id)["InputSha256"]!.GetValue<string>(),
            StaticDataFixture.Hash(WeaponCases.Input(c)));
    }

    [Theory]
    [InlineData("missing-field")]
    [InlineData("null")]
    [InlineData("bits")]
    [InlineData("array-order")]
    [InlineData("source-order")]
    [InlineData("source-field")]
    [InlineData("message")]
    [InlineData("negative-zero")]
    public void Comparator_rejects_finite_corruptions(string corruption)
    {
        var expected = Expected(corruption == "message" ? "rifter-cycle-zero" : "rifter-original");
        var actual = expected.DeepClone();
        switch (corruption)
        {
            case "missing-field": actual.AsObject().Remove("Baseline"); break;
            case "null": actual["T113Failure"] = new JsonObject(); break;
            case "bits": actual["Baseline"]!["CycleSeconds"] = "8000000000000000"; break;
            case "array-order": Swap(actual["Baseline"]!["Inputs"]!.AsArray()); break;
            case "source-order": Swap(actual["Sources"]!.AsArray()); break;
            case "source-field": actual["Sources"]![0]!["Module"]!["TypeSource"]!["Id"] = 501; break;
            case "message": actual["AnalyzeFailure"]!["Message"] = "altered message"; break;
            case "negative-zero":
                expected = JsonNode.Parse("{\"raw\":0.0}")!;
                actual = JsonNode.Parse("{\"raw\":-0.0}")!; break;
        }
        Assert.NotNull(Record.Exception(() => HullJson.Equal(expected, actual, corruption)));
    }

    private static void Swap(JsonArray array)
    {
        Assert.True(array.Count >= 2);
        var first = array[0]!.DeepClone();
        var second = array[1]!.DeepClone();
        array[0] = second; array[1] = first;
    }
}
