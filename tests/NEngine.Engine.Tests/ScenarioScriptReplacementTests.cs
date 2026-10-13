using System.Text.Json.Nodes;
using NEngine.Host.CombatReplay;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed partial class ScenarioScriptTests
{
    private static void Error(JsonNode reply, int code)
    { Assert.Null(reply["result"]); Assert.Equal(code, reply["error"]!["code"]!.GetValue<int>()); }
    private static void Same(JsonNode? a, JsonNode? b) => Assert.True(JsonNode.DeepEquals(a, b));
    [Theory]
    [InlineData(0, false), InlineData(0, true), InlineData(9, false)]
    [InlineData(9, true), InlineData(10, false), InlineData(10, true)]
    public async Task Source_admission_preserves_owner_limit_and_ship_names_atomically(int initial, bool useMcp)
    {
        await using var stdio = useMcp ? null : new ScenarioStdioClient();
        await using var mcp = useMcp ? new McpStdioClient() : null;
        if (mcp is not null) await mcp.Query("initialize", new { protocolVersion = "2025-06-18",
            capabilities = new { }, clientInfo = new { name = "source-admission", version = "1" } });
        async Task<JsonNode> Call(string method, object args)
        {
            if (stdio is not null) return await stdio.Query(method, args);
            var tool = await mcp!.Tool(method, args);
            return new JsonObject { [tool["isError"]?.GetValue<bool>() == true ? "error" : "result"] =
                tool["structuredContent"]!.DeepClone() };
        }
        var teams = Enumerable.Range(0, 11).Select(i => new ScenarioTeam($"owner{i}", $"Owner{i}", "#c44")).ToArray();
        var fit = CombatReplaySessionTests.Fit("[Rifter, source-admission]\n");
        var ships = teams.Select(t => new ScenarioShip(t.Id, t.Id, "Same", fit))
            .Append(new("owner9-extra", "owner9", "Other", fit)).ToArray();
        const string ids = "Memory.ids=Object.values(Game.ships).map(s=>s.id).sort();";
        var source = Bundle("module.exports.loop=()=>{Memory.before=(Memory.before||0)+1;" + ids + "};");
        var input = new ScenarioInput(17, 4, teams, ships, Scripts: initial == 0 ? null :
            teams.Take(initial).ToDictionary(t => t.Id, _ => source));
        Error(await Call("scenario.open", input with
            { Scripts = teams.ToDictionary(t => t.Id, _ => source) }), -32602);
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>?[] forms =
            [null, new Dictionary<string, IReadOnlyDictionary<string, string>>(), input.Scripts];
        foreach (var form in forms)
        {
            var candidate = input with { Scripts = form, Ships = [ships[9], ships[9] with { Id = "copy" }] };
            var invalid = await Call("scenario.open", candidate); Error(invalid, -32602);
            Assert.Equal("ships/name", invalid["error"]!["data"]!["path"]!.GetValue<string>());
        }
        var id = Result(await Call("scenario.open", input))["sessionId"]!.GetValue<string>(); var revision = 0;
        object Apply(string owner, object bundle, string? op = null, int? rev = null) => new
            { sessionId = id, opId = op ?? Guid.NewGuid().ToString(), expectedRevision = rev ?? revision, owner,
                source = bundle };
        async Task<JsonNode> Step() => Result(await Call("scenario.step", new
            { sessionId = id, opId = Guid.NewGuid(), expectedRevision = revision++, budgetMs = 30000 }));
        async Task<JsonNode> Observe(string owner) =>
            Result(await Call("scenario.observe", new { sessionId = id, owner }));
        using var file = new ReplayTestFile();
        async Task Export() { Result(await Call("scenario.export", new { sessionId = id, path = file.Path })); }
        void Accepted(JsonNode reply)
        { var result = Result(reply); Assert.True(result["accepted"]!.GetValue<bool>());
            Assert.Equal(++revision, result["revision"]!.GetValue<int>()); }
        if (initial > 0) await Step(); Error(await Call("scenario.apply", Apply("unknown", source)), -32602);
        var malformedOp = Guid.NewGuid().ToString();
        var malformed = await Call("scenario.apply", Apply("owner0", Bundle("bad("), malformedOp));
        Error(malformed, -32602);
        Same(malformed["error"], (await Call("scenario.apply", Apply("owner0", source, malformedOp)))["error"]);
        if (initial == 9) Accepted(await Call("scenario.apply", Apply("owner0", source)));
        for (var i = initial; i < 10; i++) Accepted(await Call("scenario.apply", Apply($"owner{i}", source)));
        var before = await Observe("owner9"); await Export(); var header = file.Read()[0];
        var rejectOp = Guid.NewGuid().ToString();
        var rejected = await Call("scenario.apply", Apply("owner10", Bundle("module.exports.loop=()=>{};"), rejectOp));
        Error(rejected, -32602);
        Assert.Equal("source", rejected["error"]!["data"]!["path"]!.GetValue<string>());
        Assert.Equal("At most 10 owners", rejected["error"]!["data"]!["details"]!.GetValue<string>());
        Same(before, await Observe("owner9")); await Export(); Same(header, file.Read()[0]); file.Verify();
        var latest = Bundle("module.exports.loop=()=>{Memory.latest=1;" + ids + "};");
        foreach (var bundle in new[] { Bundle("module.exports.loop=()=>{Memory.first=1;};"), latest })
        {
            var op = Guid.NewGuid().ToString();
            var accepted = await Call("scenario.apply", Apply("owner9", bundle, op));
            Accepted(accepted); Same(Result(accepted), Result(await Call("scenario.apply",
                Apply("owner9", Bundle("invalid"), op, 0))));
        }
        var step = await Step(); var record = step["records"]![0]!;
        Assert.Equal(10, record["scripts"]!.AsArray().Select(s => s!["owner"]!.GetValue<string>()).Distinct().Count());
        Assert.Equal(12 - initial + (initial == 9 ? 1 : 0), record["scriptReplaced"]!.AsArray().Count);
        Assert.Equal(ReplayJson.Hash(latest),
            record["scriptReplaced"]!.AsArray().Last()!["bundleHash"]!.GetValue<string>());
        var expected = JsonNode.Parse(initial == 10 ? "{\"before\":1,\"latest\":1}" : "{\"latest\":1}")!;
        expected["ids"] = Node(new[] { "owner9", "owner9-extra" });
        foreach (var team in teams.Take(10))
        {
            var observed = await Observe(team.Id); var memory = JsonNode.Parse(observed["memory"]!.GetValue<string>());
            var owned = Node(ships.Where(s => s.Team == team.Id).Select(s => s.Id).Order().ToArray());
            var matches = JsonNode.DeepEquals(owned, memory?["ids"])
                && (team.Id != "owner9" || JsonNode.DeepEquals(expected, memory));
            Assert.True(matches, $"observation={observed}; step={step}");
        }
        Same(rejected["error"], (await Call("scenario.apply", Apply("owner9", latest, rejectOp, 0)))["error"]);
        Error(await Call("scenario.apply", Apply("owner10", source)), -32602);
        await Export(); var lines = file.Read(); Assert.Equal(3, lines[0]["bundles"]!.AsObject().Count);
        Assert.Equal(lines.Take(lines.Count - 1).Sum(line => ReplayJson.Size(line)) + ReplayJson.Size(new
            { type = "footer", ticks = 3600, finalHash = new string('f', 64), completed = false }),
            step["recordBytes"]!.GetValue<long>());
        file.Verify(); Result(await Call("scenario.close", new { sessionId = id }));
    }
}
