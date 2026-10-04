using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.ChargeReference;

public sealed class ChargeReferenceTests
{
    private static string DirectoryPath => Path.Combine(StaticDataFixture.Root,
        "tests/NEngine.Integration.Tests/NativeFitting/ChargeReference");
    public static IEnumerable<object[]> Cases => ChargeCases.All.Append(ChargeCases.Alternate)
        .Select(c => new object[] { c.Id });

    [Theory]
    [MemberData(nameof(Cases))]
    public void Frozen_public_pair_checks_preserve_complete_diagnostics_and_admission_boundaries(string id)
    {
        var c = ChargeCases.All.Append(ChargeCases.Alternate).Single(c => c.Id == id);
        var changes = new JsonArray();
        var files = ChargeCases.Files(c, changes);
        var request = ChargeCases.Request(c);
        files.Seal();
        var data = files.Compile();
        var instance = data.Data is null ? null :
            EveFitInstanceAdmission.Compile(InstanceFixture.Bytes(request), data.Data);
        var control = JsonSerializer.SerializeToNode(ChargeCapture.Control(c, files, request, changes,
            data.Error, instance?.Error, instance?.Plan), CalibrationCapture.Options)!.AsObject();
        control.Remove("Files");
        var alternate = id == ChargeCases.Alternate.Id;
        Equal(alternate ? Read("alternate.json")["Control"] : Read("controls.json")[id],
            control, id + "/control");
        JsonNode actual;
        if (id == "explicit-last-group")
        {
            Assert.Null(data.Data); Assert.NotNull(data.Error); Assert.Null(instance);
            actual = JsonSerializer.SerializeToNode(new
            {
                Analysis = (object?)null, AnalyzeFailure = (object?)null, T113Failure = data.Error,
                T114Failure = (object?)null, PublicAnalyzeExecuted = false,
            }, CalibrationCapture.Options)!;
        }
        else
        {
            Assert.Null(data.Error); Assert.NotNull(data.Data);
            Assert.NotNull(instance); Assert.Null(instance.Error); Assert.NotNull(instance.Plan);
            using var fixture = new EffectFixture(files, request);
            actual = ChargeCapture.Observe(fixture, request, out var full);
            var complete = JsonNode.Parse(full)!;
            Equal(complete["AnalyzeFailure"], actual["AnalyzeFailure"], id + "/full-failure");
            if (complete["Analysis"] is { } analysis)
            {
                Equal(analysis["Errors"], actual["Analysis"]!["Errors"], id + "/all-errors");
                Equal(analysis["Warnings"], actual["Analysis"]!["Warnings"], id + "/all-warnings");
                Equal(analysis["Resources"], actual["Analysis"]!["Resources"], id + "/all-resources");
            }
            else Assert.Null(actual["Analysis"]);
            Assert.Equal(EveFitPendingStatus.Pending, fixture.Plan.ChargeCompatibility);
        }
        Equal(alternate ? Read("alternate.json")["Actual"] : Read("expected.json")[id], actual, id);
    }

    [Theory]
    [InlineData("rifter-original")]
    [InlineData("rifter-cross")]
    public void Compile_qualification_is_observed_independently(string id)
    {
        var c = ChargeCases.All.Single(c => c.Id == id);
        var request = ChargeCases.Request(c);
        using var fixture = new EffectFixture(ChargeCases.Files(c, []), request);
        Equal(Read("expected.json")["Compile"]![id], ChargeCapture.Compile(fixture, request), id + "/compile");
    }

    [Fact]
    public void Reference_identity_and_all_original_files_remain_exact()
    {
        var identity = Read("identity.json");
        Assert.Equal(StaticDataFixture.Commit, identity["FrozenCommit"]!.GetValue<string>());
        Assert.Equal(identity["RawCoreSha256"]!.GetValue<string>(), Hash(typeof(EveFitting).Assembly.Location));
        Assert.Equal(identity["RawCoreSha256"]!.GetValue<string>(),
            Hash(Path.Combine(StaticDataFixture.Root, "oracle/raw/bin/NEngine.Core.dll")));
        foreach (var source in identity["Sources"]!.AsArray())
            Assert.Equal(source!["Sha256"]!.GetValue<string>(), Hash(Path.Combine(StaticDataFixture.Root,
                "oracle/raw/src/src/NEngine.Core", source["Path"]!.GetValue<string>())));
        var original = new StaticDataFixture();
        Assert.Equal(identity["OriginalManifestSha256"]!.GetValue<string>(),
            StaticDataFixture.Hash(original.ManifestBytes));
        foreach (var file in original.Manifest["files"]!.AsArray())
        {
            var bytes = File.ReadAllBytes(Path.Combine(StaticDataFixture.DirectoryPath,
                "files", file!["path"]!.GetValue<string>()));
            Assert.Equal(file["sha256"]!.GetValue<string>(), StaticDataFixture.Hash(bytes));
            Assert.Equal(file["gitBlob"]!.GetValue<string>(), StaticDataFixture.Blob(bytes));
            Assert.Equal(file["bytes"]!.GetValue<int>(), bytes.Length);
        }
    }

    private static string Hash(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
    private static JsonObject Read(string file)
        => JsonNode.Parse(File.ReadAllBytes(Path.Combine(DirectoryPath, file)))!.AsObject();

    // Exact fields, array order, nulls, source identities and hexadecimal IEEE-754 values, no tolerance.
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
