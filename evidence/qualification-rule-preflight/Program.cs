using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;

var root = Path.GetFullPath(args[0]);
var output = Path.Combine(root, ".tools/qualification-rule-preflight", args[1]);
Directory.CreateDirectory(output);
var originalDirectory = Path.Combine(root, "tests/fixtures/eve-static-data");
var manifestPath = Path.Combine(originalDirectory, "manifest.json");
var manifest = JsonNode.Parse(File.ReadAllBytes(manifestPath))!.AsObject();
var originalFiles = new Dictionary<string, string>();
foreach (var file in manifest["files"]!.AsArray())
{
    var path = file!["path"]!.GetValue<string>();
    var actual = Hash(Path.Combine(originalDirectory, "files", path));
    if (actual != file["sha256"]!.GetValue<string>()) throw new InvalidOperationException(path);
    originalFiles.Add(path, actual);
}
var inputPath = Path.Combine(root, "tests/NEngine.Integration.Tests/Dogma/Fixtures",
    "rifter-example-skills.request.json");
var input = File.ReadAllBytes(inputPath);
var options = new JsonSerializerOptions { WriteIndented = true };
var testDirectory = Path.Combine(root, "tests/NEngine.Integration.Tests/bin/Release/net10.0");
AssemblyLoadContext.Default.Resolving += (_, name) =>
{
    var file = Path.Combine(testDirectory, name.Name + ".dll");
    return File.Exists(file) ? AssemblyLoadContext.Default.LoadFromAssemblyPath(file) : null;
};
var assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(testDirectory,
    "NEngine.Integration.Tests.dll"));
var fixtureType = assembly.GetType("NEngine.Integration.Tests.NativeFitting.Input.InstanceFixture")!;
var flags = BindingFlags.Instance | BindingFlags.NonPublic;
var cases = new[]
{
    (Id: "cpu-negative", Cpu: (double?)-100, Pg: (double?)null, CpuUnit: (int?)null, PgUnit: (int?)null),
    (Id: "pg-negative", Cpu: (double?)null, Pg: (double?)-100, CpuUnit: (int?)null, PgUnit: (int?)null),
    (Id: "cpu-unit", Cpu: (double?)null, Pg: (double?)null, CpuUnit: (int?)107, PgUnit: (int?)null),
    (Id: "pg-unit", Cpu: (double?)null, Pg: (double?)null, CpuUnit: (int?)null, PgUnit: (int?)106),
    (Id: "cpu-exceeded-pg-unit", Cpu: (double?)200, Pg: (double?)null, CpuUnit: (int?)null, PgUnit: (int?)106),
    (Id: "cpu-negative-pg-unit", Cpu: (double?)-100, Pg: (double?)null, CpuUnit: (int?)null, PgUnit: (int?)106),
};
var outcomes = new List<object>();
foreach (var candidate in cases)
{
    var directory = Path.Combine(output, candidate.Id);
    Directory.CreateDirectory(directory);
    File.WriteAllBytes(Path.Combine(directory, "input.json"), input);
    var fixture = Activator.CreateInstance(fixtureType)!;
    var original = fixtureType.GetProperty("Original", flags)!.GetValue(fixture)!;
    var originalType = original.GetType();
    var content = (Dictionary<string, byte[]>)originalType.GetProperty("Content", flags)!.GetValue(original)!;
    var changes = new List<object>();
    Change("typeDogma", 587, row =>
    {
        foreach (var attribute in row["dogmaAttributes"]!.AsArray())
        {
            var id = attribute!["attributeID"]!.GetValue<int>();
            if (id == 49 && candidate.Cpu is double cpu) attribute["value"] = cpu;
            if (id == 15 && candidate.Pg is double pg) attribute["value"] = pg;
        }
    }, candidate.Cpu.HasValue || candidate.Pg.HasValue);
    Change("dogmaAttributes", 49, row => row["unitID"] = candidate.CpuUnit, candidate.CpuUnit.HasValue);
    Change("dogmaAttributes", 15, row => row["unitID"] = candidate.PgUnit, candidate.PgUnit.HasValue);
    originalType.GetMethod("Seal", flags)!.Invoke(original, [true]);
    var admission = originalType.GetMethod("Compile", flags)!.Invoke(original, null)!;
    var admissionType = admission.GetType();
    var admitted = (bool)admissionType.GetProperty("Succeeded")!.GetValue(admission)!;
    var admissionError = admissionType.GetProperty("Error")!.GetValue(admission);
    var derivedFiles = new List<object>();
    foreach (var (relative, bytes) in content)
    {
        var absolute = Path.Combine(directory, "files", relative);
        Directory.CreateDirectory(Path.GetDirectoryName(absolute)!);
        File.WriteAllBytes(absolute, bytes);
        derivedFiles.Add(new { Path = relative, Sha256 = Hash(absolute),
            SourceSha256 = originalFiles[relative], Changed = Hash(absolute) != originalFiles[relative] });
    }
    var derivedManifest = (byte[])originalType.GetProperty("ManifestBytes", flags)!.GetValue(original)!;
    File.WriteAllBytes(Path.Combine(directory, "manifest.json"), derivedManifest);
    File.WriteAllText(Path.Combine(directory, "ALTERED-CONTROL.json"), JsonSerializer.Serialize(new
    {
        Label = "ALTERED CONTROL - not the sealed source dataset", OriginalManifestSha256 = Hash(manifestPath),
        DerivedManifestSha256 = Hash(Path.Combine(directory, "manifest.json")), Changes = changes,
        Files = derivedFiles, T113AdmissionSucceeded = admitted, T113AdmissionError = admissionError,
        Note = "Only indicated source fields changed; provenance hashes/manifest recomputed for control bytes."
    }, options));
    var store = (SdeStore)fixtureType.GetMethod("Store", flags)!.Invoke(fixture,
        [Path.Combine(directory, "store")])!;
    var engine = new EveFitting(store, useAnalysisCache: false);
    object? analysis = null; object? failure = null;
    try
    {
        var actual = engine.Analyze(Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(input)));
        analysis = new { actual.StaticCoverageComplete, actual.Errors, actual.Warnings, actual.Resources,
            ResourceBits = actual.Resources.Select(r => new { r.Id,
                Used = BitConverter.DoubleToInt64Bits(r.Used).ToString("x16"),
                Capacity = BitConverter.DoubleToInt64Bits(r.Capacity).ToString("x16") }).ToArray() };
    }
    catch (EngineException e) { failure = new { e.Code, e.Message, e.Details }; }
    var sourceReads = new[] { 49, 15 }.Select(id => new { Attribute = id,
        Value = store.Attribute(587, id), Bits = BitConverter.DoubleToInt64Bits(store.Attribute(587, id).Value)
            .ToString("x16") }).ToArray();
    var outcome = new { candidate.Id, T113AdmissionSucceeded = admitted, T113AdmissionError = admissionError,
        Changes = changes, SourceReads = sourceReads, Analysis = analysis, AnalyzeFailure = failure,
        DerivedStoreSource = store.Manifest.Source };
    outcomes.Add(outcome);
    Console.WriteLine(JsonSerializer.Serialize(outcome));
    File.WriteAllText(Path.Combine(directory, "result.json"), JsonSerializer.Serialize(outcome, options));

    void Change(string table, int id, Action<JsonObject> edit, bool enabled)
    {
        if (!enabled) return;
        var count = 0;
        foreach (var relative in content.Keys.ToArray())
        {
            if (Path.GetFileNameWithoutExtension(relative) != table) continue;
            var lines = Encoding.UTF8.GetString(content[relative]).Split('\n');
            var changed = false;
            for (var i = 0; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var row = JsonNode.Parse(lines[i])!.AsObject();
                if (row["_key"]!.GetValue<int>() != id) continue;
                var before = row.DeepClone(); edit(row);
                changes.Add(new { File = relative, Line = i + 1, Table = table, Id = id,
                    OriginalRecord = before, AlteredRecord = row.DeepClone() });
                lines[i] = row.ToJsonString(); changed = true; count++;
            }
            if (changed) content[relative] = Encoding.UTF8.GetBytes(string.Join('\n', lines));
        }
        if (count == 0) throw new InvalidOperationException("Source control absent: " + table + "/" + id);
    }
}
var originalsUnchanged = originalFiles.All(p => Hash(Path.Combine(originalDirectory, "files", p.Key)) == p.Value);
if (!originalsUnchanged) throw new InvalidOperationException("Original dataset changed.");
var sourceFile = Path.Combine(root, "oracle/raw/src/src/NEngine.Core/Dogma/EveFitting.cs");
File.WriteAllText(Path.Combine(output, "results.json"), JsonSerializer.Serialize(new
{
    Label = "ALTERED CONTROL", FrozenCommit = "d45e7547f6daba2a9d94707ac30d85b2e60b59c8",
    RawCoreSha256 = Hash(Path.Combine(root, "oracle/raw/bin/NEngine.Core.dll")),
    LoadedCore = typeof(EveFitting).Assembly.Location, LoadedCoreSha256 = Hash(typeof(EveFitting).Assembly.Location),
    FixtureAssemblySha256 = Hash(assembly.Location), FrozenSource = sourceFile, FrozenSourceSha256 = Hash(sourceFile),
    SourceWindow = "847-863", OriginalManifestSha256 = Hash(manifestPath), OriginalFiles = originalFiles,
    OriginalsUnchanged = originalsUnchanged, OriginalInput = inputPath, InputSha256 = Hash(inputPath),
    Outcomes = outcomes
}, options));
static string Hash(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
