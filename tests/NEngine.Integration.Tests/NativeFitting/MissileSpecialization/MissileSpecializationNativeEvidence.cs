using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using NEngine.Admission.EveStaticData;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.MissileSpecialization;

// Case-local lossless links, following T178's native evidence representation.
// Only object repetitions change; every field, source occurrence and double bit pattern stays serialized.
internal sealed class MissileSpecializationNativeEvidence
{
    private readonly AdmittedEveStaticData data;
    private readonly string caseId;
    private string recordsSha256 = "";
    private string dataSha256 = "";
    private readonly Action<string, byte[]> save;
    private bool initialized;
    private readonly Dictionary<EveStaticRecord, (int Index, string Sha256)> records =
        new(ReferenceEqualityComparer.Instance);
    private readonly RecordReference recordConverter;

    internal MissileSpecializationNativeEvidence(AdmittedEveStaticData data, string caseId,
        Action<string, byte[]> save)
    {
        this.data = data; this.caseId = caseId; this.save = save;
        for (var i = 0; i < data.Records.Count; i++) records.Add(data.Records[i], (i, ""));
        Assert.Equal(data.Records.Count, records.Count);
        recordConverter = new(this);
    }

    private void Initialize()
    {
        if (initialized) return;
        var completeRecords = MissileSpecializationReference.Serialize(data.Records);
        recordsSha256 = StaticDataFixture.Hash(completeRecords);
        save("native-records.json", completeRecords);
        for (var i = 0; i < data.Records.Count; i++)
            records[data.Records[i]] =
                (i, StaticDataFixture.Hash(MissileSpecializationReference.Serialize(data.Records[i])));
        var completeData = MissileSpecializationReference.Serialize(data, recordConverter);
        dataSha256 = StaticDataFixture.Hash(completeData);
        save("native-data.json", completeData);
        save("native-evidence-schema.json", MissileSpecializationReference.Serialize(new
        {
            format = "t177-native-lossless-links-v1", caseId, recordsSha256, dataSha256,
            records = data.Records.Select((r, i) => new
            { index = i, pointer = "/" + i, table = r.Table, id = r.Id,
                recordSha256 = records[r].Sha256 }).ToArray(),
            reconstruction = "Verify case/file hashes; expand Data link then each ordered Record link recursively.",
            doubles = "Unchanged 16-digit binary64 hex strings; nulls and source occurrences remain complete."
        }));
        initialized = true;
    }

    internal byte[] Serialize(object? value)
    {
        Initialize();
        return MissileSpecializationReference.Serialize(value, recordConverter, new DataReference(this));
    }

    internal void Validate(object? value)
        => MissileSpecializationReference.Validate(value, new RecordIdentity(this), new DataIdentity(this));

    private sealed class RecordIdentity(MissileSpecializationNativeEvidence owner) : JsonConverter<EveStaticRecord>
    {
        public override EveStaticRecord Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => throw new NotSupportedException();
        public override void Write(Utf8JsonWriter writer, EveStaticRecord value, JsonSerializerOptions options)
        {
            Assert.True(owner.records.TryGetValue(value, out var entry));
            Assert.Same(owner.data.Records[entry.Index], value);
            writer.WriteNullValue();
        }
    }

    private sealed class DataIdentity(MissileSpecializationNativeEvidence owner) : JsonConverter<AdmittedEveStaticData>
    {
        public override AdmittedEveStaticData Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => throw new NotSupportedException();
        public override void Write(Utf8JsonWriter writer, AdmittedEveStaticData value, JsonSerializerOptions options)
        {
            Assert.Same(owner.data, value);
            writer.WriteNullValue();
        }
    }

    internal static byte[] Restore(byte[] bytes, string caseId, Func<string, byte[]> load)
    {
        var cache = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        JsonNode? Expand(JsonNode? node)
        {
            if (node is JsonObject obj)
            {
                foreach (var kind in new[] { "$t177Data", "$t177Record" })
                {
                    if (!obj.TryGetPropertyValue(kind, out var target)) continue;
                    Assert.Single(obj);
                    var link = Assert.IsType<JsonObject>(target);
                    Assert.Equal(caseId, link["caseId"]!.GetValue<string>());
                    var file = link["file"]!.GetValue<string>();
                    Assert.Equal(kind == "$t177Data" ? "native-data.json" : "native-records.json", file);
                    if (!cache.TryGetValue(file, out var content)) cache.Add(file, content = load(file));
                    Assert.Equal(link["fileSha256"]!.GetValue<string>(), StaticDataFixture.Hash(content));
                    var expanded = JsonNode.Parse(content)!;
                    if (kind == "$t177Record")
                    {
                        var index = link["index"]!.GetValue<int>();
                        Assert.Equal("/" + index, link["pointer"]!.GetValue<string>());
                        expanded = expanded.AsArray()[index]!.DeepClone();
                        Assert.Equal(link["table"]!.GetValue<int>(), expanded["Table"]!.GetValue<int>());
                        Assert.Equal(link["id"]!.GetValue<int>(), expanded["Id"]!.GetValue<int>());
                        Assert.Equal(link["recordSha256"]!.GetValue<string>(),
                            StaticDataFixture.Hash(MissileSpecializationReference.Serialize(expanded)));
                    }
                    return Expand(expanded);
                }
                foreach (var key in obj.Select(p => p.Key).ToArray())
                {
                    var original = obj[key]; var expanded = Expand(original);
                    if (!ReferenceEquals(original, expanded)) obj[key] = expanded;
                }
            }
            else if (node is JsonArray array)
                for (var i = 0; i < array.Count; i++)
                {
                    var original = array[i]; var expanded = Expand(original);
                    if (!ReferenceEquals(original, expanded)) array[i] = expanded;
                }
            return node;
        }
        return MissileSpecializationReference.Serialize(Expand(JsonNode.Parse(bytes)));
    }

    private sealed class RecordReference(MissileSpecializationNativeEvidence owner) : JsonConverter<EveStaticRecord>
    {
        public override EveStaticRecord Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => throw new NotSupportedException();
        public override void Write(Utf8JsonWriter writer, EveStaticRecord value, JsonSerializerOptions options)
        {
            Assert.True(owner.records.TryGetValue(value, out var entry));
            Assert.Same(owner.data.Records[entry.Index], value);
            writer.WriteStartObject(); writer.WritePropertyName("$t177Record"); writer.WriteStartObject();
            writer.WriteString("caseId", owner.caseId); writer.WriteString("file", "native-records.json");
            writer.WriteString("fileSha256", owner.recordsSha256); writer.WriteNumber("index", entry.Index);
            writer.WriteString("pointer", "/" + entry.Index);
            writer.WriteNumber("table", (int)value.Table); writer.WriteNumber("id", value.Id);
            writer.WriteString("recordSha256", entry.Sha256); writer.WriteEndObject(); writer.WriteEndObject();
        }
    }

    private sealed class DataReference(MissileSpecializationNativeEvidence owner) : JsonConverter<AdmittedEveStaticData>
    {
        public override AdmittedEveStaticData Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => throw new NotSupportedException();
        public override void Write(Utf8JsonWriter writer, AdmittedEveStaticData value, JsonSerializerOptions options)
        {
            Assert.Same(owner.data, value);
            writer.WriteStartObject(); writer.WritePropertyName("$t177Data"); writer.WriteStartObject();
            writer.WriteString("caseId", owner.caseId); writer.WriteString("file", "native-data.json");
            writer.WriteString("fileSha256", owner.dataSha256); writer.WriteEndObject(); writer.WriteEndObject();
        }
    }
}
