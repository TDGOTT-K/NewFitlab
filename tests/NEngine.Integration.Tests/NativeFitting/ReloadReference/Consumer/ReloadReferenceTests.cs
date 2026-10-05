using System.Text.Json.Nodes;
using System.IO.Compression;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.ReloadReference;

public sealed class ReloadReferenceTests
{
    [Fact]
    public void AllNinePublicResultsAndSourcesMatchCompleteApprovedHistory()
    {
        ReloadBundle.Verify();
        var cases = Path.Combine(ReloadBundle.DirectoryPath, "observations/cases");
        Assert.Equal(ReloadCases.All.Select(c => c.Id).Append("original").Order(StringComparer.Ordinal),
            Directory.GetDirectories(cases).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        foreach (var c in ReloadCases.All)
        {
            var changes = new JsonArray();
            var files = ReloadCases.Files(c, changes);
            var directory = Path.Combine(cases, c.Id);
            var input = ReloadCases.Input(c);
            Assert.Equal(input, File.ReadAllBytes(Path.Combine(directory, "input.json")));
            Assert.Equal(files.ManifestBytes, File.ReadAllBytes(Path.Combine(directory, "manifest.json")));
            foreach (var (path, bytes) in files.Content)
                Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(directory, "files", path)));
            var expectedControl = Read(directory, "control.json");
            HullJson.Equal(expectedControl["Changes"], changes, c.Id + "/all-source-changes");
            var data = files.Compile();
            Assert.Null(data.Error); Assert.NotNull(data.Data);
            var instance = EveFitInstanceAdmission.Compile(input, data.Data);
            Assert.Null(instance.Error); Assert.NotNull(instance.Plan);
            var admission = ReloadObservation.Node(new
            {
                T113Failure = data.Error, T114Failure = instance.Error,
                T113Admitted = data.Data is not null, T114Admitted = instance.Plan is not null,
                Data = data.Data, Plan = instance.Plan,
            });
            HullJson.Equal(Read(directory, "admission.json"), admission, c.Id + "/complete-admission");
            using var fixture = new WeaponFixture(files, input);
            HullJson.Equal(Read(directory, "fixture-plan.json"), ReloadObservation.Node(fixture.Plan),
                c.Id + "/full-plan");
            var actual = ReloadObservation.Observe(fixture, input);
            var expected = Read(directory, "observed.json");
            HullJson.Equal(expected, actual, c.Id + "/complete-public-results-and-sources");
            VerifyShape(c, actual);
            var scratch = Path.Combine(StaticDataFixture.Root, "artifacts/T160-consumer", Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(scratch);
                WeaponStore.Save(scratch, fixture.DirectoryPath, files);
                HullJson.Equal(Read(directory, "store-identity.json"), Read(scratch, "store-identity.json"),
                    c.Id + "/store-identity");
                EqualFiles(Path.Combine(directory, "store"), Path.Combine(scratch, "store"));
            }
            finally { Directory.Delete(scratch, recursive: true); }
        }
    }

    private static void VerifyShape(ReloadCase c, JsonObject result)
    {
        var code = c.Id switch
        {
            "caracal-capacity-zero" => "EVE_RELOAD_VOLUME",
            "caracal-capacity-below-charge" => "EVE_RELOAD_CAPACITY",
            "caracal-reload-negative" => "RELOAD_PROJECTION",
            "caracal-capacity-zero-reload-unit" => "EVE_UNIT",
            _ => null,
        };
        Assert.False(result["NoPlan"]!.GetValue<bool>());
        Assert.True(result["PublicAnalyzeExecuted"]!.GetValue<bool>());
        Assert.True(result["PublicCompileExecuted"]!.GetValue<bool>());
        if (code is not null)
        {
            Assert.Null(result["Analysis"]); Assert.Null(result["Compile"]);
            foreach (var name in new[] { "AnalyzeFailure", "CompileFailure" })
            {
                Assert.Equal(new[] { "Code", "Details", "Issues", "Message" },
                    result[name]!.AsObject().Select(p => p.Key).Order(StringComparer.Ordinal));
                Assert.Equal(code, result[name]!["Code"]!.GetValue<string>());
                Assert.Null(result[name]!["Details"]); Assert.Null(result[name]!["Issues"]);
            }
            return;
        }
        Assert.Null(result["AnalyzeFailure"]); Assert.Null(result["CompileFailure"]);
        Assert.Equal(80, result["Analysis"]!.AsObject().Count);
        Assert.Equal(new[] { "Analysis", "EvaluateBase", "ExportGraph", "FitHash", "GraphHash", "Source" },
            result["Compile"]!.AsObject().Select(p => p.Key).Order(StringComparer.Ordinal));
        var weapons = result["Analysis"]!["Weapons"]!.AsObject();
        Assert.Equal(c.Caracal ? 5 : 3, weapons.Count);
        foreach (var (_, weapon) in weapons)
        {
            if (c.Rate.HasValue || c.RemoveCapacity)
            {
                Assert.Null(weapon!["Reload"]);
                Assert.Equal(c.Rate.HasValue ? "ONE_CHARGE_PER_ACTIVATION_REQUIRED" : "EXPLICIT_VOLUME_REQUIRED",
                    weapon["ReloadUnsupportedReason"]!.GetValue<string>());
            }
            else
            {
                Assert.NotNull(weapon!["Reload"]); Assert.Null(weapon["ReloadUnsupportedReason"]);
                if (c.Volume.HasValue)
                    Assert.Equal(3, weapon["Reload"]!["MagazineCharges"]!.GetValue<int>());
            }
        }
    }

    private static JsonObject Read(string directory, string name)
    {
        var path = Path.Combine(directory, name);
        if (File.Exists(path)) return JsonNode.Parse(File.ReadAllBytes(path))!.AsObject();
        using var file = File.OpenRead(path + ".gz");
        using var gzip = new GZipStream(file, CompressionMode.Decompress);
        return JsonNode.Parse(gzip)!.AsObject();
    }

    private static void EqualFiles(string expected, string actual)
    {
        static string[] Files(string path) => Directory.GetFiles(path, "*", SearchOption.AllDirectories)
            .Select(p => Path.GetRelativePath(path, p)).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(Files(expected), Files(actual));
        foreach (var path in Files(expected))
            Assert.Equal(File.ReadAllBytes(Path.Combine(expected, path)),
                File.ReadAllBytes(Path.Combine(actual, path)));
    }
}
