using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.GroupReference;

public sealed class GroupReferenceTests
{
    private static string DirectoryPath => Path.Combine(StaticDataFixture.Root,
        "tests/NEngine.Integration.Tests/NativeFitting/GroupReference");

    public static IEnumerable<object[]> Cases => GroupCases.All.Select(c => new object[] { c.Id });

    [Theory]
    [MemberData(nameof(Cases))]
    public void Frozen_public_analysis_retains_all_diagnostics_resources_and_ordered_sources(string id)
    {
        var c = GroupCases.All.Single(c => c.Id == id);
        var changes = new JsonArray();
        var files = GroupCases.Files(c, changes);
        var request = GroupCases.Request(c);
        using var fixture = new EffectFixture(files, request);
        var actual = GroupCapture.Observe(fixture, request, out var full);
        Equal(Read("expected.json")[id], actual, id);
        Assert.Null(actual["AnalyzeFailure"]);
        Assert.True(actual["Analysis"]!["StaticCoverageComplete"]!.GetValue<bool>());
        var complete = JsonNode.Parse(full)!;
        Equal(complete["Analysis"]!["Errors"], actual["Analysis"]!["Errors"], id + "/all-errors");
        Equal(complete["Analysis"]!["Warnings"], actual["Analysis"]!["Warnings"], id + "/all-warnings");
        var control = Read("controls.json")[id]!;
        Assert.Equal(c.Id.EndsWith("original", StringComparison.Ordinal) ? "ORIGINAL" : "ALTERED CONTROL",
            control["Label"]!.GetValue<string>());
        Assert.True(control["T113Admitted"]!.GetValue<bool>());
        Assert.True(control["T114Admitted"]!.GetValue<bool>());
        Equal(control["Changes"], changes, id + "/records");
        Equal(control["OriginalInput"], GroupCases.Original(c), id + "/original-input");
        Equal(control["AlteredInput"], request, id + "/altered-input");
        Assert.Equal(control["OriginalManifestSha256"]!.GetValue<string>(),
            StaticDataFixture.Hash(new StaticDataFixture().ManifestBytes));
        Assert.Equal(control["DerivedManifestSha256"]!.GetValue<string>(),
            StaticDataFixture.Hash(files.ManifestBytes));
        Assert.Equal(control["InputSha256"]!.GetValue<string>(), fixture.Plan.InputSha256);
        Assert.Equal(control["SubsetSha256"]!.GetValue<string>(), fixture.Plan.SubsetSha256);
        Assert.Equal(control["SourceManifestSha256"]!.GetValue<string>(), fixture.Plan.SourceManifestSha256);
    }

    [Theory]
    [InlineData("group-exact")]
    [InlineData("group-exceeded")]
    public void Compile_is_a_separate_public_qualification(string id)
    {
        var c = GroupCases.All.Single(c => c.Id == id);
        var request = GroupCases.Request(c);
        using var fixture = new EffectFixture(GroupCases.Files(c, []), request);
        Equal(Read("expected.json")["Compile"]![id], GroupCapture.Compile(fixture, request), id + "/compile");
    }

    private static JsonObject Read(string file)
        => JsonNode.Parse(File.ReadAllBytes(Path.Combine(DirectoryPath, file)))!.AsObject();

    // Exact field sets, ordered arrays, nulls and hexadecimal IEEE-754 values. No tolerance or filtering.
    private static void Equal(JsonNode? expected, JsonNode? actual, string path)
    {
        if (expected is JsonObject e && actual is JsonObject a)
        {
            Assert.Equal(e.Select(p => p.Key).Order(StringComparer.Ordinal),
                a.Select(p => p.Key).Order(StringComparer.Ordinal));
            foreach (var pair in e) Equal(pair.Value, a[pair.Key], path + "/" + pair.Key);
        }
        else if (expected is JsonArray es && actual is JsonArray items)
        {
            Assert.Equal(es.Count, items.Count);
            for (var i = 0; i < es.Count; i++) Equal(es[i], items[i], path + "/" + i);
        }
        else Assert.True(JsonNode.DeepEquals(expected, actual),
            path + ": expected " + expected?.ToJsonString() + "; actual " + actual?.ToJsonString());
    }
}
