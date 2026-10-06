using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Host.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Reference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.BurstJammers;

public sealed class BurstJammerHostTests
{
    [Theory]
    [InlineData(580, true, false)] [InlineData(580, true, true)]
    [InlineData(580, false, false)] [InlineData(580, false, true)]
    [InlineData(40694, true, false)] [InlineData(40694, true, true)]
    [InlineData(40694, false, false)] [InlineData(40694, false, true)]
    public void Default_scope6_both_modes_preserve_all_roots(int type, bool active, bool explain)
        => new BurstJammerFixture(type, active).Check(f =>
        {
            f.Admit(); var reference = f.Observe(); Assert.Null(reference.Failure);
            var service = new EveNativeStaticService(f.Data); var completed = new List<string>();
            foreach (var batch in reference.Snapshot!.EvaluationKeys.Select(FrozenFitReference.Root).Chunk(256))
            {
                EveOrdinaryQualificationResult qualification; AdmittedEveNativeQuery query;
                EveNativeQueryEvaluation evaluation;
                if (explain)
                {
                    var result = service.ExplainOrdinaryInitialEvaluation(f.Input, batch);
                    f.HostActual = result; f.HostInstancePlan = result.InstanceAdmission.Plan;
                    f.Actual = result.Application; Assert.Equal(EveNativeStaticState.Evaluated, result.State);
                    query = result.GraphAdmission!.Query!; evaluation = result.Explanation!.Evaluation;
                    qualification = result.Qualification!; Assert.Same(query, result.Explanation.Query);
                    Assert.Equal(batch.Length, result.Explanation.Reads.Count);
                }
                else
                {
                    var result = service.EvaluateOrdinary(f.Input, batch); f.Actual = result.Application;
                    f.HostActual = result; f.HostInstancePlan = result.InstanceAdmission.Plan;
                    Assert.Equal(EveNativeStaticState.Evaluated, result.State);
                    query = result.GraphAdmission!.Query!; evaluation = result.Evaluation!;
                    qualification = result.Qualification!;
                }
                BurstJammerComparisons.Coverage(reference.Analysis, f.Actual!);
                BurstJammerComparisons.Evaluation(reference, query, evaluation);
                ReferenceProjection.Edges(reference.Snapshot, query);
                completed.AddRange(query.Queries.Select(q => q.ItemId + "/" + q.AttributeId));
                BurstJammerComparisons.NoTargetEdges(f, f.Actual!.Plan!, active);
                Assert.Same(f.Data, query.InstancePlan.Data); Assert.NotSame(f.Plan, query.InstancePlan);
                Assert.Same(f.HostInstancePlan, query.InstancePlan);
                Assert.Equal(StaticDataFixture.Hash(f.Input), query.InputSha256);
                Assert.Equal(f.Data.Binding, query.Binding); Assert.Equal(f.Data.SubsetSha256, query.SubsetSha256);
                Assert.Equal(f.Data.SourceManifestSha256, query.SourceManifestSha256);
                Assert.Equal(6, (int)qualification.Scope); Assert.True(qualification.PermitsUserReads);
                Assert.Null(qualification.Failure); Assert.Empty(qualification.Diagnostics);
                Assert.Empty(qualification.Warnings);
                Assert.Equal(reference.Analysis.Resources.Count, qualification.Resources.Count);
                for (var i = 0; i < qualification.Resources.Count; i++)
                {
                    var expected = reference.Analysis.Resources[i]; var actual = qualification.Resources[i];
                    Assert.Equal(expected.Id, actual.Id); Assert.Equal(expected.Unit, actual.Unit);
                    StaticDataFixture.Bits(expected.Used, actual.Used);
                    StaticDataFixture.Bits(expected.Capacity, actual.Capacity);
                    StaticDataFixture.Bits(expected.Remaining, actual.Remaining);
                    Assert.Equal(expected.WithinCapacity, actual.WithinCapacity); Assert.NotEmpty(actual.Sources);
                }
                Assert.IsType<EveOrdinaryEmptyDroneBay>(qualification.DroneBay);
            }
            Assert.Equal(reference.Snapshot.EvaluationKeys, completed);
        });

    [Theory]
    [InlineData("skill", false)] [InlineData("skill", true)]
    [InlineData("state", false)] [InlineData("state", true)]
    [InlineData("metadata", false)] [InlineData("metadata", true)]
    public void Real_rejections_preserve_application_noPlan_and_full_diagnostics(string kind, bool explain)
        => new BurstJammerFixture().Check(f =>
        {
            if (kind == "skill") f.Request["skills"]!.AsObject().Remove("3427");
            if (kind == "state") f.Edit("typeDogma", f.Type, r => r["dogmaEffects"]!.AsArray()
                .Single(e => e!["effectID"]!.GetValue<int>() == 6714)!["isDefault"] = false);
            if (kind == "metadata") f.Edit("dogmaEffects", 6714, r => r["isOffensive"] = false);
            f.Admit(); var reference = f.Observe();
            Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
            var service = new EveNativeStaticService(f.Data);
            if (explain)
            {
                var result = service.ExplainOrdinaryInitialEvaluation(f.Input, [new("ship", 9, true)]);
                f.HostActual = result; f.HostInstancePlan = result.InstanceAdmission.Plan;
                f.Actual = result.Application; Assert.Equal(EveNativeStaticState.ApplicationRejected, result.State);
                Assert.Null(result.GraphAdmission); Assert.Null(result.Explanation); Assert.Null(result.Qualification);
            }
            else
            {
                var result = service.EvaluateOrdinary(f.Input, [new("ship", 9, true)]);
                f.HostActual = result; f.HostInstancePlan = result.InstanceAdmission.Plan;
                f.Actual = result.Application; Assert.Equal(EveNativeStaticState.ApplicationRejected, result.State);
                Assert.Null(result.GraphAdmission); Assert.Null(result.Evaluation); Assert.Null(result.Qualification);
            }
            Assert.Null(f.Actual!.Plan); Assert.NotNull(f.Actual.Error);
            Assert.Equal(kind == "skill" ? "SKILL_REQUIRED" : kind == "state"
                ? "MODULE_ACTIVE_STATE_UNRESOLVED" : "STATIC_BURST_JAMMER_METADATA", f.Actual.Error.Code);
            BurstJammerComparisons.Coverage(reference.Analysis, f.Actual);
        });
}

internal static class BurstJammerRecording
{
    private static readonly object Gate = new();
    private static readonly long Limit = long.TryParse(Environment.GetEnvironmentVariable(
        "NENGINE_T196_CAPTURE_BYTES"), out var configured) ? configured : 64 * 1024 * 1024;
    private static long bodyRemaining = Limit - 65 * 1024;
    private static long diagnosticRemaining = 64 * 1024;
    private static long markerRemaining = 1024;

    // This is one process/run balance, not a fresh allowance for each theory row or captured file.
    internal static void Bytes(string output, string name, byte[] bytes)
    {
        using var file = Open(output, name); file.Write(bytes);
    }

    internal static void Text(string output, string name, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        lock (Gate)
        {
            var count = (int)Math.Min(bytes.Length, diagnosticRemaining); diagnosticRemaining -= count;
            var path = Path.Combine(output, name); Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var file = File.Create(path); file.Write(bytes.AsSpan(0, count));
            if (count != bytes.Length) Marker(output, "diagnostic text truncated; original exception is rethrown");
        }
    }

    private static void Marker(string output, string reason)
    {
        // Quota/IO failures are partial evidence; they never replace the original test outcome.
        var bytes = Encoding.UTF8.GetBytes(reason);
        var count = (int)Math.Min(bytes.Length, markerRemaining); markerRemaining -= count;
        if (count == 0) return;
        Directory.CreateDirectory(output);
        using var file = new FileStream(Path.Combine(output, "capture-incomplete.txt"), FileMode.Append);
        file.Write(bytes.AsSpan(0, count));
    }

    private static Stream Open(string output, string name)
    {
        var path = Path.Combine(output, name); Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return new Limited(File.Create(path), output);
    }

    private sealed class Limited(Stream file, string output) : Stream
    {
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => file.Length;
        public override long Position { get => file.Position; set => throw new NotSupportedException(); }
        public override void Flush() => file.Flush();
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));
        public override void Write(ReadOnlySpan<byte> buffer)
        {
            lock (Gate)
            {
                if (buffer.Length > bodyRemaining)
                {
                    Marker(output, "shared run capture quota reached; capture is incomplete");
                    throw new IOException("T196 shared run capture quota exhausted.");
                }
                bodyRemaining -= buffer.Length;
                file.Write(buffer);
            }
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) file.Dispose(); base.Dispose(disposing);
        }
    }

    internal static void Save(BurstJammerFixture fixture)
    {
        var data = fixture.Data;
        if (data is null) return; // Admission has not produced data; complete raw inputs are already saved.
        var options = new JsonSerializerOptions { Converters = { new Bits() } };
        string Write(string name, object? value)
        {
            var path = Path.Combine(fixture.Output, name);
            using (var file = Open(fixture.Output, name)) JsonSerializer.Serialize(file, value, options);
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
        AddPlan(fixture.HostInstancePlan);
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
        Write("host.json", fixture.HostActual);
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
