using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;

var root = Path.GetFullPath(args[0]);
var observedMain = args[1];
var output = Path.Combine(root, ".tools/installation-marker-preflight/round1");
if (Directory.Exists(output)) throw new InvalidOperationException("Preserve existing probe round.");
Directory.CreateDirectory(output);
var options = new JsonSerializerOptions { WriteIndented = true };
var original = Path.Combine(root, "tests/fixtures/eve-static-data");
var manifestPath = Path.Combine(original, "manifest.json");
var manifest = JsonNode.Parse(File.ReadAllBytes(manifestPath))!.AsObject();
var files = new List<object>();
var tables = new SortedDictionary<string, SortedDictionary<int, string>>(StringComparer.Ordinal);
var sources = new List<object>();
foreach (var file in manifest["files"]!.AsArray())
{
    var relative = file!["path"]!.GetValue<string>();
    var absolute = Path.Combine(original, "files", relative);
    if (Hash(absolute) != file["sha256"]!.GetValue<string>())
        throw new InvalidOperationException("Frozen file hash mismatch: " + relative);
    files.Add(new { Path = relative, Sha256 = Hash(absolute), Bytes = new FileInfo(absolute).Length });
    if (!relative.EndsWith(".jsonl", StringComparison.Ordinal)) continue;
    var table = Path.GetFileNameWithoutExtension(relative);
    if (table == "attributes") table = "dogmaAttributes";
    if (!tables.TryGetValue(table, out var rows)) tables.Add(table, rows = []);
    var number = 0;
    foreach (var line in File.ReadLines(absolute))
    {
        number++;
        if (string.IsNullOrWhiteSpace(line)) continue;
        var row = JsonNode.Parse(line)!.AsObject();
        var key = row["_key"]!.GetValue<int>();
        if (rows.TryGetValue(key, out var old))
        {
            if (!JsonNode.DeepEquals(JsonNode.Parse(old), row))
                throw new InvalidOperationException("Different duplicate row.");
        }
        else rows.Add(key, line);
        if (table == "typeDogma" && key == 484 || table == "dogmaEffects" && key is 12 or 13
            || table == "types" && key == 484)
            sources.Add(new { Table = table, Id = key, File = relative, Line = number, Record = row });
    }
}
var requestPath = Path.Combine(root,
    "tests/NEngine.Integration.Tests/Dogma/Fixtures/rifter-example-skills.request.json");
var inputBytes = File.ReadAllBytes(requestPath);
var before = JsonNode.Parse(tables["typeDogma"][484])!.AsObject();
var outcomes = new List<object>();
foreach (var control in new[] { "remove-marker12", "add-marker13" })
{
    var directory = Path.Combine(output, control);
    Directory.CreateDirectory(directory);
    var changed = before.DeepClone().AsObject();
    var effects = changed["dogmaEffects"]!.AsArray();
    if (effects.Count(e => e!["effectID"]!.GetValue<int>() == 12) != 1
        || effects.Any(e => e!["effectID"]!.GetValue<int>() == 13))
        throw new InvalidOperationException("Unexpected original marker metadata.");
    if (control == "remove-marker12")
        effects.Remove(effects.Single(e => e!["effectID"]!.GetValue<int>() == 12));
    else effects.Add(new JsonObject { ["effectID"] = 13, ["isDefault"] = false });
    var restore = changed.DeepClone().AsObject();
    restore["dogmaEffects"] = before["dogmaEffects"]!.DeepClone();
    if (!JsonNode.DeepEquals(restore, before)) throw new InvalidOperationException("Extra change.");
    var changedRows = new SortedDictionary<int, string>(tables["typeDogma"]);
    changedRows[484] = changed.ToJsonString();
    var changedTables = new SortedDictionary<string, SortedDictionary<int, string>>(tables,
        StringComparer.Ordinal) { ["typeDogma"] = changedRows };
    var archive = Path.Combine(directory, "fixture.control.zip");
    using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create))
        foreach (var (table, rows) in changedTables)
        {
            var entry = zip.CreateEntry(table + ".jsonl");
            entry.LastWriteTime = new DateTimeOffset(2026, 9, 10, 11, 9, 4, TimeSpan.Zero);
            using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
            foreach (var line in rows.Values) writer.WriteLine(line);
        }
    using var read = ZipFile.OpenRead(archive);
    var source = new SdeSourceLock
    {
        Dataset = "eve-online-sde", BuildNumber = 3503375, ReleaseDate = "2026-09-10T11:09:04Z",
        Format = "jsonl-zip", SourceUrl = "https://example.invalid/installation-marker-control/" + control,
        ReleaseMetadataUrl = "https://example.invalid/control", Bytes = new FileInfo(archive).Length,
        Sha256 = Hash(archive), ZipEntries = read.Entries.Count, ExpandedBytes = read.Entries.Sum(e => e.Length),
        Sha256Provenance = "ALTERED CONTROL: T113 originals with only type484 dogmaEffects changed: " + control,
    };
    var data = Path.Combine(directory, "data");
    SdeCompiler.Import(archive, source, data);
    var store = new SdeStore(data);
    var input = Path.Combine(directory, "rifter-original.input.json");
    File.WriteAllBytes(input, inputBytes);
    var request = Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(inputBytes));
    var engine = new EveFitting(store, useAnalysisCache: false);
    object? analysis = null;
    object? analyzeFailure = null;
    object? compiled = null;
    object? compileFailure = null;
    try
    {
        var actual = engine.Analyze(request);
        analysis = new { actual.StaticCoverageComplete, actual.Errors, actual.Warnings, actual.Resources,
            ResourceBits = actual.Resources.Select(r => new { r.Id,
                Used = BitConverter.DoubleToInt64Bits(r.Used).ToString("x16"),
                Capacity = BitConverter.DoubleToInt64Bits(r.Capacity).ToString("x16") }).ToArray() };
    }
    catch (EngineException e) { analyzeFailure = new { e.Code, e.Message, e.Details }; }
    try
    {
        var actual = engine.Compile(request);
        var snapshot = actual.ExportGraph();
        compiled = new { Accepted = true, snapshot.GraphHash, snapshot.FitHash,
            Modifiers = snapshot.Graph.Modifiers.Count, Items = snapshot.Graph.Items.Count };
    }
    catch (EngineException e) { compileFailure = new { e.Code, e.Message, e.Details }; }
    var provenance = new
    {
        Format = "installation-marker-control-v1", IsAlteredControl = true, Control = control,
        OriginalManifest = manifestPath, OriginalManifestSha256 = Hash(manifestPath), OriginalFiles = files,
        SourceRecords = sources, ChangedRecord = changed, PreservesAllOtherRecordFields = true,
        Input = input, InputSha256 = Hash(input), Archive = archive, ArchiveSha256 = Hash(archive),
        DerivedStoreManifest = store.Manifest,
        DerivedManifestSha256 = Hash(Path.Combine(data, "manifest.json")),
        DerivedIndexSha256 = Hash(Path.Combine(data, "index.json")),
        DataFiles = Directory.GetFiles(data).Order(StringComparer.Ordinal)
            .Select(p => new { Path = p, Sha256 = Hash(p), Bytes = new FileInfo(p).Length }).ToArray(),
    };
    var controlManifest = Path.Combine(directory, "control-manifest.json");
    File.WriteAllText(controlManifest, JsonSerializer.Serialize(provenance, options));
    var outcome = new { Id = control, Input = input, InputSha256 = Hash(input),
        ControlManifest = controlManifest, ControlManifestSha256 = Hash(controlManifest),
        Analysis = analysis, AnalyzeFailure = analyzeFailure, Compile = compiled, CompileFailure = compileFailure };
    outcomes.Add(outcome);
    Console.WriteLine(JsonSerializer.Serialize(outcome));
}
var reused = new List<object>();
foreach (var (file, ids) in new[]
{
    (".tools/ordinary-qualification-preflight/round2/results.json",
        new[] { "rifter-conflict", "rifter-offline-conflict" }),
    (".tools/rig-qualification-preflight/round1/results.json", new[] { "rifter-rig31680-offline" }),
})
{
    var path = Path.Combine(root, file);
    var result = JsonNode.Parse(File.ReadAllBytes(path))!.AsObject();
    foreach (var id in ids)
    {
        var outcome = result["Outcomes"]!.AsArray().Single(o => o!["Id"]!.GetValue<string>() == id)!;
        var input = outcome["Input"]!.GetValue<string>();
        if (Hash(input) != outcome["InputSha256"]!.GetValue<string>())
            throw new InvalidOperationException("Reused input hash mismatch.");
        reused.Add(new { SourceResults = path, SourceResultsSha256 = Hash(path),
            ReusedWithoutExecution = true, Outcome = outcome });
    }
}
var raw = Path.Combine(root, "oracle/raw/bin/NEngine.Core.dll");
var loaded = typeof(EveFitting).Assembly.Location;
if (Hash(raw) != Hash(loaded)) throw new InvalidOperationException("Loaded raw DLL mismatch.");
var final = new
{
    ObservedMain = observedMain, FrozenCommit = manifest["sourceCommit"]!.GetValue<string>(),
    RawCore = raw, RawCoreSha256 = Hash(raw), LoadedCore = loaded, LoadedCoreSha256 = Hash(loaded),
    Manifest = manifestPath, ManifestSha256 = Hash(manifestPath),
    Source = Path.Combine(root, "oracle/raw/src/src/NEngine.Core/Dogma/EveFitting.cs"),
    SourceSha256 = Hash(Path.Combine(root, "oracle/raw/src/src/NEngine.Core/Dogma/EveFitting.cs")),
    InputSource = requestPath, InputSourceSha256 = Hash(requestPath),
    Probe = Path.Combine(root, ".tools/installation-marker-preflight/Program.cs"),
    ProbeSha256 = Hash(Path.Combine(root, ".tools/installation-marker-preflight/Program.cs")),
    Outcomes = outcomes, ReusedEvidence = reused,
};
File.WriteAllText(Path.Combine(output, "results.json"), JsonSerializer.Serialize(final, options));
static string Hash(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
