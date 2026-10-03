using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Integration.Tests.Host.Static;
using NEngine.Integration.Tests.Host.Static.Files;
using NEngine.Integration.Tests.Host.Static.Files.Explanation;
using NEngine.Integration.Tests.NativeFitting.Graph;
using NEngine.Integration.Tests.NativeFitting.Graph.Explanation;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.Cli.Explanation;

[Collection("T119Files")]
public sealed class EveNativeStaticExplanationCliTests(RealCliFixture real) : IClassFixture<RealCliFixture>
{
    [Theory]
    [InlineData("rifter-example-skills", false)]
    [InlineData("rifter-example-skills", true)]
    [InlineData("caracal-heavy-example-skills", false)]
    [InlineData("caracal-heavy-example-skills", true)]
    public async Task Real_process_preserves_complete_frozen_explanation_and_original_command(string name,
        bool reorder)
    {
        var fixture = real.Fixture;
        var request = fixture.Request(name);
        var rifter = name.StartsWith("rifter", StringComparison.Ordinal);
        EveNativeEffectSelection[] selections = rifter ? [new("module.gyro1", 89), new("module.gyro1", 92)]
            : [new("ship", 1024), new("ship", 5131)];
        StaticAttributeQuery[] roots = rifter ? [new("module.gun1", 64), new("module.gun2", 51), new("ship", 37)]
            : [new("charge.launcher1", 37), new("charge.launcher2", 281), new("ship", 37)];
        if (reorder)
        {
            var node = JsonNode.Parse(request)!;
            node["items"] = new JsonArray(node["items"]!.AsArray().Select(i => i!.DeepClone()).Reverse().ToArray());
            request = InstanceFixture.Bytes(node);
            Array.Reverse(selections); Array.Reverse(roots);
        }
        var service = new EveNativeStaticService(fixture.Data);
        var ordinary = ServiceAssertions.Check(service, request, selections, roots, real.Store);
        var expected = EveNativeStaticExplanation.ExplainInitialEvaluation(service, request, selections, roots);
        var explanation = Assert.IsType<EveNativeQueryExplanation>(expected.Explanation);
        ServiceAssertions.Evaluation(ordinary.Evaluation!, explanation.Evaluation);
        var frozen = NativeGraphOracle.Assemble(explanation.Query.InstancePlan, real.Store, selections);
        var verified = ExplanationAssertions.Check(explanation.Query, frozen.Graph, frozen.Bindings);
        Assert.Equal(verified.Events.Select(e => e.ReplayEvent), explanation.Events.Select(e => e.ReplayEvent));
        Assert.Equal(verified.Slots.Select(s => s.ReplaySlot), explanation.Slots.Select(s => s.ReplaySlot));
        Assert.Contains(explanation.Events, e => e.Modifier is not null);
        Assert.Equal(3, explanation.Reads.Count);
        using var files = new FileFixture(fixture.Original, request, selections, roots);
        var before = files.Snapshot();
        var process = await FileFixture.Process(ExplanationFilesAssertions.Arguments(files));
        ExplanationFilesAssertions.Output(expected, process.ExitCode, process.Output);
        var host = ExplanationFilesAssertions.Explain(files);
        Assert.Equal(host.ExitCode, process.ExitCode); Assert.Equal(host.Output, process.Output);
        var originalProcess = await FileFixture.Process(files.Arguments);
        FileFixture.Output(ordinary, originalProcess.ExitCode, originalProcess.Output);
        files.Unchanged(before);
    }

    [Theory]
    [InlineData("unknown", "--unknown", "Unknown option.")]
    [InlineData("duplicate", "--manifest", "Duplicate option.")]
    [InlineData("missing", "--manifest", "Missing required option.")]
    [InlineData("empty", "--binding", "Missing explicit path.")]
    [InlineData("missing-value", "--binding", "Missing explicit path.")]
    [InlineData("option-as-value", "--binding", "Missing explicit path.")]
    public async Task Shared_parser_preserves_argument_bytes(string kind, string field, string detail)
    {
        string[] arguments = kind switch
        {
            "unknown" => ["native-static-explain", "--unknown", "path"],
            "duplicate" => ["native-static-explain", "--manifest", "a", "--manifest", "b"],
            "empty" => ["native-static-explain", "--binding", ""],
            "missing-value" => ["native-static-explain", "--binding"],
            "option-as-value" => ["native-static-explain", "--binding", "--request"],
            _ => ["native-static-explain"]
        };
        var actual = await FileFixture.Process(arguments);
        Assert.Equal(2, actual.ExitCode);
        Assert.Equal(NEngine.Host.Static.Files.EveNativeStaticFiles.RejectArguments(field, detail).Output,
            actual.Output);
        arguments[0] = "native-static";
        var original = await FileFixture.Process(arguments);
        Assert.Equal(original.ExitCode, actual.ExitCode); Assert.Equal(original.Output, actual.Output);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(7)]
    [InlineData(9)]
    public async Task Each_of_the_five_options_remains_required_exactly_once(int index)
    {
        string[] complete = ["native-static-explain", "--manifest", "m", "--data-root", "d", "--binding", "b",
            "--request", "r", "--queries", "q"];
        var missing = complete.Where((_, i) => i != index && i != index + 1).ToArray();
        var missingResult = await FileFixture.Process(missing);
        Assert.Equal(2, missingResult.ExitCode);
        Assert.Equal(NEngine.Host.Static.Files.EveNativeStaticFiles
            .RejectArguments(complete[index], "Missing required option.").Output, missingResult.Output);
        var duplicate = complete.Concat(new[] { complete[index], "again" }).ToArray();
        var duplicateResult = await FileFixture.Process(duplicate);
        Assert.Equal(2, duplicateResult.ExitCode);
        Assert.Equal(NEngine.Host.Static.Files.EveNativeStaticFiles
            .RejectArguments(complete[index], "Duplicate option.").Output, duplicateResult.Output);
    }
}
