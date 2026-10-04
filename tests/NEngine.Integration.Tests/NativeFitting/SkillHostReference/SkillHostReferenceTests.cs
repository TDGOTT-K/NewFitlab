using System.Text;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.SkillReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.SkillHostReference;

public sealed class SkillHostReferenceTests
{
    public static IEnumerable<object[]> Cases => SkillHostCases.All.Select(c => new object[] { c.Id });

    [Theory]
    [MemberData(nameof(Cases))]
    public void Full_public_observation_admission_compile_and_sources_match_frozen_return(string id)
    {
        var c = SkillHostCases.All.Single(c => c.Id == id);
        var actual = SkillHostCapture.Observe(c);
        SkillJson.Equal(Read(id + ".json"), actual);
        var admitted = actual["Admission"]!["PlanPresent"]!.GetValue<bool>();
        var executed = actual["Actual"]!["PublicAnalyzeExecuted"]!.GetValue<bool>();
        Assert.Equal(executed, actual["PublicCompileExecuted"]!.GetValue<bool>());
        Assert.Equal(executed && !admitted, actual["Actual"]!["IndependentPublicObservation"]!.GetValue<bool>());
        if (!admitted)
        {
            Assert.Null(actual["Sources"]); Assert.Null(actual["Actual"]!["PairSources"]);
            Assert.Null(actual["Control"]!["SourceManifestSha256"]);
            Assert.True(c.Independent || !executed);
        }
        if (executed)
        {
            Assert.NotNull(actual["Compile"]);
            if (actual["Actual"]!["AnalyzeFailure"] is { } failure)
            {
                Assert.Null(actual["Actual"]!["Analysis"]);
                Assert.Equal(new[] { "Code", "Details", "Issues", "Message" },
                    failure.AsObject().Select(p => p.Key).Order(StringComparer.Ordinal));
            }
        }
        else
        {
            Assert.Null(actual["Actual"]!["Analysis"]); Assert.Null(actual["Actual"]!["AnalyzeFailure"]);
            Assert.Null(actual["Compile"]);
        }
    }

    [Fact]
    public void All_original_files_input_manifest_loaded_core_and_direct_sources_are_independently_bound()
        => SkillJson.Equal(Read("identity.json"), SkillHostCapture.Node(SkillHostCapture.Identity()));

    [Theory]
    [MemberData(nameof(Cases))]
    public void Each_candidate_preserves_original_skills_and_only_its_authorized_input_and_data_changes(string id)
    {
        var c = SkillHostCases.All.Single(c => c.Id == id);
        var original = JsonNode.Parse(SkillCases.OriginalBytes)!.AsObject();
        var request = SkillHostCases.Request(c);
        var skills = request["skills"]!.AsObject();
        Assert.False(skills.ContainsKey("3318"));
        Assert.Equal(id == "skill-adapter" ? 7 : 6, skills.Count);
        Assert.Equal(original["skills"]!.AsObject().Where(p => p.Key != "3318").Select(p => p.Key),
            skills.Where(p => p.Key != "25718").Select(p => p.Key));
        foreach (var pair in original["skills"]!.AsObject().Where(p => p.Key != "3318"))
            SkillJson.Equal(pair.Value, skills[pair.Key]);
        if (id == "skill-adapter") Assert.Equal(0, skills.Last().Value!.GetValue<int>());
        original.Remove("skills"); request.Remove("skills");
        var items = request["items"]!.AsArray();
        if (id is "skill-state-before" or "skill-structure-before")
        { var gyro = items[0]!; items.RemoveAt(0); items.Add(gyro); }
        if (id == "skill-bad-pair" || c.Independent) items[0]!["chargeTypeId"] = 178;
        if (id.StartsWith("skill-state-", StringComparison.Ordinal))
        { items[3]!["active"] = false; items[3]!["overheated"] = false; }
        if (c.Independent) { items[3]!["online"] = true; items[3]!["active"] = false; }
        if (id == "skill-occupied") items[1]!["slotIndex"] = 1;
        if (id == "skill-offline-rig")
        {
            SkillJson.Equal(new JsonObject { ["id"] = "rig1", ["typeId"] = 31680,
                ["slotIndex"] = 0, ["online"] = false }, items[4]);
            items.RemoveAt(4);
        }
        SkillJson.Equal(original, request);
        VerifyData(c);
    }

    private static void VerifyData(SkillHostCase c)
    {
        var original = new StaticDataFixture();
        var changes = new JsonArray();
        var files = SkillHostCases.Files(c, changes);
        SkillHostSources.VerifyFiles(files);
        if (c.Id is not ("skill-unsupported-pair" or "skill-declaration"))
        {
            Assert.Empty(changes); Assert.Equal(original.ManifestBytes, files.ManifestBytes);
            foreach (var pair in original.Content) Assert.Equal(pair.Value, files.Content[pair.Key]);
            return;
        }
        Assert.NotEmpty(changes);
        foreach (var pair in original.Content.Where(p => p.Key.EndsWith(".jsonl", StringComparison.Ordinal)))
        {
            var before = Encoding.UTF8.GetString(pair.Value).Split('\n');
            var after = Encoding.UTF8.GetString(files.Content[pair.Key]).Split('\n');
            Assert.Equal(before.Length, after.Length);
            for (var i = 0; i < before.Length; i++)
            {
                var change = changes.SingleOrDefault(v => v!["File"]!.GetValue<string>() == pair.Key
                    && v["Line"]!.GetValue<int>() == i + 1);
                if (change is null) { Assert.Equal(before[i], after[i]); continue; }
                Assert.Equal(before[i], change["OriginalRawLine"]!.GetValue<string>());
                Assert.Equal(after[i], change["AlteredRawLine"]!.GetValue<string>());
                var oldRow = JsonNode.Parse(before[i])!;
                var newRow = JsonNode.Parse(after[i])!;
                Assert.Equal(c.Id == "skill-declaration" ? 89 : 484, newRow["_key"]!.GetValue<int>());
                if (c.Id == "skill-declaration")
                { Assert.Equal(257, newRow["modifierInfo"]![0]!["operation"]!.GetValue<int>());
                    newRow["modifierInfo"]![0]!["operation"] = oldRow["modifierInfo"]![0]!["operation"]!.DeepClone(); }
                else
                {
                    var reference = newRow["dogmaEffects"]!.AsArray().Single(e =>
                        e!["effectID"]!.GetValue<int>() == 34)!;
                    Assert.False(reference["isDefault"]!.GetValue<bool>());
                    reference["isDefault"] = true;
                }
                SkillJson.Equal(oldRow, newRow);
            }
        }
    }

    internal static JsonNode Read(string name) => JsonNode.Parse(File.ReadAllBytes(Path.Combine(
        StaticDataFixture.Root, "tests/NEngine.Integration.Tests/NativeFitting/SkillHostReference", name)))!;
}
