using System.Text.Json.Nodes; using NEngine.Host.CombatReplay; using Xunit;
using NEngine.Host.Fitting;
namespace NEngine.Engine.Tests; public sealed partial class ScenarioScriptTests {
    [Theory, InlineData("engage"), InlineData("orbit"), InlineData("replacement"), InlineData("partial")]
    public async Task Mixed_drone_declarations_preserve_member_tasks_over_host_stdio(string sample)
    {
        var fixture = JsonNode.Parse(File.ReadAllText(Path.Combine(ScenarioStdioClient.Root,
            "tests/fixtures/mixed-drone-declarations.json")))!;
        var results = new List<JsonNode>();
        foreach (var repeated in new[] { false, true }) {
            // Private #846 functional headroom; no warm-up tick or change to first-tick assertions.
            // Child CLI: Nearest_approach_lock_fire_memory_example_runs_over_stdio_and_replays(false).
            var host = new FittingRpcServer(new(Shared.Data), new(Shared.Data) { ScriptSpeed = 0.01 });
            await using var client = new ScenarioStdioClient(host); using var file = new ReplayTestFile();
            var source = File.ReadAllText(Path.Combine(ScenarioStdioClient.Root,
                "tests/fixtures/mixed-drone-declarations.js")).Replace("ORDERS", fixture[sample]!.GetValue<string>(),
                StringComparison.Ordinal).Replace("REPEATED", repeated ? "true" : "false", StringComparison.Ordinal);
            var input = Input(source, 20) with { Ships = [new("a", "red", "A", CombatReplaySessionTests.Fit(
                "[Tristan, mixed]\nHobgoblin II x4\nWarrior II x2\n")), Input().Ships[1],
                new("c", "blue", "C", Input().Ships[1].Fit)], Setup = fixture["setup"]!.GetValue<string>() };
            var id = Result(await client.Query("scenario.open", input))["sessionId"]!.GetValue<string>();
            var step = Result(await client.Query("scenario.step", new { sessionId=id, opId=Guid.NewGuid(),
                expectedRevision=0, ticks=20, budgetMs=30000 }));
            Assert.All(step["records"]!.AsArray(), r => Assert.Null(r!["scripts"]![0]!["fault"]));
            var observation = Result(await client.Query("scenario.observe", new { sessionId=id, owner="red" }));
            Assert.Equal("ok", (string?)JsonNode.Parse(observation["memory"]!.GetValue<string>())!["checks"]);
            var combat = step["frames"]!.AsArray().SelectMany(f=>f!["events"]!.AsArray()).Where(e=>
                new[] { "lockStarted", "lockLost", "droneHit" }.Contains((string?)e!["kind"]))
                .GroupBy(e=>$"{e!["kind"]}/{e["sourceId"]}/{e["targetId"]}").OrderBy(g=>g.Key, StringComparer.Ordinal);
            if (sample == "engage") Assert.Equal(5, combat.Single(g=>g.Key=="droneHit/drone-5/b").Count());
            results.Add(new JsonObject { ["entities"] = Node(step["frames"]!.AsArray().Select(f=>f!["entities"])),
                ["combat"] = Node(combat.ToDictionary(g=>g.Key,g=>g.Count())) });
            Result(await client.Query("scenario.export", new { sessionId=id, path=file.Path })); file.Verify();
            Result(await client.Query("scenario.close", new { sessionId=id }));
        }
        Assert.True(JsonNode.DeepEquals(results[0], results[1]),
            "Trajectory/combat parity: one-shot "+results[0]["combat"]+"; repeated "+results[1]["combat"]);
    }
}
