using System.Text.Json.Nodes;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed partial class ScenarioScriptTests
{
    [Fact]
    public async Task Mcp_consumer_runs_script_example_exports_and_verifies_replay()
    {
        await using var client = new McpStdioClient();
        var initialize = await client.Query("initialize", new
        {
            protocolVersion = "2025-06-18", capabilities = new { },
            clientInfo = new { name = "test-consumer", version = "1" },
        });
        Assert.Equal("2025-06-18", initialize["result"]!["protocolVersion"]!.GetValue<string>());
        await client.Notify("notifications/initialized");
        var listed = await client.Query("tools/list", new { });
        var names = listed["result"]!["tools"]!.AsArray()
            .Select(tool => tool!["name"]!.GetValue<string>()).ToArray();
        Assert.Contains("fit.evaluate", names);
        Assert.Contains("scenario.open", names);
        Assert.Contains("scenario.export", names);
        Assert.NotNull(listed["result"]!["tools"]!.AsArray().Single(tool =>
            tool!["name"]!.GetValue<string>() == "scenario.open")!["inputSchema"]!["properties"]!["scripts"]);

        var input = Node(Input());
        var fartherEnemy = input["ships"]![1]!.DeepClone().AsObject();
        fartherEnemy["id"] = "c";
        fartherEnemy["name"] = "Gamma";
        input["ships"]!.AsArray().Insert(1, fartherEnemy);
        input["setup"] = "setup.place('b',[5000,0,0],[0,0,0]);"
            + "setup.place('c',[7000,0,0],[0,0,0]);";
        var fit = await client.Tool("fit.evaluate", input["ships"]![0]!["fit"]!);
        Assert.Equal(FitEvalContract.Version, fit["structuredContent"]!["schemaVersion"]!.GetValue<string>());
        var opened = await client.Tool("scenario.open", input);
        var sessionId = opened["structuredContent"]!["sessionId"]!.GetValue<string>();
        var step = await client.Tool("scenario.step", new
        {
            sessionId, opId = Guid.NewGuid(), expectedRevision = 0, ticks = 30, budgetMs = 30000,
        });
        var stepResult = step["structuredContent"]!;
        Assert.Equal(30, stepResult["tick"]!.GetValue<int>());
        var commands = stepResult["records"]!.AsArray().SelectMany(record => record!["commands"]!.AsArray());
        Assert.Contains(commands, command => command!["command"]!["action"]!.GetValue<string>() == "lock"
            && command["command"]!["target"]!.GetValue<string>() == "b");
        Assert.Contains(commands, command => command!["command"]!["action"]!.GetValue<string>() == "activate");
        Assert.Contains(commands, command => command!["command"]!["action"]!.GetValue<string>() == "approach");
        Assert.Contains(stepResult["frames"]!.AsArray().SelectMany(frame => frame!["events"]!.AsArray()),
            item => item!["kind"]!.GetValue<string>() == "turretShot");
        Assert.True(stepResult["frames"]!.AsArray().Last()!["entities"]![0]!["pos"]![0]!.GetValue<double>() > 0);
        var observed = await client.Tool("scenario.observe", new { sessionId, owner = "red" });
        Assert.Equal("b", JsonNode.Parse(observed["structuredContent"]!["memory"]!.GetValue<string>())!
            ["ships"]!["Alpha"]!["target"]!.GetValue<string>());

        using var file = new ReplayTestFile();
        await client.Tool("scenario.export", new { sessionId, path = file.Path });
        Assert.Single(file.Read()[0]["bundles"]!.AsObject());
        var verification = ReplayTestFile.Cli(file.Path);
        Assert.Equal(0, verification.ExitCode);
        Assert.Contains("\"valid\":true", verification.Output);
        var closed = await client.Tool("scenario.close", new { sessionId });
        Assert.False(closed["isError"]?.GetValue<bool>() ?? false);
    }
}
