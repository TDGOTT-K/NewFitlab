using System.Text.Json.Nodes;
using NEngine.Host.CombatReplay;
using NEngine.Host;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed partial class ScenarioScriptTests
{
    private static void Error(JsonNode reply, int code)
    { Assert.Null(reply["result"]); Assert.Equal(code, reply["error"]!["code"]!.GetValue<int>()); }
    private static void Same(JsonNode? a, JsonNode? b) => Assert.True(JsonNode.DeepEquals(a, b));
    [Theory]
    [InlineData(0, false, false), InlineData(0, true, false), InlineData(9, false, false)]
    [InlineData(9, true, false), InlineData(10, false, false), InlineData(10, true, false)]
    [InlineData(0, false, true), InlineData(0, true, true), InlineData(9, false, true)]
    [InlineData(9, true, true), InlineData(10, false, true), InlineData(10, true, true)]
    public async Task Source_admission_preserves_owner_limit_and_ship_names_atomically(
        int initial, bool useMcp, bool forceTimeout)
    {
        using var childDiagnostics = new ChildAdmissionFile();
        var host = new FittingRpcServer(new FittingSession(Shared.Data), new(Shared.Data)
            { ScriptSpeed = 0.01, AdmissionDiagnosticsPath = childDiagnostics.Path });
        await using var stdio = useMcp ? null : new ScenarioStdioClient(host);
        await using var mcp = useMcp ? new McpStdioClient(host: new(host)) : null;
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
        const string ids = "Memory.ids=Object.values(Game.ships).map(require('main').id).sort();";
        static IReadOnlyDictionary<string, string> CollidingBundle(string entry) => new Dictionary<string, string>
            { ["main.js"] = entry, ["main"] = "exports.id=s=>s.id;exports.loop=()=>{Memory.wrongEntry=true;};" };
        var timeout = forceTimeout ? "Object.values(Game.ships)[0].approach('owner10');while(true){}" : "";
        var source = CollidingBundle("module.exports.loop=()=>{Memory.before=(Memory.before||0)+1;" + ids
            + $"if(Game.time==={(initial == 0 ? 0 : 1)}){{{timeout}}}" + "};");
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
        async Task<JsonNode> Observe(string owner) =>
            Result(await Call("scenario.observe", new { sessionId = id, owner }));
        var memories = teams.ToDictionary(t => t.Id, _ => "{}");
        var buckets = teams.ToDictionary(t => t.Id, _ => 0.0);
        // Admission succeeds independently of completion; TIMEOUT retains the exact prior state.
        // Fixture-only wall headroom, no extra Step/retry; real forced loops still exhaust the original quota.
        async Task<JsonNode> Step(bool replaced = false)
        {
            var step = Result(await Call("scenario.step", new
                { sessionId = id, opId = Guid.NewGuid(), expectedRevision = revision++, budgetMs = 30000 }));
            var record = Assert.Single(step["records"]!.AsArray())!;
            var diagnostics = record["scripts"]!.AsArray();
            var measurements = childDiagnostics.Read(id, step);
            var observations = new Dictionary<string, JsonNode>();
            foreach (var script in diagnostics)
            {
                var owner = script!["owner"]!.GetValue<string>();
                observations.Add(owner, await Observe(owner));
            }
            var details = $"initial={initial}, MCP={useMcp}, forced={forceTimeout}; "
                + $"observations={Node(observations)}; child={measurements}; step={step}";
            Assert.Equal("admission-owner-v1", measurements["channel"]?.GetValue<string>());
            var expectedCapture = Environment.GetEnvironmentVariable("NENGINE_BENCHMARK_DIAGNOSTICS") == "1"
                ? "CAPTURED" : "NOTCAPTURED";
            Assert.Equal(expectedCapture, measurements["status"]!.GetValue<string>());
            if (expectedCapture == "CAPTURED")
            {
                Assert.Equal(step["opId"]!.GetValue<string>(), measurements["opId"]!.GetValue<string>());
                Assert.Equal(step["revision"]!.GetValue<long>(), measurements["revision"]!.GetValue<long>());
                Assert.Equal(step["tick"]!.GetValue<int>(), measurements["tick"]!.GetValue<int>());
                Assert.Equal(diagnostics.Select(s => s!["owner"]!.GetValue<string>()),
                    measurements["owners"]!.AsArray().Select(s => s!["owner"]!.GetValue<string>()));
            }
            Assert.Equal(teams.Take(replaced ? 10 : initial).Select(t => t.Id),
                diagnostics.Select(s => s!["owner"]!.GetValue<string>()));
            Assert.Empty(record["commands"]!.AsArray());
            foreach (var script in diagnostics)
            {
                var owner = script!["owner"]!.GetValue<string>(); var observed = observations[owner];
                var ownShips = ships.Where(s => s.Team == owner).OrderBy(s => s.Id).ToArray();
                Same(Node(ownShips.Select(s => new { s.Id, s.Name })), Node(observed["observation"]!["ships"]!
                    .AsArray().Where(s => s!["owner"]!.GetValue<string>() == owner)
                    .Select(s => new { id = s!["id"]!.GetValue<string>(), name = s["name"]!.GetValue<string>() })));
                var reset = replaced && (owner == "owner9" || initial == 9 && owner == "owner0"
                    || !teams.Take(initial).Any(t => t.Id == owner));
                var bucket = reset ? 0 : buckets[owner]; var quota = Math.Min(100, 20 + bucket);
                var raw = observed["memory"]!.GetValue<string>(); var prior = memories[owner];
                var limited = script["fault"]?.GetValue<string>() == "TIMEOUT";
                Assert.True((forceTimeout && replaced) == limited, details);
                var expected = JsonNode.Parse(prior)!;
                if (limited)
                {
                    Assert.True(raw == prior && script["cpuUsed"]!.GetValue<double>() == quota, details);
                    Same(Node(new { op = "keep" }), script["memory"]);
                }
                else
                {
                    Assert.True(script["fault"] is null, details);
                    if (replaced && owner == "owner9") expected["latest"] = 1;
                    else expected["before"] = (expected["before"]?.GetValue<int>() ?? 0) + 1;
                    expected["ids"] = Node(ownShips.Select(s => s.Id));
                    Same(Node(new { op = "set", value = raw }), script["memory"]);
                }
                Assert.True(JsonNode.DeepEquals(expected, JsonNode.Parse(raw)), details);
                var used = script["cpuUsed"]!.GetValue<double>(); Assert.InRange(used, 0, quota);
                Assert.Equal(20, script["cpuLimit"]!.GetValue<double>());
                Assert.Equal(Math.Clamp(bucket + 20 - used, 0, 10000), script["bucket"]!.GetValue<double>());
                memories[owner] = raw; buckets[owner] = script["bucket"]!.GetValue<double>();
            }
            return step;
        }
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
        var latest = CollidingBundle("module.exports.loop=()=>{Memory.latest=1;" + ids + timeout + "};");
        foreach (var bundle in new[] { Bundle("module.exports.loop=()=>{Memory.first=1;};"), latest })
        {
            var op = Guid.NewGuid().ToString();
            var accepted = await Call("scenario.apply", Apply("owner9", bundle, op));
            Accepted(accepted); Same(Result(accepted), Result(await Call("scenario.apply",
                Apply("owner9", Bundle("invalid"), op, 0))));
        }
        var step = await Step(true); var record = step["records"]![0]!;
        Assert.Equal(12 - initial + (initial == 9 ? 1 : 0), record["scriptReplaced"]!.AsArray().Count);
        Assert.Equal(ReplayJson.Hash(latest),
            record["scriptReplaced"]!.AsArray().Last()!["bundleHash"]!.GetValue<string>());
        Same(rejected["error"], (await Call("scenario.apply", Apply("owner9", latest, rejectOp, 0)))["error"]);
        Error(await Call("scenario.apply", Apply("owner10", source)), -32602);
        await Export(); var lines = file.Read(); Assert.Equal(3, lines[0]["bundles"]!.AsObject().Count);
        Assert.Equal(lines.Take(lines.Count - 1).Sum(line => ReplayJson.Size(line)) + ReplayJson.Size(new
            { type = "footer", ticks = 3600, finalHash = new string('f', 64), completed = false }),
            step["recordBytes"]!.GetValue<long>());
        file.Verify(); Result(await Call("scenario.close", new { sessionId = id }));
    }
}
