using System.Text.Json.Nodes;
using System.IO.Compression;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.MixedTailReference;

public sealed class MixedTailReferenceTests
{
    [Fact]
    public void AllSixPublicResultsAndSourcesMatchCompleteApprovedHistory()
    {
        MixedTailBundle.Verify();
        var cases = Path.Combine(MixedTailBundle.DirectoryPath, "observations/cases");
        var original = new StaticDataFixture();
        Assert.Equal(original.ManifestBytes, File.ReadAllBytes(Path.Combine(cases, "original/manifest.json")));
        foreach (var (path, bytes) in original.Content)
            Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(cases, "original/files", path)));
        Assert.Equal(MixedTailCases.All.Select(c => c.Id).Append("original").Order(StringComparer.Ordinal),
            Directory.GetDirectories(cases).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        foreach (var c in MixedTailCases.All)
        {
            var changes = new JsonArray();
            var files = MixedTailCases.Files(c, changes);
            var directory = Path.Combine(cases, c.Id);
            var input = MixedTailCases.Input(c);
            Assert.Equal(input, File.ReadAllBytes(Path.Combine(directory, "input.json")));
            Assert.Equal(files.ManifestBytes, File.ReadAllBytes(Path.Combine(directory, "manifest.json")));
            foreach (var (path, bytes) in files.Content)
                Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(directory, "files", path)));
            using (var stream = File.OpenRead(Path.Combine(directory, "control.json")))
                MixedTailFullJson.Equal(stream, MixedTailControl(c, files, input, changes), c.Id + "/control");
            var data = files.Compile();
            Assert.Null(data.Error); Assert.NotNull(data.Data);
            var instance = EveFitInstanceAdmission.Compile(input, data.Data);
            Assert.Null(instance.Error); Assert.NotNull(instance.Plan);
            var admission = new
            {
                T113Failure = data.Error, T114Failure = instance.Error,
                T113Admitted = data.Data is not null, T114Admitted = instance.Plan is not null,
                Data = data.Data, Plan = instance.Plan,
            };
            MixedTailFullJson.Equal(Path.Combine(directory, "admission.json.gz"), admission);
            using var fixture = new WeaponFixture(files, input);
            MixedTailFullJson.Equal(Path.Combine(directory, "fixture-plan.json.gz"), fixture.Plan);
            var actual = MixedTailObservation.Observe(fixture, input);
            var expected = Read(directory, "observed.json");
            HullJson.Equal(expected, actual, c.Id + "/complete-public-results-and-sources");
            MixedTailShape.Verify(c, actual);
            using (var stream = File.OpenRead(Path.Combine(directory, "observed.json")))
                MixedTailFullJson.Equal(stream, actual, c.Id + "/all-original-json-bytes");
            var scratch = Path.Combine(StaticDataFixture.Root, "artifacts/T168-consumer", Guid.NewGuid().ToString("N"));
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

    private static object MixedTailControl(MixedTailCase c, StaticDataFixture files, byte[] input, JsonArray changes)
    {
        var original = new StaticDataFixture();
        return new
        {
            Case = c, Changes = changes,
            InputSha256 = StaticDataFixture.Hash(input),
            OriginalManifestSha256 = StaticDataFixture.Hash(original.ManifestBytes),
            DerivedManifestSha256 = StaticDataFixture.Hash(files.ManifestBytes),
            OriginalFiles = original.Manifest["files"], DerivedFiles = files.Manifest["files"],
        };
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
