using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;

try
{
var root = Path.GetFullPath(args[0]);
var directory = Path.Combine(root, "tests/fixtures/eve-static-data");
var assetDirectory = Path.GetFullPath(Path.Combine(directory, "files"));
var manifestBytes = File.ReadAllBytes(Path.Combine(directory, "manifest.json"));
using var manifest = JsonDocument.Parse(manifestBytes);
var files = new List<EveStaticDataFile>();
var identities = new List<object>();
foreach (var entry in manifest.RootElement.GetProperty("files").EnumerateArray())
{
    var path = entry.GetProperty("path").GetString()!;
    var fullPath = Path.GetFullPath(Path.Combine(assetDirectory, path));
    Require(fullPath.StartsWith(assetDirectory + Path.DirectorySeparatorChar,
        StringComparison.OrdinalIgnoreCase), "file outside original asset directory");
    var bytes = File.ReadAllBytes(fullPath);
    var hash = Hash(bytes);
    var blob = Convert.ToHexStringLower(SHA1.HashData(
        Encoding.ASCII.GetBytes("blob " + bytes.Length + "\0").Concat(bytes).ToArray()));
    Require(bytes.Length == entry.GetProperty("bytes").GetInt32(), "bytes " + path);
    Require(hash == entry.GetProperty("sha256").GetString(), "sha256 " + path);
    Require(blob == entry.GetProperty("gitBlob").GetString(), "blob " + path);
    files.Add(new(path, bytes));
    identities.Add(new { path, bytes = bytes.Length, sha256 = hash, gitBlob = blob });
}
Require(files.Count == 31, "31 files required");
var material = files.OrderBy(f => f.Path, StringComparer.Ordinal).Select(f =>
    f.Path + "\0" + f.Bytes.Length.ToString(CultureInfo.InvariantCulture) + "\0" + Hash(f.Bytes.Span) + "\n");
var subset = Hash(Encoding.UTF8.GetBytes(string.Concat(material)));
Require(subset == manifest.RootElement.GetProperty("subsetSha256").GetString(), "subset");
var binding = new EveStaticDataBinding("eve-static-data-subset-v1",
    "d45e7547f6daba2a9d94707ac30d85b2e60b59c8", 3503375,
    "ae0c9a8f2b695f3d425fa32db3f6087e6c8e7094e016d9c7f78b147a30a182d2", Hash(manifestBytes));
var admitted = EveStaticDataAdmission.Compile(manifestBytes, files, binding);
Require(admitted.Succeeded && admitted.Error is null, JsonSerializer.Serialize(admitted.Error));
var data = admitted.Data!;
Require(data.Binding == binding && data.SubsetSha256 == subset, "admitted identity");
Require(data.SourceManifestSha256 == "a02b4ecad466e3e80e7f40ab7d7e8474c55a508b5be21757fa34a8bf739310a6",
    "original source manifest");
Require(data.Files.Count == 31, "admitted files");
var fits = new List<object>();
var summaries = new List<object>();
foreach (var name in new[] { "rifter-example-skills", "caracal-heavy-example-skills" })
{
    var path = "tests/NEngine.Integration.Tests/Dogma/Fixtures/" + name + ".request.json";
    var input = File.ReadAllBytes(Path.Combine(root, path));
    var result = EveFitInstanceAdmission.Compile(input, data);
    Require(result.Succeeded && result.Error is null, JsonSerializer.Serialize(result.Error));
    var plan = result.Plan!;
    Require(plan.InputSha256 == Hash(input) && ReferenceEquals(plan.Data, data), "plan identity");
    Require(plan.Instances[0].Id == "pilot" && plan.Instances[1].Id == "ship", "plan prefix");
    Require(plan.Instances.Select(i => i.Id).Distinct(StringComparer.Ordinal).Count() == plan.Instances.Count,
        "unique real admitted instance identities");
    var states = plan.DeclaredStates.ToDictionary(s => s.InstanceId, StringComparer.Ordinal);
    var rows = new List<object>();
    var effectCount = 0;
    var emptyCount = 0;
    var missingCount = 0;
    var effectSummary = new Dictionary<(int, int, int, int, string, int), int>();
    for (var ordinal = 0; ordinal < plan.Instances.Count; ordinal++)
    {
        var item = plan.Instances[ordinal];
        data.TryGetRecord(EveStaticTable.Groups, item.GroupId, out var group);
        data.TryGetRecord(EveStaticTable.Categories, item.CategoryId, out var category);
        var dogma = data.TypeDogma.SingleOrDefault(d => d.Record.Id == item.TypeId);
        states.TryGetValue(item.Id, out var state);
        var effects = new List<object>();
        if (dogma is null) missingCount++;
        else
        {
            var rawEffects = dogma.Record.Raw.TryGetProperty("dogmaEffects", out var raw)
                ? raw.EnumerateArray().ToArray() : [];
            Require(rawEffects.Length == dogma.Effects.Count, "raw effect count");
            if (dogma.Effects.Count == 0) emptyCount++;
            for (var index = 0; index < dogma.Effects.Count; index++)
            {
                var reference = dogma.Effects[index];
                Require(rawEffects[index].GetProperty("effectID").GetInt32() == reference.EffectId,
                    "effect ordinal");
                Require(rawEffects[index].GetProperty("isDefault").GetBoolean() == reference.IsDefault,
                    "default ordinal");
                var effect = data.Effects.Single(e => e.Record.Id == reference.EffectId);
                effects.Add(new
                {
                    ordinal = index, effectId = reference.EffectId, isDefault = reference.IsDefault,
                    categoryId = effect.CategoryId, name = effect.Name, modifierCount = effect.Modifiers.Count,
                    status = effect.Status.ToString(), sources = Sources(effect.Record),
                    modifierMetadata = effect.Modifiers.Select((m, i) => new
                    {
                        ordinal = i, m.Function, m.Domain, m.Operation, m.ModifiedAttributeId,
                        m.ModifyingAttributeId, m.SkillTypeId, m.GroupId, m.EffectId,
                    }).ToArray(),
                });
                effectCount++;
                var key = (item.CategoryId, item.GroupId, reference.EffectId, effect.CategoryId,
                    effect.Name, effect.Modifiers.Count);
                effectSummary[key] = effectSummary.GetValueOrDefault(key) + 1;
            }
        }
        rows.Add(new
        {
            ordinal, sourceId = item.Id, item.TypeId, item.GroupId, item.CategoryId, item.OwnerId, item.ShipId,
            item.LocationId, item.OtherId, item.Online, item.Overheated,
            active = new { status = state is null ? "absent" : "declared", value = (bool?)state?.Active,
                slotIndex = state?.SlotIndex },
            typeSources = Sources(item.TypeSource), groupSources = Sources(group), categorySources = Sources(category),
            attributeSources = item.Attributes.Select(a => new
            {
                attributeId = a.Key, bits = BitConverter.DoubleToInt64Bits(a.Value.Value), a.Value.Origin,
                sources = Sources(a.Value.Source),
            }).ToArray(),
            typeDogma = new { status = dogma is null ? "missing" : dogma.Effects.Count == 0 ? "empty" : "present",
                sources = Sources(dogma?.Record) },
            effects,
        });
    }
    var snapshotPath = "tests/NEngine.Integration.Tests/Dogma/Fixtures/" + name + ".snapshot.json";
    var snapshotBytes = File.ReadAllBytes(Path.Combine(root, snapshotPath));
    using var snapshot = JsonDocument.Parse(snapshotBytes);
    fits.Add(new
    {
        request = path, plan.InputSha256, plan.Binding, plan.SubsetSha256, plan.SourceManifestSha256,
        pending = new { plan.Effects, plan.ChargeCompatibility, plan.ActivationApplicability,
            plan.Installation, plan.Resources },
        declaredStates = plan.DeclaredStates, instanceCount = rows.Count, effectCount,
        missingTypeDogma = missingCount, emptyEffects = emptyCount,
        snapshotLocator = new { path = snapshotPath, sha256 = Hash(snapshotBytes),
            coverageStatus = snapshot.RootElement.TryGetProperty("coverage", out var coverage)
                ? "present" : "absent",
            coverage = coverage.ValueKind == JsonValueKind.Undefined ? (JsonElement?)null : coverage.Clone(),
            purpose = "locator_only_no_diff" },
        instances = rows,
    });
    summaries.Add(new
    {
        name, instanceCount = rows.Count, effectCount, missingCount, emptyCount,
        declaredStates = states.Count,
        effects = effectSummary.Select(p => new { instanceCategory = p.Key.Item1, group = p.Key.Item2,
            effect = p.Key.Item3, category = p.Key.Item4, name = p.Key.Item5, modifiers = p.Key.Item6,
            count = p.Value }).ToArray(),
    });
}
var output = new
{
    schema = "t125-admitted-effect-inventory-v1", instanceEntry = "EveFitInstanceAdmission.Compile",
    dataEntry = "EveStaticDataAdmission.Compile", binding, subsetSha256 = data.SubsetSha256,
    sourceManifestSha256 = data.SourceManifestSha256, originalFiles = identities,
    duplicateRecords = data.DuplicateRecords, fits,
};
var options = new JsonSerializerOptions { WriteIndented = true,
    Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };
var json = JsonSerializer.Serialize(output, options).Replace("\r\n", "\n", StringComparison.Ordinal) + "\n";
var inventoryBytes = Encoding.UTF8.GetBytes(json);
var outputPath = Path.Combine(root, "docs/requests/T125/effects-inventory.json");
if (args.Length > 1 && args[1] == "--check")
    Require(File.ReadAllBytes(outputPath).AsSpan().SequenceEqual(inventoryBytes),
        "inventory changed from actual admissions/assets");
else File.WriteAllBytes(outputPath, inventoryBytes);
Console.WriteLine(JsonSerializer.Serialize(new { inventorySha256 = Hash(inventoryBytes),
    originalFileCount = files.Count, binding, subset, sourceManifest = data.SourceManifestSha256,
    summaries }, options));
}
catch (Exception exception)
{
    Console.Error.WriteLine(exception);
    return 1;
}
return 0;

static string Hash(ReadOnlySpan<byte> bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
static void Require(bool condition, string detail)
{
    if (!condition) throw new InvalidOperationException(detail);
}
static object[] Sources(EveStaticRecord? record) => record is null ? [] : record.Sources.Select(s => (object)new
{
    table = record.Table.ToString(), id = record.Id, file = s.File, line = s.Line,
    rawLineSha256 = Hash(Encoding.UTF8.GetBytes(s.RawLine)),
}).ToArray();
