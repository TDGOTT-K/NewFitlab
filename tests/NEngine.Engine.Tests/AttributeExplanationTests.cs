using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Check;
using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Host.Fitting;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class AttributeExplanationTests
{
    [Theory]
    [InlineData("sensor-kestrel-stacking", 211)]
    [InlineData("warp-stacking-implant", 600)]
    [InlineData("act-rifter-ab", 37)]
    [InlineData("cargo-rig", 283)]
    public void PinnedFitEventsPreserveCanonicalOrderValuesAndCompilerAttribution(string id, int attribute)
    {
        var request = Request(id, $"ship:{attribute}"); var compiled = Compile(request);
        var result = compiled.Evaluate();
        var actual = new AttributeExplanation(new(Shared.Data)).Explain(request);
        Assert.Equal("available", actual.Status); Assert.Null(actual.UnavailableReason);
        Assert.True(actual.ReplayMatchesFinalBits);
        Assert.Equal(result.Attribute("ship", attribute), actual.FinalValue);
        Assert.Equal(Shared.Data.SourceSha256, actual.DataSourceSha256);
        Assert.Equal(Shared.Data.Build, actual.DataBuild);
        var target = new ItemAttribute(1, attribute); var slot = compiled.Slots[target];
        var replay = AttributeEvaluationReplay.ReplayInitialEvaluation(compiled.Program!);
        Assert.Equal(replay.Slots[slot].Value, actual.ReplayFinal);
        var expected = replay.Events.Where(e => e.Slot == slot).ToArray();
        Assert.Equal(expected.Length, actual.Events.Count);
        for (var i = 0; i < expected.Length; i++)
        {
            var a = actual.Events[i]; var e = expected[i];
            Assert.Equal(e.Kind.ToString(), a.Kind); Assert.Equal(e.ModifierId, a.ModifierId);
            Assert.Equal(e.SourceKind?.ToString(), a.SourceKind); Assert.Equal(e.NodeIndex, a.NodeIndex);
            Assert.Equal(e.FormulaOperation?.ToString(), a.FormulaOperation); Assert.Equal(e.Fault.ToString(), a.Fault);
            Assert.Equal((e.Input, e.Operand, e.Factor, e.Penalty, e.Result, e.Group, e.Rank),
                (a.Input, a.Operand, a.Factor, a.Penalty, a.Result, a.Group, a.Rank));
            if (e.ModifierId is { } modifier)
            {
                var edge = compiled.Edges.Single(edge => edge.Target == target && edge.Id == modifier);
                var source = compiled.Items[edge.SourceItem]; Assert.Equal(source.Index, a.SourceItemIndex);
                Assert.Equal(source.TypeId, a.SourceTypeId); Assert.Equal(source.Path, a.SourceItemPath);
                Assert.Equal(edge.EffectId, a.EffectId); Assert.Equal(edge.Operation.ToString(), a.Operation);
                Assert.Equal(Shared.Data.Name(Shared.Data.Effect(edge.EffectId)), a.EffectName);
                Assert.Equal(e.Kind == AttributeReplayKind.Source
                    ? edge.Penalized ?? StackingRules.Penalized(source, edge.Operation) : (bool?)null,
                    a.SourceEligible);
            }
            if (e.RelatedSlot is { } read)
            {
                var key = compiled.Slots.Single(pair => pair.Value == read).Key;
                Assert.Equal(new(read, key.Item, compiled.Items[key.Item].Path, compiled.Items[key.Item].TypeId,
                    compiled.Items[key.Item].Kind.ToString(), key.Attribute), a.RelatedTarget);
            }
        }
        if (id == "act-rifter-ab") Assert.Contains(actual.Events, e => e.FormulaOperation == "Divide");
        if (id == "sensor-kestrel-stacking") Assert.Contains(actual.Events, e => e.Rank == 1 && e.Penalty < 1);
        if (id == "cargo-rig") Assert.DoesNotContain(actual.Events, e => e.Kind == "Apply");
    }

    [Fact]
    public void SyntheticFaultMissingFinalMismatchAndNoProgramNeverInventSuccessfulValues()
    {
        var request = Request("cargo-rig", "ship:38"); var fit = Compile(request);
        var noProgram = new CompiledFit(fit.Data, fit.Items, fit.Edges, [], null, fit.Issues, fit.Layout);
        Assert.Equal("noCompiledProgram", Project(noProgram, noProgram.Evaluate()).UnavailableReason);
        var builder = new AttributeProgramBuilder();
        for (var i = 0; i < fit.Program!.SlotCount; i++)
        { var s = fit.Program.Slot(i); builder.AddSlot(s.BaseValue, s.HasBase, s.Stackable); }
        var key = new ItemAttribute(1, 38);
        var edge = new Edge(key, ModifierOperation.PostDivide, default, [new(FormulaOp.Constant, 0)], 0, 59, 0);
        builder.AddConstantModifier(fit.Slots[key], edge.Id, edge.Operation, false, 0, 0);
        var faulted = new CompiledFit(fit.Data, fit.Items, [edge], fit.Slots.ToDictionary(),
            builder.Build().Program, [], fit.Layout);
        var actual = Project(faulted, faulted.Evaluate()); Assert.Equal("unavailable", actual.Status);
        Assert.Equal("replayFault:DivideByZero", actual.UnavailableReason); Assert.Null(actual.FinalValue);
        Assert.Null(actual.ReplayFinal); Assert.Null(actual.ReplayMatchesFinalBits); Assert.NotEmpty(actual.Events);
        var result = fit.Evaluate(); result.Items["ship"].Remove(38);
        Assert.Equal("missingFinalValue", Project(fit, result).UnavailableReason);
        result.Items["ship"][38] = 123;
        Assert.False(Project(fit, result).ReplayMatchesFinalBits);
        result.Items["ship"][38] = double.NaN;
        Assert.Equal("nonFiniteFinal", Project(fit, result).UnavailableReason);
        static AttributeExplanationResponse Project(CompiledFit f, FitResult r)
            => AttributeExplanation.Project("ship:38", "ship", 38, f, r);
    }

    [Fact]
    public async Task RealChildHostMcpSchemaAndUnchangedDefaultFitAgree()
    {
        await using var host = new ScenarioStdioClient(); await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        var contract = JsonNode.Parse(File.ReadAllText(Path.Join(ScenarioStdioClient.Root,
            "src/NEngine.Host/Fitting/fit-explain-v1.schema.json")))!["$defs"]!;
        var tools = (await mcp.Query("tools/list", new { }))["result"]!["tools"]!.AsArray();
        var schema = tools.Single(t => (string?)t!["name"] == "fit.explainAttribute")!["inputSchema"]!;
        Assert.True(JsonNode.DeepEquals(contract["request"]!["required"], schema["required"]));
        Assert.True(JsonNode.DeepEquals(contract["target"], schema["properties"]!["target"]));
        Assert.False(schema["additionalProperties"]!.GetValue<bool>());
        var input = Request("sensor-kestrel-stacking", "ship:211");
        var before = (await host.Query("fit.evaluate", input.Fit))["result"];
        foreach (var target in new[] { "ship:211", "char:352", "med:0:50", "ship:2147483647", "low:99:38" })
        {
            var request = input with { Target = target };
            var reply = (await host.Query("fit.explainAttribute", request))["result"]!;
            var tool = await mcp.Tool("fit.explainAttribute", request);
            Assert.True(JsonNode.DeepEquals(reply, tool["structuredContent"]));
            Assert.True(JsonNode.DeepEquals(reply, JsonNode.Parse((string)tool["content"]![0]!["text"]!)));
            Assert.Equal(contract["response"]!["required"]!.AsArray().Select(n => (string)n!).Order(),
                reply.AsObject().Select(p => p.Key).Order());
            Assert.Equal(target == "low:99:38" ? "notAdmitted" : target == "ship:2147483647"
                ? "unavailable" : "available", (string?)reply["status"]);
        }
        Assert.True(JsonNode.DeepEquals(before, (await host.Query("fit.evaluate", input.Fit))["result"]));
    }

    [Fact]
    public async Task StrictMalformedNullExtraDuplicateAndNoncanonicalRequestsRejectInBothTransports()
    {
        var good = JsonSerializer.SerializeToNode(Request("cargo-rig", "ship:38"), FitEvalContract.Json)!;
        var invalid = new List<JsonNode>();
        foreach (var key in new[] { "schemaVersion", "fit", "target" })
        { var missing = good.DeepClone(); missing.AsObject().Remove(key); invalid.Add(missing);
            var nil = good.DeepClone(); nil[key] = null; invalid.Add(nil); }
        foreach (var target in new[] { "", "ship", "ship:-1", "ship:+38", "ship:038", "ship:2147483648",
            "med:00:50", "med:2147483648:50", "cargo:0:38", "SHIP:38", "ship: 38", "ship:38\n" })
        { var bad = good.DeepClone(); bad["target"] = target; invalid.Add(bad); }
        foreach (var (key, value) in new[] { ("extra", "0"), ("schemaVersion", "\"bad\""), ("target", "1") })
        { var bad = good.DeepClone(); bad[key] = JsonNode.Parse(value); invalid.Add(bad); }
        await using var host = new ScenarioStdioClient(); await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        var duplicate = good.ToJsonString().Replace("\"target\":", "\"target\":\"ship:38\",\"target\":");
        foreach (var bad in invalid.Select(n => n.ToJsonString()).Append(duplicate))
        { using var raw = JsonDocument.Parse(bad);
            Assert.Equal(-32602, (int)(await host.Query("fit.explainAttribute", raw.RootElement))["error"]!["code"]!);
            Assert.True((await mcp.Tool("fit.explainAttribute", raw.RootElement))["isError"]!.GetValue<bool>()); }
    }

    private static CompiledFit Compile(AttributeExplanationRequest request)
        => FitCompiler.Compile(Shared.Data, new FitEvaluator(new(Shared.Data)).Admit(request.Fit));
    private static AttributeExplanationRequest Request(string id, string target)
    {
        var c = CaseFiles.ReadCase(Path.Join(ScenarioStdioClient.Root, "cases/fits", id + ".json"));
        var fit = CaseFiles.WithStates(Eft.Parse(Shared.Data, c.Eft, SkillProfile.AllFive).Fit!,
            c.States, c.DroneActive);
        return new(AttributeExplanation.Version, new(FitEvalContract.Version, fit.HullTypeId,
            fit.Modules.Select(m => new FitModuleRequest(m.Rack, m.Index, m.TypeId, m.State, m.ChargeTypeId)).ToArray(),
            fit.Drones.Select(d => new FitDroneRequest(d.Index, d.TypeId, d.Count, d.Active)).ToArray(),
            fit.Implants, fit.Boosters, fit.Skills), target);
    }
}
