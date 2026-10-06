using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Nullifiers;

internal static class NullifierRecording
{
    internal static void Save(NullifierFixture fixture, NullifierCaptureFiles files)
    {
        var data = fixture.Data;
        if (data is null) return; // Admission has not produced data; complete raw inputs are already saved.
        var options = new JsonSerializerOptions { Converters = { new Bits() } };
        string Write(string name, object? value)
        {
            var path = Path.Combine(fixture.Output, name);
            using (var file = files.Open(name)) JsonSerializer.Serialize(file, value, options);
            using var read = File.OpenRead(path);
            return Convert.ToHexStringLower(SHA256.HashData(read));
        }

        var recordsHash = Write("records.json", data.Records);
        var index = data.Records.Select((record, position) => new
        {
            record.Table, record.Id, Index = position, Pointer = "/" + position,
            Sha256 = Hash(record)
        }).ToArray();
        Write("record-index.json", new { Path = "records.json", Sha256 = recordsHash, Records = index });
        var originals = data.Records.ToDictionary(record => (record.Table, record.Id));
        var links = index.ToDictionary(entry => (entry.Table, entry.Id), entry => JsonSerializer.SerializeToNode(new
        {
            entry.Table, entry.Id, Path = "records.json", FileSha256 = recordsHash,
            entry.Index, entry.Pointer, entry.Sha256
        }, options)!);
        Assert.Equal(originals.Count, links.Count);
        for (var i = 0; i < data.Records.Count; i++)
        {
            var record = data.Records[i]; var link = links[(record.Table, record.Id)];
            Assert.Equal(i, link["Index"]!.GetValue<int>());
            Assert.Equal("/" + i, link["Pointer"]!.GetValue<string>());
        }
        var verified = new HashSet<EveStaticRecord>(ReferenceEqualityComparer.Instance);
        options = new(options);
        options.Converters.Add(new Link<EveStaticRecord>(record =>
        {
            var key = (record.Table, record.Id); Assert.Same(originals[key], record);
            var link = links[key];
            if (verified.Add(record)) Assert.Equal(link["Sha256"]!.GetValue<string>(), Hash(record));
            return link;
        }));

        // Records are full exactly once in records.json; every typed table and the Data.Records list use links.
        var dataHash = Write("admitted-data.json", data);
        var identity = JsonSerializer.SerializeToNode(new
        {
            Path = "admitted-data.json", Sha256 = dataHash,
            data.Binding, data.SubsetSha256, data.SourceManifestSha256
        }, options)!;
        Write("admitted-data-identity.json", identity);
        options = new(options);
        options.Converters.Add(new Link<AdmittedEveStaticData>(actual =>
        {
            Assert.Same(data, actual); return identity;
        }));

        var property = typeof(EveDeclarativeEffectPlan).GetProperty("InstancePlan",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        var plans = new List<EveFitInstancePlan>();
        void AddPlan(EveFitInstancePlan? plan)
        {
            if (plan is not null && !plans.Any(original => ReferenceEquals(original, plan))) plans.Add(plan);
        }
        AddPlan(fixture.Plan);
        AddPlan(fixture.Actual?.Plan?.InstancePlan);
        if (fixture.Actual?.Plan is { } effects)
            foreach (var expansion in effects.Expansions) AddPlan((EveFitInstancePlan?)property.GetValue(expansion));
        var planLinks = new Dictionary<EveFitInstancePlan, JsonNode>(ReferenceEqualityComparer.Instance);
        for (var i = 0; i < plans.Count; i++)
        {
            var plan = plans[i];
            Assert.Same(data, plan.Data);
            var name = i == 0 ? "instance-plan.json" : "instance-plan-" + i + ".json";
            var planHash = Write(name, plan);
            var planIdentity = JsonSerializer.SerializeToNode(new
            {
                IdentityIndex = i, Path = name, Sha256 = planHash,
                plan.InputSha256, plan.Binding, plan.SubsetSha256, plan.SourceManifestSha256
            }, options)!;
            planLinks.Add(plan, planIdentity);
        }
        Write("instance-plan-identities.json", plans.Select(plan => planLinks[plan]));
        options = new(options);
        options.Converters.Add(new Link<EveFitInstancePlan>(actual =>
        {
            var link = planLinks[actual]; var index = link["IdentityIndex"]!.GetValue<int>();
            Assert.Same(plans[index], actual); Assert.Same(data, actual.Data); return link;
        }));
        // Keep the complete result, including Plan, installation/hull results and every ordered diagnostic.
        Write("application.json", fixture.Actual);
        if (fixture.Actual?.Plan is { } application)
        {
            Write("expansion-instance-identities.json", application.Expansions.Select(expansion => new
            {
                expansion.SourceId, expansion.EffectId, InstancePlan = property.GetValue(expansion)
            }));
        }
    }

    private static string Hash(object value)
    {
        using var hash = SHA256.Create();
        using var stream = new CryptoStream(Stream.Null, hash, CryptoStreamMode.Write);
        JsonSerializer.Serialize(stream, value, new JsonSerializerOptions { Converters = { new Bits() } });
        stream.FlushFinalBlock(); return Convert.ToHexStringLower(hash.Hash!);
    }

    private sealed class Link<T>(Func<T, JsonNode> identity) : JsonConverter<T> where T : class
    {
        public override T Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => throw new NotSupportedException();
        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
            => identity(value).WriteTo(writer, options);
    }

    private sealed class Bits : JsonConverter<double>
    {
        public override double Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => throw new NotSupportedException();
        public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options)
            => writer.WriteStringValue(BitConverter.DoubleToUInt64Bits(value).ToString("x16"));
    }
}
