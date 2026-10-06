using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Exploration;

// Serialization control only: no EveFitting, graph evaluation, Store or Import invocation.
public sealed class ExplorationRecordingTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Complete_capture_stages_preserve_null_and_present_application_plan(bool hasPlan)
    {
        var files = InstanceFixture.Control();
        var data = files.Admit(); var request = InstanceFixture.BasicRequest();
        var admitted = EveFitInstanceAdmission.Compile(InstanceFixture.Bytes(request), data);
        Assert.Null(admitted.Error); var instances = Assert.IsType<EveFitInstancePlan>(admitted.Plan);
        var plan = Create<EveOrdinaryEffectPlan>(instances, new List<EveDeclarativeEffectPlan>(),
            new List<EveOrdinaryEffectCoverage>(), new List<EveDeclarativeSemanticBinding>());
        var error = hasPlan ? null : new EveOrdinaryEffectError(EveOrdinaryEffectFailure.Declaration,
            "RECORDING_CONTROL", "control", Declaration: new(EveDeclarativeFailure.Source,
                "RECORDING_CONTROL", "control", null, "Serialization control only.", data.Records[0]));
        var actual = Create<EveOrdinaryEffectResult>(hasPlan ? plan : null, error,
            new List<EveOrdinaryEffectCoverage>(), new List<EveDeclarativeSemanticBinding>());
        // Bypass the real full-store constructor: only the failure writer uses these minimal admitted objects.
        var fixture = (ExplorationFixture)RuntimeHelpers.GetUninitializedObject(typeof(ExplorationFixture));
        var output = Path.Combine(StaticDataFixture.Root, "docs/requests/T195/testing/runtime",
            "recording-control-" + Guid.NewGuid().ToString("N"));
        Set(fixture, "Files", files); Set(fixture, "Request", request); Set(fixture, "Edits", new List<object>());
        Set(fixture, "Data", data); Set(fixture, "Plan", instances); Set(fixture, "Actual", actual);
        Set(fixture, "Output", output);
        typeof(ExplorationFixture).GetMethod("SaveFailure", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(fixture, [new InvalidOperationException("Explicit serialization control; not a native FAIL.")]);
        var captured = Read("application.json");
        Assert.Equal(hasPlan, captured!["Plan"] is not null);
        Assert.Equal(hasPlan, captured["Succeeded"]!.GetValue<bool>());
        Assert.Equal(typeof(EveOrdinaryEffectResult).GetProperties().Select(p => p.Name),
            captured.AsObject().Select(p => p.Key));
        Ordered(JsonNode.Parse(ExplorationFixture.Json(actual)), Expand(captured));
        Ordered(JsonNode.Parse(ExplorationFixture.Json(data)), Expand(Read("admitted-data.json")));
        Ordered(JsonNode.Parse(ExplorationFixture.Json(instances)), Expand(Read("instance-plan.json")));
        Assert.Single(Directory.GetFiles(output, "instance-plan.json"));
        Assert.Single(Directory.GetFiles(output, "admitted-data.json"));
        Assert.Single(Directory.GetFiles(output, "records.json"));
        Assert.True(Directory.EnumerateFiles(output, "*", SearchOption.AllDirectories)
            .Sum(p => new FileInfo(p).Length) < 256 * 1024);

        JsonNode? Read(string name) => JsonNode.Parse(File.ReadAllBytes(Path.Combine(output, name)));
        JsonNode? Expand(JsonNode? node)
        {
            if (node is JsonArray array) return new JsonArray(array.Select(Expand).ToArray());
            if (node is not JsonObject obj) return node?.DeepClone();
            if (obj.ContainsKey("Path") && obj.ContainsKey("Sha256") && (obj.Count == 2 || obj.Count == 7))
            {
                var bytes = File.ReadAllBytes(Path.Combine(output, obj["Path"]!.GetValue<string>()));
                var root = JsonNode.Parse(bytes)!;
                if (obj.Count == 2)
                {
                    Assert.Equal(obj["Sha256"]!.GetValue<string>(), StaticDataFixture.Hash(bytes));
                    return Expand(root);
                }
                Assert.Equal(obj["ArchiveSha256"]!.GetValue<string>(), StaticDataFixture.Hash(bytes));
                var index = obj["Index"]!.GetValue<int>(); var record = root[index]!;
                Assert.Equal("/" + index, obj["Pointer"]!.GetValue<string>());
                Assert.Equal((EveStaticTable)obj["Table"]!.GetValue<int>(), data.Records[index].Table);
                Assert.Equal(obj["Id"]!.GetValue<int>(), data.Records[index].Id);
                Assert.Equal(obj["Sha256"]!.GetValue<string>(),
                    StaticDataFixture.Hash(System.Text.Encoding.UTF8.GetBytes(record.ToJsonString())));
                return record.DeepClone();
            }
            return new JsonObject(obj.Select(p => KeyValuePair.Create(p.Key, Expand(p.Value))));
        }
    }

    private static T Create<T>(params object?[] arguments)
        => (T)typeof(T).GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic)
            .Single(c => c.GetParameters().Length == arguments.Length).Invoke(arguments);

    private static void Set(ExplorationFixture fixture, string name, object value)
        => typeof(ExplorationFixture).GetField("<" + name + ">k__BackingField",
            BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(fixture, value);

    private static void Ordered(JsonNode? expected, JsonNode? actual)
    {
        if (expected is JsonObject obj)
        {
            var other = Assert.IsType<JsonObject>(actual);
            Assert.Equal(obj.Select(p => p.Key), other.Select(p => p.Key));
            foreach (var (key, value) in obj) Ordered(value, other[key]);
        }
        else if (expected is JsonArray array)
        {
            var other = Assert.IsType<JsonArray>(actual); Assert.Equal(array.Count, other.Count);
            for (var i = 0; i < array.Count; i++) Ordered(array[i], other[i]);
        }
        else Assert.Equal(expected?.ToJsonString(), actual?.ToJsonString());
    }
}
