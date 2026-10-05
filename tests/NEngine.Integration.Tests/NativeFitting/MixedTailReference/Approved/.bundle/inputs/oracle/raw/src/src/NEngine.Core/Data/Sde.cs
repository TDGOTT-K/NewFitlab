using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace NEngine.Core.Data;

public sealed record SdeSourceLock
{
    public int SchemaVersion { get; init; } = 1;
    public required string Dataset { get; init; }
    public int BuildNumber { get; init; }
    public required string ReleaseDate { get; init; }
    public required string Format { get; init; }
    public required string SourceUrl { get; init; }
    public required string ReleaseMetadataUrl { get; init; }
    public long Bytes { get; init; }
    public required string Sha256 { get; init; }
    public required string Sha256Provenance { get; init; }
    public int ZipEntries { get; init; }
    public long ExpandedBytes { get; init; }
}
public sealed record SdeRecordSpan(long Offset, int Bytes, int Line);
public sealed record SdeTypeName(int Id, int GroupId, bool Published, string? En, string? Zh);
public sealed record SdeIndex(Dictionary<string, Dictionary<int, SdeRecordSpan>> Tables, List<SdeTypeName> Types);
public sealed record SdeTableInfo(int Records, long Bytes, string Sha256);
public sealed record SdeManifest(int SchemaVersion, string CompilerVersion, string Verification, SdeSourceLock Source,
    Dictionary<string, SdeTableInfo> Tables, string IndexSha256, string CoverageSha256, List<string> OmittedEntries);
public sealed record SdeSignature(string Function, string Domain, int? Operation);
public sealed record SdeEffectCoverage(int Id, string Name, int CategoryId, int ReferencedTypes, int PublishedTypes,
    IReadOnlyList<SdeSignature> Modifiers, string Status, IReadOnlyList<string> Reasons);
public sealed record SdeCoverage(int Effects, int EffectsWithoutModifiers, int ReferencedEffects,
    Dictionary<string, int> Functions, Dictionary<string, int> Domains, Dictionary<string, int> Operations,
    List<SdeEffectCoverage> Rows);
public sealed record SdeValue(int TypeId, int AttributeId, string Name, double Value, int? UnitId,
    string Origin, string SourceTable, int SourceLine, int BuildNumber);

/// <summary>Lossless record indexing of pinned official data; it does not admit any gameplay rule.</summary>
public static class SdeCompiler
{
    public const string Version = "sde-index-v3";
    public const string FighterVersion = "sde-index-v2";
    public const string LegacyVersion = "sde-index-v1";
    public static IReadOnlyList<string> LegacyTables { get; } = System.Array.AsReadOnly(new[] { "types", "typeDogma", "dogmaAttributes", "dogmaEffects", "dogmaUnits", "groups", "categories", "typeBonus", "metaGroups" });
    public static IReadOnlyList<string> FighterTables { get; } = System.Array.AsReadOnly(LegacyTables.Concat(new[]{"fighterAbilities","fighterAbilitiesByType"}).ToArray());
    public static IReadOnlyList<string> Tables { get; } = System.Array.AsReadOnly(FighterTables.Append("dynamicItemAttributes").ToArray());
    public static string FileHash(string path) { using var f = File.OpenRead(path); return Convert.ToHexStringLower(SHA256.HashData(f)); }

    public static SdeManifest Import(string archivePath, SdeSourceLock source, string outputDirectory)
    {
        if (source.SchemaVersion != 1 || source.Dataset != "eve-online-sde" || source.Format != "jsonl-zip"
            || source.BuildNumber <= 0 || source.Bytes is <= 0 or > 2_000_000_000 || source.ZipEntries is < 1 or > 256
            || source.ExpandedBytes is <= 0 or > 4_000_000_000 || source.Sha256 is null || source.Sha256.Length != 64
            || !DateTimeOffset.TryParse(source.ReleaseDate, System.Globalization.CultureInfo.InvariantCulture, out _))
            throw new EngineException("SDE_SOURCE_LOCK", "Unsupported or unbounded source lock.");
        var output = Path.GetFullPath(outputDirectory);
        if (Directory.Exists(output) || File.Exists(output)) throw new EngineException("OUTPUT_EXISTS", output);
        if (new FileInfo(archivePath).Length != source.Bytes || FileHash(archivePath) != source.Sha256)
            throw new EngineException("SDE_ARCHIVE_HASH", "Archive differs from the pinned release bytes.");
        using var zip = ZipFile.OpenRead(archivePath);
        if (zip.Entries.Count != source.ZipEntries || zip.Entries.Sum(e => e.Length) != source.ExpandedBytes
            || zip.Entries.Select(e => e.FullName).Distinct().Count() != zip.Entries.Count
            || zip.Entries.Any(e => e.FullName.Contains('/') || e.FullName.Contains('\\') || e.FullName.Contains("..")))
            throw new EngineException("SDE_ARCHIVE_LAYOUT", "Archive entries differ from the locked layout.");
        foreach (var table in Tables)
            if (zip.GetEntry(table + ".jsonl") is null) throw new EngineException("SDE_TABLE_MISSING", table);
        var parent = Path.GetDirectoryName(output)!; Directory.CreateDirectory(parent);
        var staging = Path.Combine(parent, Path.GetFileName(output) + ".import-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        try
        {
            var indices = new Dictionary<string, Dictionary<int, SdeRecordSpan>>();
            var metadata = new Dictionary<string, Dictionary<int, JsonElement>>();
            var names = new List<SdeTypeName>();
            var tableInfo = new Dictionary<string, SdeTableInfo>();
            foreach (var table in Tables)
            {
                var index = new Dictionary<int, SdeRecordSpan>(); indices[table] = index;
                if (table is not ("types" or "typeDogma")) metadata[table] = [];
                var file = Path.Combine(staging, table + ".jsonl");
                using (var reader = new StreamReader(zip.GetEntry(table + ".jsonl")!.Open(), new UTF8Encoding(false, true)))
                using (var writer = new FileStream(file, FileMode.CreateNew, FileAccess.Write))
                {
                    string? line; var lineNumber = 0;
                    while ((line = reader.ReadLine()) is not null)
                    {
                        lineNumber++;
                        if (string.IsNullOrWhiteSpace(line)) continue;
                        if (line.Length > 2_000_000 || index.Count >= 1_000_000 || writer.Position > 512_000_000)
                            throw new EngineException("SDE_TABLE_LIMIT", table);
                        var row = ParseRow(line); var id = Integer(row, "_key");
                        var bytes = Encoding.UTF8.GetBytes(line + "\n");
                        if (!index.TryAdd(id, new(writer.Position, bytes.Length, lineNumber))) throw new EngineException("SDE_DUPLICATE_ID", $"{table}:{id}");
                        writer.Write(bytes);
                        if (table == "types")
                        {
                            var name = row.GetProperty("name");
                            names.Add(new(id, Integer(row, "groupID"), row.GetProperty("published").GetBoolean(),
                                name.TryGetProperty("en", out var en) ? en.GetString() : null, name.TryGetProperty("zh", out var zh) ? zh.GetString() : null));
                        }
                        else if (table != "typeDogma") metadata[table].Add(id, row);
                    }
                }
                tableInfo[table] = new(index.Count, new FileInfo(file).Length, FileHash(file));
            }
            ValidateReferences(staging, indices, metadata, names);
            var indexDocument = new SdeIndex(indices, names.OrderBy(t => t.Id).ToList());
            var coverage = Coverage(staging, indices, metadata, names);
            Wire.Write(Path.Combine(staging, "index.json"), indexDocument);
            Wire.Write(Path.Combine(staging, "coverage.json"), coverage);
            var manifest = new SdeManifest(1, Version, "source_index_only", source, tableInfo,
                FileHash(Path.Combine(staging, "index.json")), FileHash(Path.Combine(staging, "coverage.json")),
                zip.Entries.Select(e => e.FullName).Where(n => !Tables.Any(t => n == t + ".jsonl")).Order(StringComparer.Ordinal).ToList());
            Wire.Write(Path.Combine(staging, "manifest.json"), manifest);
            Directory.Move(staging, output);
            return manifest;
        }
        catch { if (Directory.Exists(staging)) Directory.Delete(staging, true); throw; }
    }

    internal static JsonElement ParseRow(string line)
    {
        using var document = JsonDocument.Parse(line, new() { MaxDepth = 64 });
        if (document.RootElement.ValueKind != JsonValueKind.Object) throw new EngineException("SDE_ROW", "Records must be objects.");
        ValidateProperties(document.RootElement);
        return document.RootElement.Clone();
    }
    private static void ValidateProperties(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            var seen = new HashSet<string>();
            foreach (var p in value.EnumerateObject())
            { if (!seen.Add(p.Name)) throw new EngineException("SDE_DUPLICATE_FIELD", p.Name); ValidateProperties(p.Value); }
        }
        else if (value.ValueKind == JsonValueKind.Array) foreach (var x in value.EnumerateArray()) ValidateProperties(x);
        else if (value.ValueKind == JsonValueKind.Number && (!value.TryGetDouble(out var n) || !double.IsFinite(n)))
            throw new EngineException("SDE_NON_FINITE", value.GetRawText());
    }
    internal static int Integer(JsonElement row, string key)
    {
        if (!row.TryGetProperty(key, out var value) || value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var n) || n < 0)
            throw new EngineException("SDE_FIELD", key + " must be a nonnegative integer.");
        return n;
    }
    internal static IEnumerable<JsonElement> Array(JsonElement row, string key) => row.TryGetProperty(key, out var value)
        ? value.EnumerateArray() : Enumerable.Empty<JsonElement>();
    private static void ValidateReferences(string directory, Dictionary<string, Dictionary<int, SdeRecordSpan>> index,
        Dictionary<string, Dictionary<int, JsonElement>> metadata, List<SdeTypeName> types)
    {
        void Ref(string table, int id) { if (!index[table].ContainsKey(id)) throw new EngineException("SDE_REFERENCE", $"Missing {table}:{id}"); }
        foreach (var type in types) Ref("groups", type.GroupId);
        foreach (var group in metadata["groups"].Values) Ref("categories", Integer(group, "categoryID"));
        foreach (var attribute in metadata["dogmaAttributes"].Values)
            if (attribute.TryGetProperty("unitID", out _)) Ref("dogmaUnits", Integer(attribute, "unitID"));
        foreach (var effect in metadata["dogmaEffects"].Values)
        {
            foreach (var field in new[] { "dischargeAttributeID", "durationAttributeID", "rangeAttributeID", "falloffAttributeID", "trackingSpeedAttributeID" })
                if (effect.TryGetProperty(field, out _)) Ref("dogmaAttributes", Integer(effect, field));
            foreach (var modifier in Array(effect, "modifierInfo"))
                foreach (var (key, table) in new[] { ("modifiedAttributeID", "dogmaAttributes"), ("modifyingAttributeID", "dogmaAttributes"),
                    ("skillTypeID", "types"), ("groupID", "groups"), ("effectID", "dogmaEffects") })
                    if (modifier.TryGetProperty(key, out _)) Ref(table, Integer(modifier, key));
        }
        foreach (var line in File.ReadLines(Path.Combine(directory, "typeDogma.jsonl")))
        {
            var row = ParseRow(line); Ref("types", Integer(row, "_key"));
            foreach (var (field, key, table) in new[] { ("dogmaAttributes", "attributeID", "dogmaAttributes"), ("dogmaEffects", "effectID", "dogmaEffects") })
            {
                var seen = new HashSet<int>();
                foreach (var item in Array(row, field))
                {
                    var id = Integer(item, key); Ref(table, id);
                    if (!seen.Add(id)) throw new EngineException("SDE_DUPLICATE_ASSIGNMENT", $"{row.GetProperty("_key")}:{key}:{id}");
                    if (field == "dogmaAttributes" && (!item.GetProperty("value").TryGetDouble(out var n) || !double.IsFinite(n)))
                        throw new EngineException("SDE_NON_FINITE", key);
                    if (field == "dogmaEffects") item.GetProperty("isDefault").GetBoolean();
                }
            }
        }
        foreach (var type in metadata["typeBonus"].Keys) Ref("types", type);
        foreach(var row in metadata["dynamicItemAttributes"].Values)DynamicItemMetadata.Validate(row,Ref);
        foreach(var ability in metadata["fighterAbilities"].Values)FighterAbilityMetadata.ValidateAbility(ability);
        foreach(var row in metadata["fighterAbilitiesByType"].Values){
            Ref("types",Integer(row,"_key"));FighterAbilityMetadata.ValidateAssignment(row);
            foreach(var (_,slot) in FighterAbilityMetadata.Slots(row))Ref("fighterAbilities",Integer(slot,"abilityID"));
        }
    }
    private static SdeCoverage Coverage(string directory, Dictionary<string, Dictionary<int, SdeRecordSpan>> index,
        Dictionary<string, Dictionary<int, JsonElement>> metadata, List<SdeTypeName> types)
    {
        var published = types.Where(t => t.Published).Select(t => t.Id).ToHashSet();
        var usage = new Dictionary<int, (int Total, int Published)>();
        foreach (var line in File.ReadLines(Path.Combine(directory, "typeDogma.jsonl")))
        {
            var row = ParseRow(line); var id = Integer(row, "_key");
            foreach (var effect in Array(row, "dogmaEffects"))
            {
                var eid = Integer(effect, "effectID"); var prior = usage.GetValueOrDefault(eid);
                usage[eid] = (prior.Total + 1, prior.Published + (published.Contains(id) ? 1 : 0));
            }
        }
        var functions = new Dictionary<string, int>(); var domains = new Dictionary<string, int>(); var operations = new Dictionary<string, int>();
        void Count(Dictionary<string, int> counts, string key) => counts[key] = counts.GetValueOrDefault(key) + 1;
        var rows = new List<SdeEffectCoverage>();
        foreach (var (id, effect) in metadata["dogmaEffects"].OrderBy(e => e.Key))
        {
            var modifiers = Array(effect, "modifierInfo").Select(m => new SdeSignature(
                m.GetProperty("func").GetString()!, m.GetProperty("domain").GetString()!,
                m.TryGetProperty("operation", out var op) ? op.GetInt32() : null)).ToArray();
            foreach (var m in modifiers) { Count(functions, m.Function); Count(domains, m.Domain); Count(operations, m.Operation?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "none"); }
            var used = usage.GetValueOrDefault(id);
            rows.Add(new(id, effect.GetProperty("name").GetString()!, Integer(effect, "effectCategoryID"), used.Total, used.Published,
                modifiers, "unimplemented", modifiers.Length == 0 ? ["BEHAVIOR_ADAPTER_REQUIRED", "NO_INDEPENDENT_RULE_VERIFICATION"] : ["DOGMA_ADAPTER_REQUIRED", "NO_INDEPENDENT_RULE_VERIFICATION"]));
        }
        return new(rows.Count, rows.Count(e => e.Modifiers.Count == 0), usage.Count, functions, domains, operations, rows);
    }
}

public sealed class SdeStore
{
    private readonly string directory;
    private readonly SdeIndex index;
    private readonly SdeRecordCache cache;
    private readonly SdeManifest manifest;
    private readonly SdeCoverage coverage;
    public SdeManifest Manifest => Wire.Clone(manifest);
    public SdeCoverage Coverage => Wire.Clone(coverage);
    public SdeCacheStatistics CacheStatistics=>cache.Statistics;
    public SdeStore(string directory,SdeCacheOptions? cacheOptions=null)
    {
        cache=new(cacheOptions??new());
        this.directory = Path.GetFullPath(directory);
        manifest = Wire.Read<SdeManifest>(Path.Combine(this.directory, "manifest.json"));
        var expectedTables=manifest.CompilerVersion==SdeCompiler.Version?SdeCompiler.Tables:manifest.CompilerVersion==SdeCompiler.FighterVersion?SdeCompiler.FighterTables:manifest.CompilerVersion==SdeCompiler.LegacyVersion?SdeCompiler.LegacyTables:null;
        if (manifest.SchemaVersion != 1 || expectedTables is null || manifest.Verification != "source_index_only"
            || !manifest.Tables.Keys.Order().SequenceEqual(expectedTables.Order())) throw new EngineException("SDE_MANIFEST", "Unsupported index.");
        foreach (var (table, info) in manifest.Tables)
        {
            var path = Path.Combine(this.directory, table + ".jsonl");
            if (new FileInfo(path).Length != info.Bytes || SdeCompiler.FileHash(path) != info.Sha256) throw new EngineException("SDE_TABLE_HASH", table);
        }
        if (SdeCompiler.FileHash(Path.Combine(this.directory, "index.json")) != manifest.IndexSha256
            || SdeCompiler.FileHash(Path.Combine(this.directory, "coverage.json")) != manifest.CoverageSha256)
            throw new EngineException("SDE_INDEX_HASH", "Index or coverage changed.");
        index = Wire.Read<SdeIndex>(Path.Combine(this.directory, "index.json"));
        coverage = Wire.Read<SdeCoverage>(Path.Combine(this.directory, "coverage.json"));
        if (!index.Tables.Keys.Order().SequenceEqual(expectedTables.Order())
            || index.Tables.Any(t => t.Value.Count != manifest.Tables[t.Key].Records)) throw new EngineException("SDE_INDEX", "Table count mismatch.");
    }
    public IReadOnlyList<SdeTypeName> Find(string term, int limit = 20)
    {
        if (string.IsNullOrWhiteSpace(term) || term.Length > 120 || limit is < 1 or > 100) throw new EngineException("SDE_QUERY", "Use a name and limit 1..100.");
        return index.Types.Where(t => (t.En?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
            || (t.Zh?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)).Take(limit).ToArray();
    }
    public bool Contains(string table, int id) => index.Tables.TryGetValue(table, out var rows) && rows.ContainsKey(id);
    public bool HasTable(string table)=>index.Tables.ContainsKey(table);
    public SdeRecordSource Source(string table,int id)
    {
        if(!index.Tables.TryGetValue(table,out var rows)||!rows.TryGetValue(id,out var span))throw new EngineException("SDE_RECORD_MISSING",$"{table}:{id}");
        _=Read(table,id);
        return new(table,id,span.Line,manifest.Source.BuildNumber,manifest.Source.Sha256,manifest.Tables[table].Sha256,manifest.CompilerVersion);
    }
    public IEnumerable<JsonElement> Records(string table)
    {
        if (!index.Tables.TryGetValue(table, out var rows)) throw new EngineException("SDE_TABLE_MISSING", table);
        foreach (var id in rows.Keys.Order()) yield return Read(table, id);
    }
    public JsonElement Read(string table, int id)
    {
        if (!index.Tables.TryGetValue(table, out var rows) || !rows.TryGetValue(id, out var span)) throw new EngineException("SDE_RECORD_MISSING", $"{table}:{id}",new(TypeId:table=="types"?id:null,ResourceId:table,Dependencies:[table+"/"+id]));
        if (span.Line<=0||span.Offset < 0 || span.Bytes is <= 0 or > 8_000_000 || span.Offset > manifest.Tables[table].Bytes - span.Bytes)
            throw new EngineException("SDE_INDEX", "Invalid record span.");
        return cache.Read((table,id),()=>{
            using var file = File.OpenRead(Path.Combine(directory, table + ".jsonl")); file.Position = span.Offset;
            var bytes = new byte[span.Bytes]; file.ReadExactly(bytes);
            var row = SdeCompiler.ParseRow(new UTF8Encoding(false, true).GetString(bytes));
            if (SdeCompiler.Integer(row, "_key") != id) throw new EngineException("SDE_INDEX", "Record identity mismatch.");
            return new(row,span.Bytes);
        });
    }
    public Dictionary<int, double> ExplicitAttributes(int typeId) => Contains("typeDogma", typeId)
        ? SdeCompiler.Array(Read("typeDogma", typeId), "dogmaAttributes").ToDictionary(a => SdeCompiler.Integer(a, "attributeID"), a => a.GetProperty("value").GetDouble()) : [];
    public SdeValue Attribute(int typeId, int attributeId, bool allowDeclaredDefault = false)
    {
        if (!Contains("types", typeId)) throw new EngineException("SDE_RECORD_MISSING", "types:" + typeId);
        var definition = Read("dogmaAttributes", attributeId);
        double? found = null;
        if (Contains("typeDogma", typeId))
            foreach (var a in SdeCompiler.Array(Read("typeDogma", typeId), "dogmaAttributes"))
                if (SdeCompiler.Integer(a, "attributeID") == attributeId) found = a.GetProperty("value").GetDouble();
        var origin = "explicit_type_attribute"; var table = "typeDogma"; var key = typeId;
        if (found is null && allowDeclaredDefault && definition.TryGetProperty("defaultValue", out var fallback))
        { found = fallback.GetDouble(); origin = "declared_attribute_default"; table = "dogmaAttributes"; key = attributeId; }
        if (found is null) throw new EngineException("SDE_ATTRIBUTE_MISSING", $"type {typeId} has no explicit attribute {attributeId}.");
        return new(typeId, attributeId, definition.GetProperty("name").GetString()!, found.Value,
            definition.TryGetProperty("unitID", out var unit) ? unit.GetInt32() : null, origin, table, index.Tables[table][key].Line, manifest.Source.BuildNumber);
    }
    public object Type(int id)
    {
        var raw = Read("types", id); var dogma = Contains("typeDogma", id) ? Read("typeDogma", id) : (JsonElement?)null;
        return new { buildNumber = manifest.Source.BuildNumber, sourceSha256 = manifest.Source.Sha256, verification = manifest.Verification,
            raw, dogma, attributes = dogma is null ? [] : SdeCompiler.Array(dogma.Value, "dogmaAttributes").Select(a => Attribute(id, SdeCompiler.Integer(a, "attributeID"))).ToArray(),
            effects = dogma is null ? [] : SdeCompiler.Array(dogma.Value, "dogmaEffects").Select(e => coverage.Rows.Single(c => c.Id == SdeCompiler.Integer(e, "effectID"))).ToArray() };
    }
}
