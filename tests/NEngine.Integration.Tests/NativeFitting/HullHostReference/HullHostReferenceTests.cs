using System.Text;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.HullHostReference;

public sealed class HullHostReferenceTests
{
    public static IEnumerable<object[]> Cases => HullHostCases.All.Select(c => new object[] { c.Id });

    [Theory]
    [MemberData(nameof(Cases))]
    public void Complete_public_return_admission_carrier_and_sources_match_frozen_bytes(string id)
    {
        var c = HullHostCases.All.Single(c => c.Id == id);
        var actual = HullHostCapture.Observe(c);
        HullJson.Equal(Read(id + ".json"), actual, "$");
        var admitted = actual["Admission"]!["PlanPresent"]!.GetValue<bool>();
        var executed = actual["Actual"]!["PublicAnalyzeExecuted"]!.GetValue<bool>();
        Assert.Equal(executed && !admitted,
            actual["Actual"]!["IndependentPublicObservation"]!.GetValue<bool>());
        if (!admitted)
        {
            Assert.Null(actual["Sources"]); Assert.Null(actual["Actual"]!["PairSources"]);
            Assert.Null(actual["Control"]!["SourceManifestSha256"]);
            Assert.True(c.Independent || !executed);
            if (executed)
            {
                var carrier = actual["StoreCarrier"]!;
                Assert.True(carrier["Admission"]!["PlanPresent"]!.GetValue<bool>());
                Assert.False(carrier["PublicAnalyzeExecuted"]!.GetValue<bool>());
                HullJson.Equal(HullHostCases.Original(), carrier["Input"], "carrier/input");
                Assert.Equal(actual["Control"]!["DerivedManifestSha256"]!.GetValue<string>(),
                    carrier["Identity"]!["Binding"]!["ManifestSha256"]!.GetValue<string>());
                HullJson.Equal(actual["StoreIdentity"], carrier["StoreIdentity"], "carrier/store");
            }
        }
        else { Assert.NotNull(actual["Sources"]); Assert.Null(actual["StoreCarrier"]); }
        if (actual["Actual"]!["AnalyzeFailure"] is { } failure)
        {
            Assert.Null(actual["Actual"]!["Analysis"]);
            Assert.Equal(new[] { "Code", "Details", "Issues", "Message" },
                failure.AsObject().Select(p => p.Key).Order(StringComparer.Ordinal));
        }
    }

    [Fact]
    public void Original_files_request_manifest_raw_loaded_core_and_direct_source_identities_match()
        => HullJson.Equal(Read("identity.json"), HullHostCapture.Identity(), "identity");

    [Theory]
    [MemberData(nameof(Cases))]
    public void Candidate_changes_only_the_contract_request_fields_and_all_hull_source_occurrences(string id)
    {
        var c = HullHostCases.All.Single(c => c.Id == id);
        var original = HullHostCases.Original();
        var request = HullHostCases.Request(c);
        var items = request["items"]!.AsArray();
        if (id is "hull-bad-pair" or "source-pair-before" or "source-structure-before")
        { var gyro = items[0]!; items.RemoveAt(0); items.Add(gyro); }
        if (id is "hull-bad-pair" or "source-pair-before" or "source-pair-after")
        { Assert.Equal(209, items[0]!["chargeTypeId"]!.GetValue<int>()); items[0]!["chargeTypeId"] = 178; }
        if (id is "hull-state" or "source-diagnostics")
        {
            Assert.True(items[3]!["active"]!.GetValue<bool>());
            Assert.True(items[3]!["overheated"]!.GetValue<bool>());
            items[3]!["active"] = false; items[3]!["overheated"] = false;
        }
        if (id is "hull-skill" or "source-diagnostics")
        {
            Assert.False(request["skills"]!.AsObject().ContainsKey("3318"));
            var remaining = original["skills"]!.DeepClone().AsObject();
            Assert.True(remaining.Remove("3318"));
            HullJson.Equal(remaining, request["skills"], "other/skills");
            request["skills"] = original["skills"]!.DeepClone();
        }
        if (id is "hull-installation" or "source-diagnostics")
        {
            Assert.Equal(0, items[1]!["slotIndex"]!.GetValue<int>()); items[1]!["slotIndex"] = 1;
            HullJson.Equal(new JsonObject { ["id"] = "rig1", ["typeId"] = 31680,
                ["slotIndex"] = 0, ["online"] = false }, items[4], "rig");
            items.RemoveAt(4);
        }
        if (c.Independent)
        {
            Assert.False(items[0]!["online"]!.GetValue<bool>());
            Assert.True(items[0]!["active"]!.GetValue<bool>());
            items[0]!["online"] = true; items[0]!["active"] = false;
        }
        HullJson.Equal(original, request, "input");
        VerifyFiles(c);
    }

    private static void VerifyFiles(HullHostCase c)
    {
        var original = new StaticDataFixture();
        var changes = new JsonArray();
        var files = HullHostCases.Files(c, changes);
        HullCapture.CheckOriginals();
        foreach (var pair in original.Content.Where(p => !p.Key.EndsWith("provenance.json",
            StringComparison.Ordinal)))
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
                Assert.Equal("typeDogma", Path.GetFileNameWithoutExtension(pair.Key));
                Assert.Equal(520, newRow["_key"]!.GetValue<int>());
                HullJson.Equal(oldRow, change["OriginalRecord"], "original/row");
                HullJson.Equal(newRow, change["AlteredRecord"], "derived/row");
                var attributes = newRow["dogmaAttributes"]!.AsArray();
                HullJson.Equal(new JsonObject { ["attributeID"] = 1298, ["value"] = c.Group },
                    attributes.Last(), "hull/append");
                attributes.RemoveAt(attributes.Count - 1);
                HullJson.Equal(oldRow, newRow, "only/append");
            }
        }
        Assert.NotEmpty(changes);
    }

    internal static JsonNode Read(string name) => JsonNode.Parse(File.ReadAllBytes(Path.Combine(
        StaticDataFixture.Root, "tests/NEngine.Integration.Tests/NativeFitting/HullHostReference", name)))!;
}
