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
var output = Path.Combine(root, ".tools/rig-qualification-preflight", args[1]);
Directory.CreateDirectory(output);
var original = Path.Combine(root, "tests/fixtures/eve-static-data");
var manifestPath = Path.Combine(original, "manifest.json");
var manifest = JsonNode.Parse(File.ReadAllBytes(manifestPath))!.AsObject();
var options = new JsonSerializerOptions { WriteIndented = true };
var files = new List<object>();
var records = new List<(string Table, int Id, JsonObject Record, string File, int Line)>();
foreach (var file in manifest["files"]!.AsArray())
{
    var relative = file!["path"]!.GetValue<string>();
    var absolute = Path.Combine(original, "files", relative);
    var bytes = File.ReadAllBytes(absolute);
    var hash = Hash(absolute);
    var expected = file["sha256"]!.GetValue<string>();
    if (hash != expected) throw new InvalidOperationException("Original file hash changed: " + relative);
    files.Add(new { Path = relative, Bytes = bytes.Length, Sha256 = hash });
    var table = Path.GetFileNameWithoutExtension(relative);
    if (table is not ("typeDogma" or "dogmaAttributes" or "types" or "groups")) continue;
    var line = 0;
    foreach (var text in File.ReadLines(absolute))
    {
        line++;
        if (string.IsNullOrWhiteSpace(text)) continue;
        var record = JsonNode.Parse(text)!.AsObject();
        records.Add((table, record["_key"]!.GetValue<int>(), record, relative, line));
    }
}
var rigDogma = records.Where(r => r.Table == "typeDogma" && r.Record["dogmaEffects"] is JsonArray effects
    && effects.Any(e => e!["effectID"]!.GetValue<int>() == 2663)).ToArray();
var rigIds = rigDogma.Select(r => r.Id).ToHashSet();
var rigTypes = records.Where(r => r.Table == "types" && rigIds.Contains(r.Id)).ToArray();
var rigGroups = rigTypes.Select(r => r.Record["groupID"]!.GetValue<int>()).ToHashSet();
var relevant = records.Where(r => r.Table == "typeDogma" && (rigIds.Contains(r.Id) || r.Id is 587 or 621)
    || r.Table == "dogmaAttributes" && r.Record["name"]?.GetValue<string>() == "rigSize"
    || r.Table == "types" && rigIds.Contains(r.Id)
    || r.Table == "groups" && rigGroups.Contains(r.Id)).Select(r => new
    { r.Table, r.Id, r.File, r.Line, r.Record }).ToArray();
File.WriteAllText(Path.Combine(output, "catalog.json"), JsonSerializer.Serialize(new
    { RigCount = rigIds.Count, Files = files, RelevantRecords = relevant }, options));
if (rigIds.Count == 0) { Console.WriteLine("No source-declared rig marker2663; no candidate rounds."); return; }
var testDirectory = Path.Combine(root, "tests/NEngine.Integration.Tests/bin/Release/net10.0");
AssemblyLoadContext.Default.Resolving += (_, name) =>
{
    var file = Path.Combine(testDirectory, name.Name + ".dll");
    return File.Exists(file) ? AssemblyLoadContext.Default.LoadFromAssemblyPath(file) : null;
};
var assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(testDirectory,
    "NEngine.Integration.Tests.dll"));
var fixtureType = assembly.GetType("NEngine.Integration.Tests.NativeFitting.Input.InstanceFixture")!;
var fixture = Activator.CreateInstance(fixtureType)!;
var store = (SdeStore)fixtureType.GetMethod("Store", BindingFlags.Instance | BindingFlags.NonPublic)!
    .Invoke(fixture, [Path.Combine(output, "store")])!;
var engine = new EveFitting(store, useAnalysisCache: false);
var cases = new List<(string Id, string Fixture, int? Rig, bool Online)>();
foreach (var name in new[] { "rifter-example-skills", "caracal-heavy-example-skills" })
{
    cases.Add((name + "-baseline", name, null, true));
    foreach (var id in rigIds.Order()) cases.Add((name + "-rig" + id + "-online", name, id, true));
}
cases.Add(("rifter-rig31680-offline", "rifter-example-skills", 31680, false));
var outcomes = new List<object>();
foreach (var candidate in cases)
{
    var input = JsonNode.Parse(File.ReadAllBytes(Path.Combine(root,
        "tests/NEngine.Integration.Tests/Dogma/Fixtures", candidate.Fixture + ".request.json")))!.AsObject();
    if (candidate.Rig is int rig)
        input["items"]!.AsArray().Add(new JsonObject { ["id"] = "rig1", ["typeId"] = rig,
            ["slotIndex"] = 0, ["online"] = candidate.Online, ["active"] = false, ["overheated"] = false });
    var trained = TrainRequired(input, store);
    var bytes = Encoding.UTF8.GetBytes(input.ToJsonString(options));
    var path = Path.Combine(output, candidate.Id + ".input.json");
    File.WriteAllBytes(path, bytes);
    var request = Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(bytes));
    object? analysis = null; object? analyzeFailure = null; object? compiled = null; object? compileFailure = null;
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
        var actual = engine.Compile(request); var snapshot = actual.ExportGraph();
        compiled = new { Accepted = true, snapshot.GraphHash, snapshot.FitHash,
            Modifiers = snapshot.Graph.Modifiers.Count, Items = snapshot.Graph.Items.Count };
    }
    catch (EngineException e) { compileFailure = new { e.Code, e.Message, e.Details }; }
    var outcome = new { candidate.Id, candidate.Fixture, RigType = candidate.Rig,
        candidate.Online, PrerequisitesRaised = trained, Input = path, InputSha256 = Hash(path),
        Analysis = analysis, AnalyzeFailure = analyzeFailure, Compile = compiled, CompileFailure = compileFailure };
    outcomes.Add(outcome);
    Console.WriteLine(JsonSerializer.Serialize(outcome));
}
File.WriteAllText(Path.Combine(output, "results.json"), JsonSerializer.Serialize(new
{
    FrozenCommit = "d45e7547f6daba2a9d94707ac30d85b2e60b59c8", Main = "dd2c67cfa47932ac1d60a200a84bc258f83fe67a",
    FixtureAssembly = assembly.Location, FixtureAssemblySha256 = Hash(assembly.Location),
    RawCore = Path.Combine(root, "oracle/raw/bin/NEngine.Core.dll"),
    RawCoreSha256 = Hash(Path.Combine(root, "oracle/raw/bin/NEngine.Core.dll")),
    LoadedCore = typeof(EveFitting).Assembly.Location, LoadedCoreSha256 = Hash(typeof(EveFitting).Assembly.Location),
    Manifest = manifestPath, ManifestSha256 = Hash(manifestPath), StoreSource = store.Manifest.Source,
    Outcomes = outcomes
}, options));
static string Hash(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
static SortedDictionary<int, int> TrainRequired(JsonObject input, SdeStore store)
{
    var skills = input["skills"]!.AsObject();
    var changes = new SortedDictionary<int, int>();
    var seen = new HashSet<int>();
    var pending = new Queue<int>();
    pending.Enqueue(input["shipTypeId"]!.GetValue<int>());
    foreach (var item in input["items"]!.AsArray())
    {
        pending.Enqueue(item!["typeId"]!.GetValue<int>());
        if (item["chargeTypeId"] is { } charge) pending.Enqueue(charge.GetValue<int>());
    }
    while (pending.TryDequeue(out var type))
    {
        if (!seen.Add(type)) continue;
        var values = store.ExplicitAttributes(type);
        foreach (var (attribute, levelAttribute) in new[] { (182, 277), (183, 278), (184, 279),
            (1285, 1286), (1289, 1287), (1290, 1288) })
        {
            if (!values.TryGetValue(attribute, out var number) || number == 0) continue;
            var id = (int)number; var level = (int)values[levelAttribute];
            var key = id.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var actual = skills[key]?.GetValue<int>() ?? 0;
            if (actual < level) { skills[key] = level; changes[id] = level; }
            pending.Enqueue(id);
        }
    }
    return changes;
}
