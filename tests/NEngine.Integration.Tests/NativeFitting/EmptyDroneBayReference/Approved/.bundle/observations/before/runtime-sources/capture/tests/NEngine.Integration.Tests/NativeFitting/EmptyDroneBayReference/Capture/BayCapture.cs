using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.EmptyDroneBayReference;

internal static class BayCapture
{
    internal static void Run(string output)
    {
        Assert.False(Directory.Exists(output));
        Directory.CreateDirectory(output);
        var original = new StaticDataFixture();
        Save(Path.Combine(output, "original"), original);
        foreach (var c in BayCases.All) Capture(c, Path.Combine(output, c.Id), original);
        Assert.Equal(31, original.Content.Count);
        foreach (var (path, bytes) in original.Content)
            Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(StaticDataFixture.DirectoryPath, "files", path)));
    }

    private static void Capture(BayCase c, string directory, StaticDataFixture original)
    {
        Directory.CreateDirectory(directory);
        var helper = new InstanceFixture();
        var files = helper.Original;
        var changes = BayCases.Apply(files, c);
        var input = BayCases.Input();
        Save(directory, files);
        File.WriteAllBytes(Path.Combine(directory, "input.json"), input);
        var admitted = files.Compile();
        Assert.Null(admitted.Error); Assert.NotNull(admitted.Data);
        var instances = EveFitInstanceAdmission.Compile(input, admitted.Data);
        Assert.Null(instances.Error); Assert.NotNull(instances.Plan);
        BayJson.Gzip(directory, "admission.json", new
        {
            T113Failure = admitted.Error, T114Failure = instances.Error, T113Admitted = true, T114Admitted = true,
            Data = admitted.Data, Plan = instances.Plan,
        });
        var plan = helper.Plan(input, admitted.Data);
        BayJson.Gzip(directory, "fixture-plan.json", plan);
        BayJson.Write(directory, "control.json", new
        {
            Case = c, Changes = changes, InputSha256 = StaticDataFixture.Hash(input),
            OriginalManifestSha256 = StaticDataFixture.Hash(original.ManifestBytes),
            DerivedManifestSha256 = StaticDataFixture.Hash(files.ManifestBytes),
            OriginalFiles = original.Manifest["files"], DerivedFiles = files.Manifest["files"],
        });
        var storeDirectory = Path.Combine(directory, "store");
        var store = helper.Store(storeDirectory);
        BayJson.Write(directory, "store-before.json", Index(storeDirectory));
        BayJson.Gzip(directory, "store-coverage.json", Coverage(files));
        var observed = BayJson.Node(BayObservation.Observe(store, input));
        BayJson.Write(directory, "observed.json", observed);
        BayJson.Write(directory, "store-after.json", Index(storeDirectory));
        Assert.Equal(File.ReadAllBytes(Path.Combine(directory, "store-before.json")),
            File.ReadAllBytes(Path.Combine(directory, "store-after.json")));
        BayShape.Verify(c, observed);
        BayJson.Write(directory, "artifact-index.json", Index(directory));
        Console.WriteLine(c.Id + ": Analyze=" + observed["AnalyzeFailure"]?.ToJsonString()
            + "; Compile=" + observed["CompileFailure"]?.ToJsonString());
    }

    private static object Coverage(StaticDataFixture files)
    {
        var records = new List<object>();
        var first = new Dictionary<(string Table, int Id), string>();
        foreach (var entry in files.Manifest["files"]!.AsArray())
        {
            var path = entry!["path"]!.GetValue<string>();
            if (!path.EndsWith(".jsonl", StringComparison.Ordinal)) continue;
            var table = Path.GetFileNameWithoutExtension(path);
            if (table == "attributes") table = "dogmaAttributes";
            var line = 0;
            foreach (var raw in StaticDataFixture.Lines(files.Content[path]))
            {
                line++;
                var row = JsonNode.Parse(raw)!;
                var id = row["_key"]!.GetValue<int>();
                var merged = first.TryAdd((table, id), path + ":" + line);
                records.Add(new { Table = table, Id = id, Path = path, Line = line, RawLine = raw,
                    Record = row, StoredFirst = merged, FirstOccurrence = first[(table, id)] });
            }
        }
        return new { Kind = "complete-store-source-inventory-not-read-trace", Records = records,
            UniqueRecords = first.Count };
    }

    private static void Save(string directory, StaticDataFixture files)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllBytes(Path.Combine(directory, "manifest.json"), files.ManifestBytes);
        Assert.Equal(31, files.Content.Count);
        foreach (var (path, bytes) in files.Content)
        {
            var target = Path.Combine(directory, "files", path);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllBytes(target, bytes);
        }
    }

    internal static object[] Index(string directory) => Directory.GetFiles(directory, "*", SearchOption.AllDirectories)
        .Order(StringComparer.Ordinal).Select(p => (object)new
        {
            Path = Path.GetRelativePath(directory, p).Replace('\\', '/'), Bytes = new FileInfo(p).Length,
            Sha256 = StaticDataFixture.Hash(File.ReadAllBytes(p)),
        }).ToArray();
}
