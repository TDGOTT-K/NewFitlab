using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Check;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class MutationTests
{
    private static readonly string Root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
    private static string EftOf(string id) => CaseFiles.ReadCase(Path.Combine(Root, "cases/fits", id + ".json")).Eft;
    private static Eft.Result Parse(string eft) => Eft.Parse(Shared.Data, eft, SkillProfile.AllFive);

    private static FitMutationRequest? Mutation(FitMutation? m) => m is null ? null
        : new(m.BaseTypeId, m.MutaplasmidTypeId,
            m.Values.Select(v => new FitMutationRollRequest(v.Key, v.Value)).ToArray());
    private static FitEvalRequest Request(FitInput f) => new(FitEvalContract.Version, f.HullTypeId,
        f.Modules.Select(m => new FitModuleRequest(m.Rack, m.Index, m.TypeId, m.State, m.ChargeTypeId,
            Mutation(m.Mutation))).ToArray(), f.Drones.Select(d => new FitDroneRequest(d.Index, d.TypeId,
                d.Count, d.Active, Mutation(d.Mutation))).ToArray(), f.Implants, f.Boosters, f.Skills);

    [Theory]
    [InlineData("mut-webifier-min")]
    [InlineData("mut-webifier-max")]
    [InlineData("mut-webifier-mixed")]
    [InlineData("mut-light-drone-max")]
    [InlineData("mut-light-drone-min")]
    [InlineData("mut-armor-repairer-mixed")]
    public async Task CompleteRollsSurviveNativeSyntaxAndResultNameAliases(string id)
    {
        var eft = EftOf(id);
        var parsed = Parse(eft);
        Assert.Empty(parsed.Errors);
        var fit = parsed.Fit!;
        var mutation = id.Contains("drone", StringComparison.Ordinal)
            ? Assert.Single(fit.Drones).Mutation! : Assert.Single(fit.Modules, m => m.Mutation is not null).Mutation!;
        Assert.True(Shared.Data.IsMutationResultType(mutation.ResultTypeId));
        Assert.False(Shared.Data.IsMutationResultType(mutation.BaseTypeId));
        var basis = Shared.Data.Name(Shared.Data.Type(mutation.BaseTypeId));
        var result = Shared.Data.Name(Shared.Data.Type(mutation.ResultTypeId));
        var header = eft.IndexOf("\n[1]", StringComparison.Ordinal);
        var alias = eft[..header].Replace(basis, result, StringComparison.Ordinal) + eft[header..];
        var first = FitCompiler.Compile(Shared.Data, fit).Evaluate();
        var second = FitCompiler.Compile(Shared.Data, Parse(alias).Fit!).Evaluate();
        foreach (var (path, values) in first.Items) Assert.Equal(values, second.Items[path]);
        var source = CaseFiles.ReadCase(Path.Combine(Root, "cases/fits", id + ".json"));
        fit = CaseFiles.WithStates(fit, source.States, source.DroneActive);
        var compiled = FitCompiler.Compile(Shared.Data, fit);
        var direct = compiled.Evaluate();
        var capacitor = FitCapacitorUsage.Compute(compiled, direct);
        await using var host = new ScenarioStdioClient();
        await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        var request = Request(fit);
        var actual = (await host.Query("fit.evaluate", request))["result"]!;
        var tool = await mcp.Tool("fit.evaluate", request);
        Assert.True(JsonNode.DeepEquals(actual, tool["structuredContent"]));
        Assert.True(JsonNode.DeepEquals(actual, JsonNode.Parse((string)tool["content"]![0]!["text"]!)));
        var response = actual.Deserialize<FitEvalResponse>(FitEvalContract.Json)!;
        Assert.Equal(direct.Stats, response.Stats); Assert.Equal(direct.Issues, response.Issues);
        foreach (var (path, values) in direct.Items) Assert.Equal(values, response.Items[path]);
        Assert.Null(response.StatInfo); Assert.Contains("cap.stability", response.Unsupported);
        var mutatedPath = fit.Drones.Count > 0 ? "drone:0"
            : FitInput.Path(fit.Modules.Single(m => m.Mutation is not null));
        foreach (var (attribute, value) in CaseFiles.ReadReference(Root, "pyfa", id)!.Items[mutatedPath])
            Assert.True(CaseFiles.ReadTolerance(Root).Close(attribute.ToString(), value,
                response.Items[mutatedPath][attribute]));
        var cap = new CapacitorUsageRequest(CapacitorUsage.Version, request);
        var usage = (await host.Query("fit.capacitorUsage", cap))["result"]!;
        Assert.Equal(capacitor.Complete, (bool)usage["complete"]!);
        Assert.Equal(capacitor.TotalOwnUsageGjPerSecond, (double?)usage["totalOwnUsageGjPerSecond"]);
        Assert.Equal(capacitor.KnownOwnUsageSubtotalGjPerSecond,
            (double)usage["knownOwnUsageSubtotalGjPerSecond"]!);
        Assert.True(JsonNode.DeepEquals(usage, (await mcp.Tool("fit.capacitorUsage", cap))["structuredContent"]));
        Assert.True(JsonNode.DeepEquals(usage, JsonSerializer.SerializeToNode(
            new CapacitorUsage(new(Shared.Data)).Project(cap), FitEvalContract.Json)));
        foreach (var row in usage["modules"]!.Deserialize<CapacitorUsageModule[]>(FitEvalContract.Json)!
            .Where(r => r.Status == "available"))
        {
            Assert.Equal(direct.Items[row.Path][row.Source!.DischargeAttributeId!.Value], row.CostGjPerActivation);
            var rule = capacitor.Modules.Single(m => m.Path == row.Path);
            Assert.Equal(row.CostGjPerActivation, rule.CostGjPerActivation);
            Assert.Equal(row.CycleSeconds, rule.CycleSeconds);
            Assert.Equal(row.OwnUsageGjPerSecond, rule.OwnUsageGjPerSecond);
        }
    }

    [Theory]
    [InlineData("below")]
    [InlineData("above")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("missing")]
    [InlineData("duplicate")]
    [InlineData("unknown")]
    [InlineData("extra")]
    public void AdmissionRejectsInvalidRollsWithoutClamping(string invalid)
    {
        var parsed = Parse(EftOf("mut-webifier-min")).Fit!;
        var mutation = Assert.Single(parsed.Modules, m => m.Mutation is not null).Mutation!;
        var values = mutation.Values.Select(a => new TypeAttribute(a.Key, a.Value)).ToList();
        var index = values.FindIndex(a => a.AttributeId == 20); // negative web strength exercises reversed bounds
        var current = values[index].Value;
        if (invalid == "below") values[index] = new(20, Math.BitDecrement(current));
        else if (invalid == "above")
        {
            var max = Parse(EftOf("mut-webifier-max")).Fit!.Modules.Single(m => m.Mutation is not null).Mutation!;
            values[index] = new(20, Math.BitIncrement(max.Values[20]));
        }
        else if (invalid == "NaN") values[index] = new(20, double.NaN);
        else if (invalid == "Infinity") values[index] = new(20, double.PositiveInfinity);
        else if (invalid == "missing") values.RemoveAt(index);
        else if (invalid == "duplicate") values.Add(values[index]);
        else if (invalid == "extra") values.Add(new(999999, current));
        else values[index] = new(999999, current);
        Assert.False(FitMutation.TryCreate(Shared.Data, mutation.BaseTypeId, mutation.MutaplasmidTypeId,
            values, out var rejected, out var error));
        Assert.Null(rejected);
        Assert.StartsWith("MUTATION_", error);
        var request = Request(parsed);
        var bad = Mutation(mutation)! with
            { Rolls = values.Select(v => new FitMutationRollRequest(v.AttributeId, v.Value)).ToArray() };
        request = request with { Modules = request.Modules.Select(m => m.Mutation is null ? m
            : m with { Mutation = bad }).ToArray() };
        var fault = Assert.Throws<RpcFault>(() => new FitEvaluator(new(Shared.Data)).Evaluate(request));
        Assert.Equal(-32602, fault.Code); Assert.Equal(error, fault.Message);
    }

    [Fact]
    public async Task StructuredMutationAdmissionAndDiscoveryStayStrictForBothItemRoles()
    {
        await using var host = new ScenarioStdioClient();
        await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        var tools = (await mcp.Query("tools/list", new { }))["result"]!["tools"]!.AsArray();
        var schema = tools.Single(t => (string?)t!["name"] == "fit.evaluate")!["inputSchema"]!;
        Assert.True(JsonNode.DeepEquals(schema["properties"]!["modules"]!["items"]!["properties"]!["mutation"],
            schema["properties"]!["drones"]!["items"]!["properties"]!["mutation"]));
        var bad = JsonNode.Parse(File.ReadAllText(
            Path.Join(Root, "tests/fixtures/fit-eval-v1/mutation-errors.json")))!;
        foreach (var id in new[] { "mut-webifier-min", "mut-light-drone-min" })
        foreach (var row in bad.AsArray())
        {
            var source = CaseFiles.ReadCase(Path.Combine(Root, "cases/fits", id + ".json"));
            var fit = CaseFiles.WithStates(Parse(source.Eft).Fit!, source.States, source.DroneActive);
            var request = JsonSerializer.SerializeToNode(Request(fit), FitEvalContract.Json)!;
            var item = request[id.Contains("drone", StringComparison.Ordinal) ? "drones" : "modules"]!
                .AsArray().Single(n => n!["mutation"] is not null)!;
            if ((string?)row!["field"] == "typeId") item["typeId"] = row["value"]!.DeepClone();
            else if ((string?)row["field"] == "mutation")
            {
                if ((bool?)row["omit"] == true) item.AsObject().Remove("mutation"); else item["mutation"] = null;
                var key = id.Contains("drone", StringComparison.Ordinal) ? "active" : "state";
                if (row[key] is { } state) item[key] = state.DeepClone();
            }
            else item["mutation"]![row!["field"]!.GetValue<string>()] = row["value"]?.DeepClone();
            Assert.Equal(-32602, (int)(await host.Query("fit.evaluate", request))["error"]!["code"]!);
            Assert.True((await mcp.Tool("fit.evaluate", request))["isError"]!.GetValue<bool>());
            Assert.Equal(-32602, (int)(await host.Query("fit.capacitorUsage",
                new { schemaVersion = CapacitorUsage.Version, fit = request }))["error"]!["code"]!);
            if ((string?)row["field"] != "mutation") continue;
            var scenario = JsonNode.Parse(File.ReadAllText(Path.Join(Root,
                "tests/fixtures/combat-replay-v1/rifter.request.json")))!;
            scenario["ships"]![0]!["fit"] = request.DeepClone();
            var error = (await host.Query("scenario.open", scenario))["error"]!;
            Assert.Equal(-32602, (int)error["code"]!);
            Assert.StartsWith($"MUTATION_REQUIRED: typeId {item["typeId"]}", (string)error["message"]!);
            var ordinary = Request(Parse(source.Eft[..source.Eft.IndexOf("\n[1]", StringComparison.Ordinal)]
                .Replace(" [1]", "", StringComparison.Ordinal)).Fit!);
            Assert.NotNull((await host.Query("fit.evaluate", ordinary))["result"]);
            Assert.Null((await mcp.Tool("fit.evaluate", ordinary))["isError"]);
        }
    }

    [Theory]
    [InlineData("block")]
    [InlineData("reference")]
    [InlineData("duplicate")]
    [InlineData("orphan")]
    [InlineData("pair")]
    [InlineData("item")]
    [InlineData("number")]
    public void MalformedBlocksAreInputErrors(string invalid)
    {
        var eft = EftOf("mut-webifier-min");
        var block = eft.IndexOf("\n[1]", StringComparison.Ordinal);
        var bad = invalid switch
        {
            "block" => eft[..eft.LastIndexOf('\n')],
            "reference" => eft[..block].Replace("[1]", "[2]", StringComparison.Ordinal) + eft[block..],
            "duplicate" => eft + eft[block..],
            "orphan" => eft[..block].Replace(" [1]", "", StringComparison.Ordinal) + eft[block..],
            "pair" => eft.Replace("Unstable Stasis Webifier", "Unstable Damage Control", StringComparison.Ordinal),
            "item" => eft[..block].Replace("Stasis Webifier II", "Warp Scrambler II", StringComparison.Ordinal)
                + eft[block..],
            _ => eft + ", cpu nope",
        };
        Assert.Contains(Parse(bad).Errors, e => e.Contains("MUTATION_", StringComparison.Ordinal));
    }

    [Fact]
    public void SameResultInstancesHaveIndependentRollsAndKeepOfflineState()
    {
        var min = EftOf("mut-webifier-min");
        var max = EftOf("mut-webifier-max");
        var block = min.IndexOf("\n[1]", StringComparison.Ordinal);
        var secondBlock = max[max.IndexOf("\n[1]", StringComparison.Ordinal)..]
            .Replace("[1]", "[2]", StringComparison.Ordinal);
        var eft = min[..block] + "\nStasis Webifier II /offline [2]" + min[block..] + secondBlock;
        var parsed = Parse(eft);
        Assert.Empty(parsed.Errors);
        var fit = FitCompiler.Compile(Shared.Data, parsed.Fit!);
        var items = fit.Evaluate().Items;
        Assert.NotEqual(items["med:0"][20], items["med:1"][20]);
        Assert.Equal(ModuleState.Offline, fit.Items.Single(i => i.Path == "med:1").State);
        var module = parsed.Fit!.Modules.First(m => m.Mutation is not null);
        var invalid = parsed.Fit with { Modules = [module with { TypeId = module.Mutation!.BaseTypeId }] };
        var rejected = FitCompiler.Compile(Shared.Data, invalid);
        Assert.Contains(rejected.Issues, i => i.Code == "MUTATION_PAIR");
        Assert.DoesNotContain(rejected.Items, i => i.Kind == ItemKind.Module);
    }
}
