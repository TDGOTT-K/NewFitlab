using System.Text.Json.Nodes;
using NEngine.Host.CombatReplay;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed partial class ScenarioScriptTests
{
    private static void Error(JsonNode reply, int code)
    { Assert.Null(reply["result"]); Assert.Equal(code, reply["error"]!["code"]!.GetValue<int>()); }
    private static Task<JsonNode> ApplySource(ScenarioStdioClient client, string sessionId, Guid opId,
        int expectedRevision, string owner, IReadOnlyDictionary<string, string> source) =>
        client.Query("scenario.apply", new { sessionId, opId, expectedRevision, owner, source });
    private static async Task<JsonNode> Step(ScenarioStdioClient client, string sessionId, int expectedRevision) =>
        Result(await client.Query("scenario.step", new { sessionId, opId = Guid.NewGuid(), expectedRevision }));
    private static async Task<string> Memory(ScenarioStdioClient client, string sessionId) =>
        Result(await client.Query("scenario.observe", new { sessionId, owner = "red" }))["memory"]!
            .GetValue<string>();

    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(9, false)]
    [InlineData(9, true)]
    [InlineData(10, false)]
    [InlineData(10, true)]
    public async Task Source_owner_limit_counts_active_and_pending_owners_atomically(int initial, bool useMcp)
    {
        await using var stdio = useMcp ? null : new ScenarioStdioClient();
        await using var mcp = useMcp ? new McpStdioClient() : null;
        if (mcp is not null) await mcp.Query("initialize", new { protocolVersion = "2025-06-18",
            capabilities = new { }, clientInfo = new { name = "owner-limit", version = "1" } });
        async Task<JsonNode> Call(string method, object args)
        {
            if (stdio is not null) return await stdio.Query(method, args);
            var tool = await mcp!.Tool(method, args);
            return new JsonObject { [tool["isError"]?.GetValue<bool>() == true ? "error" : "result"] =
                tool["structuredContent"]!.DeepClone() };
        }
        var teams = Enumerable.Range(0, 11).Select(i => new ScenarioTeam($"owner{i}", $"Owner{i}", "#c44"))
            .ToArray();
        var fit = CombatReplaySessionTests.Fit("[Rifter, owner-limit]\n");
        var ships = teams.Select(t => new ScenarioShip(t.Id, t.Id, t.Name, fit)).ToArray();
        var source = Bundle("module.exports.loop=()=>{Memory.before=(Memory.before||0)+1;};");
        var input = new ScenarioInput(17, 4, teams, ships,
            Scripts: teams.Take(initial).ToDictionary(t => t.Id, _ => source));
        Error(await Call("scenario.open", input with { Scripts = teams.ToDictionary(t => t.Id, _ => source) }), -32602);
        var id = Result(await Call("scenario.open", input))["sessionId"]!.GetValue<string>();
        var revision = 0;
        object Apply(string owner, object bundle, string? op = null, int? rev = null) => new
            { sessionId = id, opId = op ?? Guid.NewGuid().ToString(), expectedRevision = rev ?? revision, owner,
                source = bundle };
        async Task<JsonNode> Step() => Result(await Call("scenario.step", new
            { sessionId = id, opId = Guid.NewGuid(), expectedRevision = revision++, budgetMs = 30000 }));
        if (initial > 0) await Step();
        Error(await Call("scenario.apply", Apply("unknown", source)), -32602);
        var malformedOp = Guid.NewGuid().ToString();
        var malformed = await Call("scenario.apply", Apply("owner0", Bundle("bad("), malformedOp));
        Error(malformed, -32602);
        Assert.True(JsonNode.DeepEquals(malformed["error"], (await Call("scenario.apply",
            Apply("owner0", source, malformedOp)))["error"]));
        if (initial == 9)
            Assert.Equal(++revision, Result(await Call("scenario.apply", Apply("owner0", source,
                rev: revision - 1)))["revision"]!.GetValue<int>());
        for (var i = initial; i < 10; i++)
        {
            var added = Result(await Call("scenario.apply", Apply($"owner{i}", source)));
            Assert.True(added["accepted"]!.GetValue<bool>());
            Assert.Equal(++revision, added["revision"]!.GetValue<int>());
        }
        var before = Result(await Call("scenario.observe", new { sessionId = id, owner = "owner9" }));
        using var file = new ReplayTestFile();
        Result(await Call("scenario.export", new { sessionId = id, path = file.Path }));
        var header = file.Read()[0];
        var rejectOp = Guid.NewGuid().ToString();
        var rejected = await Call("scenario.apply", Apply("owner10", Bundle("module.exports.loop=()=>{};"),
            rejectOp));
        Error(rejected, -32602);
        Assert.Equal("source", rejected["error"]!["data"]!["path"]!.GetValue<string>());
        Assert.Equal("At most 10 owners", rejected["error"]!["data"]!["details"]!.GetValue<string>());
        Assert.True(JsonNode.DeepEquals(before, Result(await Call("scenario.observe",
            new { sessionId = id, owner = "owner9" }))));
        Result(await Call("scenario.export", new { sessionId = id, path = file.Path }));
        Assert.True(JsonNode.DeepEquals(header, file.Read()[0])); file.Verify();
        var first = Bundle("module.exports.loop=()=>{Memory.first=1;};");
        var latest = Bundle("module.exports.loop=()=>{Memory.latest=1;};");
        foreach (var bundle in new[] { first, latest })
        {
            var op = Guid.NewGuid().ToString();
            var accepted = Result(await Call("scenario.apply", Apply("owner9", bundle, op)));
            Assert.Equal(++revision, accepted["revision"]!.GetValue<int>());
            Assert.True(JsonNode.DeepEquals(accepted, Result(await Call("scenario.apply",
                Apply("owner9", Bundle("invalid"), op, 0)))));
        }
        var step = await Step();
        var record = step["records"]![0]!;
        Assert.Equal(10, record["scripts"]!.AsArray().Select(s => s!["owner"]!.GetValue<string>()).Distinct()
            .Count());
        Assert.Equal(12 - initial + (initial == 9 ? 1 : 0), record["scriptReplaced"]!.AsArray().Count);
        Assert.Equal(ReplayJson.Hash(latest),
            record["scriptReplaced"]!.AsArray().Last()!["bundleHash"]!.GetValue<string>());
        Assert.Equal(initial == 10 ? "{\"before\":1,\"latest\":1}" : "{\"latest\":1}",
            Result(await Call("scenario.observe", new { sessionId = id, owner = "owner9" }))
                ["memory"]!.GetValue<string>());
        Assert.True(JsonNode.DeepEquals(rejected["error"], (await Call("scenario.apply",
            Apply("owner9", latest, rejectOp, 0)))["error"]));
        Error(await Call("scenario.apply", Apply("owner10", source)), -32602);
        Result(await Call("scenario.export", new { sessionId = id, path = file.Path }));
        var lines = file.Read();
        Assert.Equal(3, lines[0]["bundles"]!.AsObject().Count);
        Assert.Equal(lines.Take(lines.Count - 1).Sum(line => ReplayJson.Size(line)) + ReplayJson.Size(new
            { type = "footer", ticks = 3600, finalHash = new string('f', 64), completed = false }),
            step["recordBytes"]!.GetValue<long>());
        file.Verify();
        Result(await Call("scenario.close", new { sessionId = id }));
    }

    [Theory]
    [InlineData(0), InlineData(1), InlineData(2)]
    public async Task Names_are_unique_before_scripts_and_apply_preserves_every_owned_ship(int scriptForm)
    {
        await using var client = new ScenarioStdioClient();
        var input = Input() with { Scripts = scriptForm == 0 ? null : scriptForm == 1
            ? new Dictionary<string, IReadOnlyDictionary<string, string>>() : Input().Scripts };
        var a = input.Ships[0]; var blue = input.Ships[1] with { Name = a.Name };
        input = input with { Ships = [a, blue, a with { Id = "c", Name = "Gamma" }] };
        var duplicate = await client.Query("scenario.open", input with
            { Ships = [a, a with { Id = "c" }], Setup = null });
        Error(duplicate, -32602);
        Assert.Equal("ships/name", duplicate["error"]!["data"]!["path"]!.GetValue<string>());
        var opened = Result(await client.Query("scenario.open", input));
        var id = opened["sessionId"]!.GetValue<string>();
        var malformedOp = Guid.NewGuid();
        var malformed = await ApplySource(client, id, malformedOp, 0, "red",
            new Dictionary<string, string> { ["main.js"] = "bad(" });
        Error(malformed, -32602);
        var retry = await ApplySource(client, id, malformedOp, 0, "red", Bundle("module.exports.loop=()=>{};"));
        Assert.True(JsonNode.DeepEquals(malformed["error"], retry["error"]));
        await Step(client, id, 0);
        Result(await ApplySource(client, id, Guid.NewGuid(), 1, "red",
            Bundle("module.exports.loop=()=>{Memory.ids=Object.values(Game.ships).map(s=>s.id).sort();};")));
        await Step(client, id, 2);
        Assert.Equal(new[] { "a", "c" }, JsonNode.Parse(await Memory(client, id))!["ids"]!.AsArray()
            .Select(id => id!.GetValue<string>()).ToArray());
        Result(await client.Query("scenario.close", new { sessionId = id }));
    }
}
