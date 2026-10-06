using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.MissileSpecialization;

public sealed class MissileSpecializationStorageTests
{
    [Fact]
    public void Repeated_data_and_records_restore_every_field_and_bit_without_repeated_snapshots()
    {
        var data = Control();
        var files = new Dictionary<string, byte[]>();
        var evidence = new MissileSpecializationNativeEvidence(data, "synthetic", files.Add);
        var source = Assert.Single(data.Records, r => r.Table == EveStaticTable.Types);
        Assert.Equal(2, source.Sources.Count);
        var payload = new
        {
            firstRecord = source, repeated = Enumerable.Repeat(data, 32).ToArray(),
            records = data.Records.Reverse().Concat(data.Records).ToArray(), absent = (string?)null,
            doubles = new[] { -0.0, 0.0, double.Epsilon, double.MaxValue,
                BitConverter.UInt64BitsToDouble(0x7ff8000000000001), double.NegativeInfinity },
            raw = JsonNode.Parse("{\"largeInteger\":9007199254740993,\"ordered\":[null,{},-0.0]}")
        };
        var original = MissileSpecializationReference.Serialize(payload);
        var linked = evidence.Serialize(payload);
        Assert.Equal(original, MissileSpecializationNativeEvidence.Restore(linked, "synthetic", name => files[name]));
        Assert.Equal(linked, evidence.Serialize(payload));
        Assert.Equal(3, files.Count);
        Assert.True(linked.Length + files.Values.Sum(b => b.Length) < original.Length / 8);
        Assert.Equal(MissileSpecializationReference.Serialize(data),
            MissileSpecializationNativeEvidence.Restore(files["native-data.json"], "synthetic", name => files[name]));
        var restored = JsonNode.Parse(original)!;
        Assert.Null(restored["absent"]);
        Assert.Equal("8000000000000000", restored["doubles"]![0]!.GetValue<string>());
        Assert.Equal("7ff8000000000001", restored["doubles"]![4]!.GetValue<string>());
        Assert.Equal(9007199254740993L, restored["raw"]!["largeInteger"]!.GetValue<long>());
    }

    [Theory]
    [InlineData("native-data.json")]
    [InlineData("native-records.json")]
    public void Corrupted_snapshot_cannot_be_restored(string file)
    {
        var data = Control();
        var files = new Dictionary<string, byte[]>();
        var evidence = new MissileSpecializationNativeEvidence(data, "synthetic", files.Add);
        var linked = evidence.Serialize(data);
        files[file] = [.. files[file], (byte)' '];
        Assert.ThrowsAny<Xunit.Sdk.XunitException>(() =>
            MissileSpecializationNativeEvidence.Restore(linked, "synthetic", name => files[name]));
    }

    [Theory]
    [InlineData("caseId", "other")]
    [InlineData("file", "../other.json")]
    [InlineData("fileSha256", "bad")]
    [InlineData("pointer", "/999")]
    [InlineData("recordSha256", "bad")]
    [InlineData("index", 1)]
    [InlineData("table", 99)]
    [InlineData("id", 999)]
    public void Changed_record_link_identity_is_rejected(string field, object value)
    {
        var data = Control();
        var files = new Dictionary<string, byte[]>();
        var evidence = new MissileSpecializationNativeEvidence(data, "synthetic", files.Add);
        var linked = JsonNode.Parse(evidence.Serialize(data.Records[0]))!;
        linked["$t177Record"]![field] = value is int number ? JsonValue.Create(number)
            : JsonValue.Create((string)value);
        Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => MissileSpecializationNativeEvidence.Restore(
            MissileSpecializationReference.Serialize(linked), "synthetic", name => files[name]));
    }

    [Fact]
    public void Distinct_admissions_cannot_be_substituted_and_null_remains_null()
    {
        var data = Control();
        var files = new Dictionary<string, byte[]>();
        var evidence = new MissileSpecializationNativeEvidence(data, "synthetic", files.Add);
        var other = Control();
        Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => evidence.Serialize(other));
        Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => evidence.Serialize(other.Records[0]));
        Assert.Equal(MissileSpecializationReference.Serialize(null), evidence.Serialize(null));
        Assert.Equal(evidence.Serialize(null),
            MissileSpecializationNativeEvidence.Restore(evidence.Serialize(null), "synthetic", name => files[name]));
    }

    private static AdmittedEveStaticData Control()
    {
        var files = new StaticDataFixture(control: true);
        // Two admitted occurrences of the same tiny record must both survive storage.
        var main = StaticDataFixture.MainPath("types");
        var duplicate = files.Content.Keys.First(p => p != main && Path.GetFileName(p) == "types.jsonl");
        files.Content[duplicate] = files.Content[main];
        files.Seal();
        var result = files.Compile();
        Assert.Null(result.Error);
        return Assert.IsType<AdmittedEveStaticData>(result.Data);
    }
}
