using System.Text.Json;
using System.Text.Json.Serialization;
using NEngine.Admission.EveStaticData;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Propulsion;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WarpSources;

// Task-local lossless failure recording: complete ordered records/data once, exact identity links elsewhere.
internal sealed class WarpSourceEvidence
{
    private readonly AdmittedEveStaticData data;
    private readonly string caseId;
    private readonly string recordsSha256;
    private readonly string dataSha256;
    private readonly WarpSourceSharedFile recordsFile;
    private readonly WarpSourceSharedFile dataFile;
    private readonly Dictionary<EveStaticRecord, (int Index, string Sha256)> records
        = new(ReferenceEqualityComparer.Instance);
    private readonly RecordReference recordConverter;

    internal WarpSourceEvidence(AdmittedEveStaticData data, string caseId, Action<string, byte[]> save,
        Func<byte[], WarpSourceSharedFile> share)
    {
        this.data = data; this.caseId = caseId;
        var completeRecords = PropulsionReference.Serialize(data.Records);
        recordsFile = share(completeRecords); recordsSha256 = recordsFile.Sha256;
        for (var i = 0; i < data.Records.Count; i++)
            records.Add(data.Records[i], (i, StaticDataFixture.Hash(PropulsionReference.Serialize(data.Records[i]))));
        Assert.Equal(data.Records.Count, records.Count);
        Assert.Equal(data.Records.Count, data.Records.Select(r => (r.Table, r.Id)).Distinct().Count());
        recordConverter = new(this, false);
        var completeData = PropulsionReference.Serialize(data, new RecordReference(this, true));
        dataFile = share(completeData); dataSha256 = dataFile.Sha256;
        save("native-evidence-schema.json", PropulsionReference.Serialize(new
        {
            format = "t191-native-lossless-links-v2", caseId, recordsFile, dataFile,
            data.Binding, data.SubsetSha256, data.SourceManifestSha256, recordsSha256, dataSha256,
            records = data.Records.Select((r, i) => new
            {
                index = i, pointer = "/" + i, table = r.Table, id = r.Id, recordSha256 = records[r].Sha256
            }).ToArray(),
            reconstruction = "Resolve each relative link from its containing file; verify hashes and ordered index."
        }));
    }

    internal byte[] Serialize(object? value)
        => PropulsionReference.Serialize(value, recordConverter, new DataReference(this));

    internal void Validate(object? value)
        => PropulsionReference.Validate(value, recordConverter, new DataReference(this));

    internal byte[] SerializeSummary(object? value)
        => PropulsionReference.Serialize(value, new SuccessRecordIdentity(this));

    internal object ContentIdentity => new
    {
        recordsCount = records.Count, recordsBytes = recordsFile.Bytes, recordsSha256,
        dataBytes = dataFile.Bytes, dataSha256,
        fullFilesPersisted = false,
        scope = "Complete content hashed and live references validated; successful full capture is disabled."
    };

    private sealed class SuccessRecordIdentity(WarpSourceEvidence owner) : JsonConverter<EveStaticRecord>
    {
        public override EveStaticRecord Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => throw new NotSupportedException();
        public override void Write(Utf8JsonWriter writer, EveStaticRecord value, JsonSerializerOptions options)
        {
            Assert.True(owner.records.TryGetValue(value, out var entry));
            Assert.Same(owner.data.Records[entry.Index], value);
            writer.WriteStartObject(); writer.WriteString("format", "t191-success-record-identity");
            writer.WriteString("caseId", owner.caseId); writer.WriteNumber("index", entry.Index);
            writer.WriteNumber("table", (int)value.Table); writer.WriteNumber("id", value.Id);
            writer.WriteString("recordSha256", entry.Sha256);
            writer.WriteString("recordsSha256", owner.recordsSha256);
            writer.WriteBoolean("fullFilesPersisted", false);
            writer.WriteString("scope", "Identity metadata; no file reference or raw-data reconstruction claim.");
            writer.WriteEndObject();
        }
    }

    private sealed class RecordReference(WarpSourceEvidence owner, bool sharedData) : JsonConverter<EveStaticRecord>
    {
        public override EveStaticRecord Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => throw new NotSupportedException();
        public override void Write(Utf8JsonWriter writer, EveStaticRecord value, JsonSerializerOptions options)
        {
            Assert.True(owner.records.TryGetValue(value, out var entry));
            Assert.Same(owner.data.Records[entry.Index], value);
            Assert.Equal(owner.data.Records[entry.Index].Table, value.Table);
            Assert.Equal(owner.data.Records[entry.Index].Id, value.Id);
            writer.WriteStartObject(); writer.WritePropertyName("$t191Record"); writer.WriteStartObject();
            if (!sharedData) writer.WriteString("caseId", owner.caseId);
            writer.WriteString("file", sharedData ? Path.GetFileName(owner.recordsFile.File) : owner.recordsFile.File);
            writer.WriteString("fileSha256", owner.recordsSha256); writer.WriteNumber("index", entry.Index);
            writer.WriteString("pointer", "/" + entry.Index);
            writer.WriteNumber("table", (int)value.Table); writer.WriteNumber("id", value.Id);
            writer.WriteString("recordSha256", entry.Sha256); writer.WriteEndObject(); writer.WriteEndObject();
        }
    }

    private sealed class DataReference(WarpSourceEvidence owner) : JsonConverter<AdmittedEveStaticData>
    {
        public override AdmittedEveStaticData Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => throw new NotSupportedException();
        public override void Write(Utf8JsonWriter writer, AdmittedEveStaticData value, JsonSerializerOptions options)
        {
            Assert.Same(owner.data, value);
            writer.WriteStartObject(); writer.WritePropertyName("$t191Data"); writer.WriteStartObject();
            writer.WriteString("caseId", owner.caseId); writer.WriteString("file", owner.dataFile.File);
            writer.WriteString("fileSha256", owner.dataSha256); writer.WriteEndObject(); writer.WriteEndObject();
        }
    }
}
