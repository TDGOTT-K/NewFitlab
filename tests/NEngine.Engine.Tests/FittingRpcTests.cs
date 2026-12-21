using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class FittingRpcTests
{
    private static FittingRpcServer Server() => new(new FittingSession(Shared.Data));
    private static string Root => FindRoot();
    private static JsonNode Fixture(string name)
        => JsonNode.Parse(File.ReadAllText(Path.Combine(Root, "tests", "fixtures", "fit-eval-v1", name)))!;
    private static string Call(string method, object parameters, object? id = null)
        => JsonSerializer.Serialize(new { jsonrpc = "2.0", id, method, @params = parameters }, FitEvalContract.Json);

    internal static JsonNode RifterResponse()
    {
        var expected = Fixture("rifter.response.json");
        var stats = expected["stats"]!.AsObject();
        stats.Add("slots.high", 3); stats.Add("slots.med", 3); stats.Add("slots.low", 4);
        stats.Add("slots.rig", 3); stats.Add("slots.sub", 0);
        stats.Add("hardpoints.turret", 3); stats.Add("hardpoints.launcher", 2);
        return expected;
    }

    [Fact]
    public void GoldenJsonLocksTheUiContract()
    {
        var server = Server();
        var request = Fixture("rifter.request.json");
        var response = JsonNode.Parse(server.ProcessLine(Call("fit.evaluate", request, 2))!)!;
        Assert.Equal(2, response["id"]!.GetValue<int>());
        Assert.False(string.IsNullOrWhiteSpace(response["result"]!["engineVersion"]!.GetValue<string>()));
        response["result"]!["engineVersion"] = "__ENGINE_VERSION__";
        Assert.True(JsonNode.DeepEquals(RifterResponse(), response["result"]));
        var search = server.ProcessLine(Call("catalog.search", new { query = "rIfTeR", categoryId = 6 }, "search"));
        Assert.True(JsonNode.DeepEquals(Fixture("search.response.json"), JsonNode.Parse(search!)));
        foreach (var sample in Fixture("errors.json").AsArray())
            Assert.True(JsonNode.DeepEquals(sample!["response"],
                JsonNode.Parse(server.ProcessLine(sample["request"]!.GetValue<string>())!)));
    }

    [Fact]
    public void CompleteFitMatchesTypedEvaluationAndRetainsCargo()
    {
        var data = Shared.Data;
        var fit = Eft.Parse(data, "[Rifter, UI]\n200mm AutoCannon II,Hail S\n1MN Afterburner II\n"
            + "Damage Control II\nHobgoblin II x2\nZainou 'Gnome' Shield Management SM-703\n"
            + "Synth Blue Pill Booster", new SkillProfile(new Dictionary<int, int> { [3329] = 4 }, 5)).Fit!;
        fit = fit with { Modules = fit.Modules.Select(m => m with { State = ModuleState.Active }).ToArray() };
        var request = new FitEvalRequest(FitEvalContract.Version, fit.HullTypeId,
            fit.Modules.Select(m => new FitModuleRequest(m.Rack, m.Index, m.TypeId, m.State, m.ChargeTypeId)).ToArray(),
            fit.Drones.Select(d => new FitDroneRequest(d.Index, d.TypeId, d.Count, d.Active)).ToArray(),
            fit.Implants, fit.Boosters, fit.Skills, [new(587, 2), new(587, 1)]);
        var roundTrip = JsonSerializer.Deserialize<FitEvalRequest>(
            JsonSerializer.Serialize(request, FitEvalContract.Json), FitEvalContract.Json)!;
        Assert.Equal(request.Cargo, roundTrip.Cargo);
        var admit = typeof(FitEvaluator).GetMethod("Admit", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var admitted = (FitInput)admit.Invoke(new FitEvaluator(new FittingSession(data)), [roundTrip])!;
        Assert.Equal([new FitCargo(587, 2), new FitCargo(587, 1)], admitted.Cargo);
        var response = JsonNode.Parse(Server().ProcessLine(Call("fit.evaluate", roundTrip))!)!["result"]!
            .Deserialize<FitEvalResponse>(FitEvalContract.Json)!;
        var direct = new FittingSession(data).EvaluateFit(fit);
        Assert.Equal(direct.Stats, response.Stats);
        Assert.Equal(direct.Issues, response.Issues);
        foreach (var (path, attributes) in direct.Items) Assert.Equal(attributes, response.Items[path]);
        Assert.Contains("implant:0", response.Items.Keys);
        Assert.Contains("booster:0", response.Items.Keys);
        Assert.Contains("high:0/charge", response.Items.Keys);
        Assert.Equal(FitEvalContract.Unsupported, response.Unsupported);
        Assert.All(response.Unsupported, name => Assert.False(response.Stats.ContainsKey(name)));
    }

    [Fact]
    public void CatalogProjectsOnlyExistingDeclarations()
    {
        var catalog = new FittingCatalog(Shared.Data);
        var hull = catalog.Type(587);
        Assert.Null(hull.Rack);
        Assert.Equal("Frigate", hull.GroupName);
        Assert.Contains(hull.RequiredSkills, s => s.SkillTypeId == 3329);
        var gun = Assert.Single(catalog.Search(new("200mm AutoCannon II", CategoryId: 7)).Types);
        Assert.Equal(Rack.High, catalog.Type(gun.TypeId).Rack);
        var charges = catalog.Charges(new(gun.TypeId, Limit: 500));
        Assert.Contains(charges.Types, t => t.Name == "Hail S");
        Assert.DoesNotContain(charges.Types, t => t.Name == "Hail M");
        Assert.Empty(catalog.Charges(new(587)).Types);
        var full = catalog.Search(new("rifter", Prefix: false, Limit: 500));
        var page = catalog.Search(new("rifter", Prefix: false, Offset: 1, Limit: 2));
        Assert.Equal(full.Total, page.Total);
        Assert.Equal(full.Types.Skip(1).Take(2), page.Types);
        Assert.All(catalog.Search(new(CategoryId: 6, GroupId: 25)).Types,
            t => Assert.True(t.Published && t.CategoryId == 6 && t.GroupId == 25));
        var info = catalog.Info();
        Assert.Equal(Shared.Data.Build, info.DataBuild);
        Assert.Equal(Shared.Data.SourceSha256, info.DataSourceSha256);
        Assert.Contains(Assert.Single(info.Categories, c => c.CategoryId == 6).Groups,
            g => g.GroupId == 25 && g.Name == "Frigate");
    }

    [Theory]
    [InlineData("schemaVersion", "\"fit-eval-v2\"")]
    [InlineData("hullTypeId", "-1")]
    [InlineData("hullTypeId", "1373")]
    [InlineData("modules", "null")]
    [InlineData("modules", "[null]")]
    [InlineData("drones", "[null]")]
    [InlineData("drones", "[{\"index\":0,\"typeId\":587,\"count\":1}]")]
    [InlineData("implants", "[587]")]
    [InlineData("boosters", "[587]")]
    [InlineData("skills", "{\"levels\":{},\"defaultLevel\":6}")]
    [InlineData("skills", "{\"levels\":null,\"defaultLevel\":5}")]
    [InlineData("cargo", "[{\"typeId\":587,\"quantity\":0}]")]
    [InlineData("outputContributions", "true")]
    [InlineData("includeStatInfo", "null")]
    [InlineData("includeStatInfo", "\"true\"")]
    public void MalformedFitIsRejectedBeforeDogmaAndNextRequestStillWorks(string field, string value)
    {
        var request = Fixture("rifter.request.json");
        request[field] = JsonNode.Parse(value);
        var server = Server();
        var error = JsonNode.Parse(server.ProcessLine(Call("fit.evaluate", request, "bad"))!)!;
        Assert.Equal(-32602, error["error"]!["code"]!.GetValue<int>());
        Assert.Equal("bad", error["id"]!.GetValue<string>());
        Assert.Null(error["result"]);
        Assert.NotNull(JsonNode.Parse(server.ProcessLine(Call("fit.evaluate", Fixture("rifter.request.json")))!)!
            ["result"]);
    }

    [Theory]
    [InlineData("rack", "0")]
    [InlineData("rack", "\"invalid\"")]
    [InlineData("rack", "\"HIGH\"")]
    [InlineData("rack", "\"0\"")]
    [InlineData("state", "2")]
    [InlineData("state", "\"invalid\"")]
    [InlineData("state", "\"active \"")]
    public void ModuleEnumsCannotBeNumbersOrUnknownStrings(string field, string value)
    {
        var request = Fixture("rifter.request.json");
        var module = JsonNode.Parse("{\"rack\":\"high\",\"index\":0,\"typeId\":587,\"state\":\"online\"}")!;
        module[field] = JsonNode.Parse(value);
        request["modules"] = new JsonArray(module);
        Assert.Equal(-32602, JsonNode.Parse(Server().ProcessLine(Call("fit.evaluate", request))!)!
            ["error"]!["code"]!.GetValue<int>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HullTypesCannotEnterModuleOrChargeRoles(bool charge)
    {
        var request = Fixture("rifter.request.json");
        request["modules"] = JsonSerializer.SerializeToNode(new[]
        {
            new FitModuleRequest(Rack.High, 0, charge ? 2889 : 587, ModuleState.Online, charge ? 587 : null),
        }, FitEvalContract.Json);
        Assert.Equal(-32602, JsonNode.Parse(Server().ProcessLine(Call("fit.evaluate", request))!)!
            ["error"]!["code"]!.GetValue<int>());
    }

    [Fact]
    public void ImplantAndBoosterRolesFollowTheExistingSdeDiscriminator()
    {
        var catalog = new FittingCatalog(Shared.Data);
        var booster = catalog.Search(new("Synth Blue Pill Booster", CategoryId: 20)).Types[0].TypeId;
        var implant = catalog.Search(new("Zainou 'Gnome' Shield Management SM-703", CategoryId: 20)).Types[0].TypeId;
        foreach (var (field, id) in new[] { ("implants", booster), ("boosters", implant) })
        {
            var request = Fixture("rifter.request.json");
            request[field] = new JsonArray(id);
            Assert.Equal(-32602, JsonNode.Parse(Server().ProcessLine(Call("fit.evaluate", request))!)!
                ["error"]!["code"]!.GetValue<int>());
        }
    }

    [Theory]
    [InlineData("schemaVersion")]
    [InlineData("hullTypeId")]
    [InlineData("modules")]
    [InlineData("drones")]
    [InlineData("implants")]
    [InlineData("boosters")]
    [InlineData("skills")]
    public void FullFitFieldsAreRequired(string field)
    {
        var request = Fixture("rifter.request.json").AsObject();
        request.Remove(field);
        Assert.Equal(-32602, JsonNode.Parse(Server().ProcessLine(Call("fit.evaluate", request))!)!
            ["error"]!["code"]!.GetValue<int>());
    }

    [Fact]
    public void FittingErrorsStayInTheResultInsteadOfBecomingTransportErrors()
    {
        var request = Fixture("rifter.request.json");
        request["modules"] = new JsonArray(JsonNode.Parse(
            "{\"rack\":\"low\",\"index\":0,\"typeId\":2889,\"state\":\"active\"}"));
        var response = JsonNode.Parse(Server().ProcessLine(Call("fit.evaluate", request))!)!;
        Assert.Null(response["error"]);
        var issue = Assert.Single(response["result"]!["issues"]!.AsArray());
        Assert.Equal("error", issue!["severity"]!.GetValue<string>());
        Assert.Equal("MODULE_RACK_MISMATCH", issue["code"]!.GetValue<string>());
        Assert.Null(response["result"]!["items"]!["low:0"]);
    }

    [Fact]
    public async Task NotificationsBatchesAndRecoveryKeepOneLineFraming()
    {
        var notification = "{\"jsonrpc\":\"2.0\",\"method\":\"catalog.search\"}";
        var server = Server();
        Assert.Null(server.ProcessLine(notification));
        Assert.Null(server.ProcessLine("[" + notification + "]"));
        var call = Call("catalog.search", new { query = "Rifter", categoryId = 6 }, 1);
        var replies = JsonNode.Parse(server.ProcessLine("[" + notification + "," + call + ",null]")!)!.AsArray();
        Assert.Equal(2, replies.Count);
        Assert.Equal(1, replies[0]!["id"]!.GetValue<int>());
        Assert.Equal(-32600, replies[1]!["error"]!["code"]!.GetValue<int>());
        using var input = new StringReader(notification + "\n{\n" + call + "\n");
        using var output = new StringWriter();
        await server.RunAsync(input, output, TestContext.Current.CancellationToken);
        var lines = output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length);
        Assert.Equal(-32700, JsonNode.Parse(lines[0])!["error"]!["code"]!.GetValue<int>());
        Assert.NotNull(JsonNode.Parse(lines[1])!["result"]);
    }

    [Fact]
    public async Task StdioClientCanDiscoverBuildAndEvaluateRifter()
    {
        var executable = Path.Combine(Environment.GetEnvironmentVariable("DOTNET_ROOT")!,
            OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet");
        var start = new ProcessStartInfo(executable)
        {
            WorkingDirectory = Root, RedirectStandardInput = true, RedirectStandardOutput = true,
            RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
        };
        start.ArgumentList.Add(Path.Combine(Root, "src/NEngine.Cli/bin/Release/net10.0/NEngine.Cli.dll"));
        start.ArgumentList.Add("serve");
        start.ArgumentList.Add("--stdio");
        using var process = Process.Start(start)!;
        var cancellation = TestContext.Current.CancellationToken;
        try
        {
            async Task<JsonNode> Query(string method, object parameters, int id)
            {
                await process.StandardInput.WriteLineAsync(Call(method, parameters, id).AsMemory(), cancellation);
                await process.StandardInput.FlushAsync(cancellation);
                var line = await process.StandardOutput.ReadLineAsync(cancellation).AsTask()
                    .WaitAsync(TimeSpan.FromSeconds(30), cancellation);
                var reply = JsonNode.Parse(line!)!;
                Assert.Equal(id, reply["id"]!.GetValue<int>());
                Assert.Null(reply["error"]);
                return reply["result"]!;
            }
            var found = await Query("catalog.search", new { query = "Rifter", categoryId = 6 }, 1);
            var hull = found["types"]![0]!["typeId"]!.GetValue<int>();
            var gunSearch = await Query("catalog.search", new { query = "200mm AutoCannon II" }, 2);
            var gun = gunSearch["types"]![0]!["typeId"]!.GetValue<int>();
            var type = await Query("catalog.type", new { typeId = gun }, 3);
            Assert.Equal("high", type["rack"]!.GetValue<string>());
            var charges = await Query("catalog.charges", new { moduleTypeId = gun, limit = 500 }, 4);
            var hail = charges["types"]!.AsArray().Single(t => t!["name"]!.GetValue<string>() == "Hail S")!;
            var module = new FitModuleRequest(Rack.High, 0, gun, ModuleState.Active, hail["typeId"]!.GetValue<int>());
            var fit = new FitEvalRequest(FitEvalContract.Version, hull, [module], [], [], [], SkillProfile.AllFive);
            var actual = await Query("fit.evaluate", fit, 5);
            var direct = new FittingSession(Shared.Data).EvaluateFit(new(hull,
                [new(Rack.High, 0, gun, ModuleState.Active, module.ChargeTypeId)], [], [], [], SkillProfile.AllFive));
            Assert.Equal(direct.Stats, actual["stats"]!.Deserialize<Dictionary<string, double>>());
            Assert.True(actual["stats"]!["dps.total"]!.GetValue<double>() > 0);
            Assert.Equal(Shared.Data.Build, (await Query("engine.info", new { }, 6))["dataBuild"]!.GetValue<int>());
            // Re-send a different full fit: no module or previous state may survive.
            var bare = await Query("fit.evaluate", Fixture("rifter.request.json"), 7);
            Assert.Equal(0, bare["stats"]!["dps.total"]!.GetValue<double>());
            Assert.Null(bare["items"]!["high:0"]);
            process.StandardInput.Close();
            await process.WaitForExitAsync(cancellation).WaitAsync(TimeSpan.FromSeconds(30), cancellation);
            Assert.Equal(0, process.ExitCode);
            Assert.Equal("", await process.StandardError.ReadToEndAsync(cancellation));
            Assert.Null(await process.StandardOutput.ReadLineAsync(cancellation));
        }
        finally { if (!process.HasExited) process.Kill(entireProcessTree: true); }
    }

    private static string FindRoot()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "NEngine.slnx"))) root = root.Parent!;
        return root.FullName;
    }
}
