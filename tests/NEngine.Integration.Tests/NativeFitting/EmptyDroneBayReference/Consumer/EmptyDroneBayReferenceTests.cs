using System.IO.Compression;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;
using Xunit.Sdk;

namespace NEngine.Integration.Tests.NativeFitting.EmptyDroneBayReference;

public sealed class EmptyDroneBayReferenceTests
{
    [Theory]
    [InlineData("natural")]
    [InlineData("range-upper")]
    [InlineData("range-over")]
    [InlineData("count-intmax")]
    [InlineData("count-intmax-plus-one")]
    [InlineData("final-zero")]
    [InlineData("final-minus-zero")]
    [InlineData("final-negative")]
    [InlineData("count-over-final-negative")]
    public void Fixed_control_bytes_reach_both_real_admission_gates(string id)
    {
        var c = BayCases.All.Single(c => c.Id == id);
        var helper = new InstanceFixture();
        var changes = BayCases.Apply(helper.Original, c);
        var data = helper.Original.Compile();
        Assert.Null(data.Error); Assert.NotNull(data.Data);
        var input = BayCases.Input();
        var result = EveFitInstanceAdmission.Compile(input, data.Data);
        Assert.Null(result.Error); Assert.NotNull(result.Plan);
        Assert.Equal(BayCases.InputHash, result.Plan.InputSha256);
        Assert.Equal(31, result.Plan.Data.Files.Count);
        Assert.Equal(1126, result.Plan.Definitions.Count);
        Assert.All(changes, change =>
        {
            Assert.Equal(1, change!["OldOccurrenceCount"]!.GetValue<int>());
            Assert.Equal(1, change["NewOccurrenceCount"]!.GetValue<int>());
        });
    }

    [Fact]
    public void Complete_approved_history_and_seven_real_source_pairs_are_intact()
    {
        var manifest = BayApproved.Verify(BayApproved.Bundle);
        var identity = manifest["identity"]!.AsObject();
        var runtime = identity["runtime"]!.AsArray();
        Assert.Equal(14, runtime.Count);
        var output = Scratch("pdb");
        var proofs = new List<object>();
        foreach (var entry in runtime.Where(e => e!["slot"]!.GetValue<string>().EndsWith(".dll",
                     StringComparison.Ordinal)))
        {
            var slot = entry!["slot"]!.GetValue<string>()[..^4];
            var dll = Path.Combine(BayApproved.Bundle, "runtime", entry["path"]!.GetValue<string>());
            proofs.Add(BayPdb.Proof(Path.Combine(BayApproved.Bundle, "inputs"), dll, slot, identity, output));
        }
        Assert.Equal(7, proofs.Count);
        foreach (var name in new[] { "runtime-before.json", "runtime-after.json" })
        {
            var saved = BayApproved.Read("observations/" + name);
            Assert.Equal(7, saved["Pairs"]!.AsArray().Count);
            var assemblies = saved["LoadedAssemblies"]!.AsArray();
            Assert.NotEmpty(assemblies);
            Assert.Contains(assemblies, a => a!["FullName"]!.GetValue<string>().StartsWith("xunit.v3.assert,",
                StringComparison.Ordinal) && !a["Framework"]!.GetValue<bool>());
            Assert.False(saved["AssertionAssembly"]!["PdbPresent"]!.GetValue<bool>());
            Assert.Empty(saved["NativeAssets"]!.AsArray());
        }
    }

    [Fact]
    public void All_nine_real_dual_entry_objects_admission_control_sources_and_stores_match_original_bytes()
    {
        BayApproved.Verify(BayApproved.Bundle);
        var output = Scratch("rerun");
        BayCapture.Run(Path.Combine(output, "cases"));
        var expected = Path.Combine(BayApproved.Bundle, "observations/cases");
        var actual = Path.Combine(output, "cases");
        var names = Directory.GetFiles(expected, "*", SearchOption.AllDirectories)
            .Select(p => Path.GetRelativePath(expected, p)).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(names, Directory.GetFiles(actual, "*", SearchOption.AllDirectories)
            .Select(p => Path.GetRelativePath(actual, p)).Order(StringComparer.Ordinal));
        foreach (var name in names)
        {
            var original = Bytes(Path.Combine(expected, name));
            var rerun = Bytes(Path.Combine(actual, name));
            Assert.True(original.SequenceEqual(rerun), name);
            if (name.EndsWith("observed.json", StringComparison.Ordinal))
                BayJson.Equal(JsonNode.Parse(original), JsonNode.Parse(rerun), name);
        }
        foreach (var c in BayCases.All)
            BayShape.Verify(c, BayApproved.Read("observations/cases/" + c.Id + "/observed.json"));
    }

    [Theory]
    [InlineData("field")]
    [InlineData("null")]
    [InlineData("bits")]
    [InlineData("negative-zero")]
    [InlineData("array")]
    [InlineData("keys")]
    [InlineData("message")]
    [InlineData("source-field")]
    [InlineData("source-occurrence")]
    public void Real_reference_mutations_are_rejected_without_relaxing_comparison(string kind)
    {
        var file = kind is "message" ? "range-over/observed.json"
            : kind is "source-field" or "source-occurrence" ? "final-minus-zero/control.json"
            : kind == "negative-zero" ? "final-minus-zero/observed.json" : "natural/observed.json";
        var expected = BayApproved.Read("observations/cases/" + file);
        var broken = expected.DeepClone().AsObject();
        switch (kind)
        {
            case "field": broken["Analysis"]!.AsObject().Remove("DroneBay"); break;
            case "null": broken["AnalyzeFailure"] = new JsonObject(); break;
            case "bits": broken["Analysis"]!["DroneBay"]!["ControlRangeMeters"] = "40d3880000000001"; break;
            case "negative-zero":
                broken["Analysis"]!["DroneBay"]!["ControlRangeMeters"] = "0000000000000000"; break;
            case "array":
                var resources = broken["Analysis"]!["Resources"]!.AsArray();
                var first = resources[0]; resources.RemoveAt(0); resources.Add(first); break;
            case "keys":
                var map = broken["Analysis"]!.AsObject();
                var value = map["DroneBay"]; map.Remove("DroneBay"); map.Insert(0, "DroneBay", value); break;
            case "message": broken["AnalyzeFailure"]!["Message"] = "changed original Message"; break;
            case "source-field": broken["Changes"]![0]!["Field"] = "minAttributeID"; break;
            case "source-occurrence": broken["Changes"]![0]!["Line"] = 0; break;
        }
        Assert.ThrowsAny<XunitException>(() => BayJson.Equal(expected, broken, kind));
    }

    [Fact]
    public void Historical_capture_Dll_mismatched_with_real_oracle_Pdb_is_rejected()
    {
        var manifest = BayApproved.Verify(BayApproved.Bundle);
        var identity = manifest["identity"]!.AsObject();
        string FileFor(string slot) => Path.Combine(BayApproved.Bundle, "runtime",
            identity["runtime"]!.AsArray().Single(e => e!["slot"]!.GetValue<string>() == slot)!["path"]!
                .GetValue<string>());
        var output = Scratch("mismatch");
        var dll = Path.Combine(output, "wrong.dll");
        File.Copy(FileFor("capture.dll"), dll);
        File.Copy(FileFor("raw-oracle.pdb"), Path.ChangeExtension(dll, ".pdb"));
        Assert.ThrowsAny<XunitException>(() => BayPdb.Proof(Path.Combine(BayApproved.Bundle, "inputs"), dll,
            "capture", identity, Path.Combine(output, "proof")));
    }

    private static byte[] Bytes(string path)
    {
        if (!path.EndsWith(".gz", StringComparison.Ordinal)) return File.ReadAllBytes(path);
        using var file = File.OpenRead(path);
        using var gzip = new GZipStream(file, CompressionMode.Decompress);
        using var output = new MemoryStream(); gzip.CopyTo(output); return output.ToArray();
    }

    private static string Scratch(string label)
    {
        var directory = Path.Combine(StaticDataFixture.Root, "docs/requests/T174/observations",
            "consumer-" + label + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }
}
