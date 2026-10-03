using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Integration.Tests.Host.Static;
using NEngine.Integration.Tests.Host.Static.Files;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.Cli;

[Collection("T119Files")]
public sealed class EveNativeStaticCliTests : IClassFixture<RealCliFixture>
{
    private readonly InstanceFixture fixture;
    private readonly RealCliFixture real;
    public EveNativeStaticCliTests(RealCliFixture real) { this.real = real; fixture = real.Fixture; }

    [Theory]
    [InlineData("rifter-example-skills", false)]
    [InlineData("rifter-example-skills", true)]
    [InlineData("caracal-heavy-example-skills", false)]
    [InlineData("caracal-heavy-example-skills", true)]
    public async Task Real_process_preserves_frozen_graph_order_bits_and_all_output(string name, bool reorder)
    {
        var request = fixture.Request(name);
        var rifter = name.StartsWith("rifter", StringComparison.Ordinal);
        EveNativeEffectSelection[] selections = rifter ? [new("module.gyro1", 89), new("module.gyro1", 92)]
            : [new("ship", 1024), new("ship", 5131)];
        StaticAttributeQuery[] roots = rifter ? [new("module.gun1", 64), new("module.gun2", 51), new("ship", 37)]
            : [new("charge.launcher1", 37), new("charge.launcher2", 281), new("ship", 37)];
        if (reorder)
        {
            var node = JsonNode.Parse(request)!;
            var items = node["items"]!.AsArray().Select(i => i!.DeepClone()).Reverse().ToArray();
            node["items"] = new JsonArray(items);
            request = InstanceFixture.Bytes(node);
            Array.Reverse(selections); Array.Reverse(roots);
        }
        using var files = new FileFixture(fixture.Original, request, selections, roots);
        var expected = ServiceAssertions.Check(new(fixture.Data), request, selections, roots, real.Store);
        Assert.Equal(EveNativeStaticState.Evaluated, expected.State);
        Assert.All(expected.Evaluation!.Results, v => Assert.Equal(StaticQueryStatus.Success, v.Status));
        Assert.Contains(expected.InstanceAdmission.Plan!.Definitions, d => d.Record.Sources.Count > 1);
        var before = files.Snapshot();
        var actual = await FileFixture.Process(files.Arguments);
        FileFixture.Output(expected, actual.ExitCode, actual.Output);
        var host = files.Run();
        Assert.Equal(actual.ExitCode, host.ExitCode); Assert.Equal(actual.Output, host.Output);
        files.Unchanged(before);
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("duplicate")]
    [InlineData("missing")]
    [InlineData("empty")]
    [InlineData("missing-value")]
    public async Task Actual_argument_rejection_is_one_host_error(string kind)
    {
        string[] args = kind switch
        {
            "unknown" => ["native-static", "--unknown", "path"],
            "duplicate" => ["native-static", "--manifest", "a", "--manifest", "b"],
            "empty" => ["native-static", "--binding", ""],
            "missing-value" => ["native-static", "--binding"],
            _ => ["native-static"]
        };
        var result = await FileFixture.Process(args);
        using var error = FileFixture.Error(result, 2, "Argument", "Argument");
        Assert.Equal(System.Text.Json.JsonValueKind.Null, error.RootElement.GetProperty("error")
            .GetProperty("path").ValueKind);
        var field = kind switch
        {
            "unknown" => "--unknown", "empty" or "missing-value" => "--binding", _ => "--manifest"
        };
        var detail = kind switch
        {
            "unknown" => "Unknown option.", "duplicate" => "Duplicate option.",
            "missing" => "Missing required option.", _ => "Missing explicit path."
        };
        Assert.Equal(NEngine.Host.Static.Files.EveNativeStaticFiles.RejectArguments(field, detail).Output,
            result.Output);
    }

    [Fact]
    public async Task Foundation_demo_remains_available()
    {
        var result = await FileFixture.Process("foundation-demo");
        Assert.Equal(0, result.ExitCode);
        using var json = System.Text.Json.JsonDocument.Parse(result.Output);
        Assert.Equal(System.Text.Json.JsonValueKind.Object, json.RootElement.ValueKind);
    }
}

public sealed class RealCliFixture : IDisposable
{
    private readonly string directory = Path.Combine(
        NEngine.Integration.Tests.EveStaticData.StaticDataFixture.Root, "artifacts", "T119",
        Guid.NewGuid().ToString("N"));
    internal InstanceFixture Fixture { get; } = new();
    internal NEngine.Core.Data.SdeStore Store { get; }
    public RealCliFixture() => Store = Fixture.Store(directory);
    public void Dispose() => Directory.Delete(directory, true);
}
