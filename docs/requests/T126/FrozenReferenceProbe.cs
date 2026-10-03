using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;

var root = Path.GetFullPath(args[0]);
var fixture = Path.Combine(root, "tests/fixtures/eve-static-data");
var manifest = File.ReadAllBytes(Path.Combine(fixture, "manifest.json"));
using var metadata = JsonDocument.Parse(manifest);
var files = metadata.RootElement.GetProperty("files").EnumerateArray().Select(f =>
{
    var path = f.GetProperty("path").GetString()!;
    var bytes = File.ReadAllBytes(Path.Combine(fixture, "files", path));
    if (Convert.ToHexStringLower(SHA256.HashData(bytes)) != f.GetProperty("sha256").GetString())
        throw new InvalidOperationException(path);
    return new EveStaticDataFile(path, bytes);
}).ToArray();
var binding = new EveStaticDataBinding("eve-static-data-subset-v1",
    "d45e7547f6daba2a9d94707ac30d85b2e60b59c8", 3503375,
    "ae0c9a8f2b695f3d425fa32db3f6087e6c8e7094e016d9c7f78b147a30a182d2",
    Convert.ToHexStringLower(SHA256.HashData(manifest)));
var dataResult = EveStaticDataAdmission.Compile(manifest, files, binding);
if (dataResult.Error is not null) throw new InvalidOperationException(dataResult.Error.ToString());
var data = dataResult.Data!;
var tables = new SortedDictionary<string, SortedDictionary<int, string>>(StringComparer.Ordinal);
foreach (var file in files.Where(f => f.Path.EndsWith(".jsonl", StringComparison.Ordinal)))
{
    var table = Path.GetFileNameWithoutExtension(file.Path);
    if (table == "attributes") table = "dogmaAttributes";
    if (!tables.TryGetValue(table, out var rows)) tables.Add(table, rows = []);
    using var reader = new StringReader(Encoding.UTF8.GetString(file.Bytes.Span));
    while (reader.ReadLine() is { } line)
    {
        if (string.IsNullOrWhiteSpace(line)) continue;
        var node = JsonNode.Parse(line)!;
        var id = node["_key"]!.GetValue<int>();
        if (rows.TryGetValue(id, out var existing))
        {
            if (!JsonNode.DeepEquals(JsonNode.Parse(existing), node)) throw new InvalidOperationException(line);
        }
        else rows.Add(id, line);
    }
}
var directory = Path.Combine(root, ".tools", "T126-reference-probe");
Directory.CreateDirectory(directory);
var archive = Path.Combine(directory, "fixture.zip");
using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create))
    foreach (var (table, rows) in tables)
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
    Format = "jsonl-zip", SourceUrl = "https://example.invalid/t126-original-files",
    ReleaseMetadataUrl = "https://example.invalid/fixture", Bytes = new FileInfo(archive).Length,
    Sha256 = SdeCompiler.FileHash(archive), ZipEntries = read.Entries.Count,
    ExpandedBytes = read.Entries.Sum(e => e.Length), Sha256Provenance = "Test-only original T113 files.",
};
var output = Path.Combine(directory, "data");
SdeCompiler.Import(archive, source, output);
var store = new SdeStore(output);
var original = File.ReadAllBytes(Path.Combine(root,
    "tests/NEngine.Integration.Tests/Dogma/Fixtures/rifter-example-skills.request.json"));
var diagnostics = new List<object>();
foreach (var variant in new[] { "original", "active", "overheated" })
{
    var request = JsonNode.Parse(original)!.AsObject();
    if (variant != "original") foreach (var item in request["items"]!.AsArray()) item![variant] = true;
    var bytes = variant == "original" ? original : Encoding.UTF8.GetBytes(request.ToJsonString());
    var input = Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(bytes));
    var fitting = new EveFitting(store, useAnalysisCache: false);
    var analysis = fitting.Analyze(input);
    string? compileCode = null;
    DogmaGraph? exported = null;
    try { exported = fitting.Compile(input).ExportGraph().Graph; }
    catch (EngineException error) { compileCode = error.Code; }
    diagnostics.Add(new { variant, inputSha256 = Convert.ToHexStringLower(SHA256.HashData(bytes)),
        analysis.StaticCoverageComplete, analysis.Errors, analysis.Warnings, compileCode,
        coverage = analysis.Coverage, semanticBindings = analysis.SemanticBindings,
        nativeDefinitions = data.Attributes.Count, exportedDefinitions = exported?.Definitions.Count,
        missingDefinitions = exported is null ? null
            : data.Attributes.Select(a => a.Record.Id).Except(exported.Definitions.Keys).ToArray() });
}
var proof = Path.Combine(root, ".tools", "T126-reference-probe.json");
File.WriteAllText(proof, JsonSerializer.Serialize(diagnostics, new JsonSerializerOptions { WriteIndented = true }),
    new UTF8Encoding(false));
Console.WriteLine(proof);
