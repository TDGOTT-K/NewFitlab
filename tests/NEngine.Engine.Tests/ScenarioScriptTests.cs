using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Host;
using NEngine.Host.CombatReplay;
using NEngine.Host.Fitting;
using NEngine.Scripting;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection(typeof(ScriptTimingCollection))]
public sealed partial class ScenarioScriptTests
{
    private const string Example = """
        const nearest = require('./nearest');
        module.exports.loop = () => {
          for (const ship of Object.values(Game.ships)) {
            const target = nearest(ship);
            if (!target) continue;
            ship.memory.target = target.id;
            ship.lockTarget(target);
            ship.approach(target);
            for (const slot of Object.keys(ship.modules)) ship.activate(slot,target);
          }
        };
        """;
    private static IReadOnlyDictionary<string, string> Bundle(string source) =>
        new Dictionary<string, string> { ["main.js"] = source,
            ["nearest.js"] = "module.exports = s => s.system.find(FIND_HOSTILE_SHIPS)"
                + ".sort((a,b) => s.pos.getRangeTo(a)-s.pos.getRangeTo(b))[0];" };
    private static ScenarioInput Input(string source = Example, int duration = 30)
    {
        var gun = CombatReplaySessionTests.Fit("[Rifter, script]\n\n\n200mm AutoCannon II, EMP S\n");
        var target = CombatReplaySessionTests.Fit("[Rifter, target]\n");
        return new(17, duration, [new("red", "Red", "#c44"), new("blue", "Blue", "#44c")],
            [new("a", "red", "Alpha", gun), new("b", "blue", "Beta", target)],
            Scripts: new Dictionary<string, IReadOnlyDictionary<string, string>> { ["red"] = Bundle(source) },
            Setup: "setup.place('b',[5000,0,0],[0,0,0]);");
    }
    private static JsonNode Node(object value) => JsonNode.Parse(ReplayJson.Bytes(value))!;
    private static JsonNode Result(JsonNode reply)
    { Assert.Null(reply["error"]); return reply["result"]!; }

    [Fact]
    public void Proto_named_module_is_loaded_and_compiled_as_bundle_data()
    {
        const string bundle = """
            {"main.js":"exports.loop=()=>{Memory.value=require('__proto__');};","__proto__":"module.exports=42;"}
            """;
        Assert.True(ScriptBundle.IsValid(bundle));
        Assert.False(ScriptBundle.IsValid(bundle.Replace("module.exports=42;", "bad(")));
        using var script = new ScenarioScript(bundle, 17, 0.01);
        var tick = JsonNode.Parse(script.Tick("""{"time":0,"owner":"red","ships":[]}""").Serialized!)!;
        Assert.Equal("{\"value\":42}", tick["memory"]!.GetValue<string>());
    }

    [Fact]
    public void Cpu_fields_use_invariant_numbers_under_comma_decimal_culture()
    {
        var previous = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            var comma = (System.Globalization.CultureInfo)System.Globalization.CultureInfo.InvariantCulture.Clone();
            comma.NumberFormat.NumberDecimalSeparator = ",";
            System.Globalization.CultureInfo.CurrentCulture = comma;
            var bundle = System.Text.Encoding.UTF8.GetString(ReplayJson.Bytes(Bundle(
                "module.exports.loop=()=>{Memory.bucket=Game.cpu.bucket;Memory.limit=Game.cpu.tickLimit;};")));
            using var script = new ScenarioScript(bundle, 17, 0.1);
            const string snapshot = "{\"time\":0,\"owner\":\"red\",\"ships\":[]}";
            script.Tick(snapshot);
            var bucket = script.Bucket;
            var output = JsonNode.Parse(script.Tick(snapshot).Serialized!)!;
            var memory = JsonNode.Parse(output["memory"]!.GetValue<string>())!;
            Assert.Equal(bucket, memory["bucket"]!.GetValue<double>());
            Assert.Equal(Math.Min(100, 20 + bucket), memory["limit"]!.GetValue<double>());
        }
        finally { System.Globalization.CultureInfo.CurrentCulture = previous; }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Nearest_approach_lock_fire_memory_example_runs_over_stdio_and_replays(bool inProcess)
    {
        await using var client = new ScenarioStdioClient(inProcess ? new FittingRpcServer(new(Shared.Data)) : null);
        var open = Result(await client.Query("scenario.open", Input()));
        var id = open["sessionId"]!.GetValue<string>();
        var step = Result(await client.Query("scenario.step", new { sessionId = id, opId = Guid.NewGuid(),
            expectedRevision = 0, ticks = 30, budgetMs = 30000 }));
        Assert.Equal(30, step["tick"]!.GetValue<int>());
        var commands = step["records"]!.AsArray().SelectMany(r => r!["commands"]!.AsArray()).ToArray();
        Assert.Contains(commands, c => c!["command"]!["action"]!.GetValue<string>() == "activate");
        Assert.Equal(1, commands.Count(c => c!["command"]!["action"]!.GetValue<string>() == "approach"));
        var events = step["frames"]!.AsArray().SelectMany(f => f!["events"]!.AsArray()).ToArray();
        Assert.Contains(events, e => e!["kind"]!.GetValue<string>() == "lockCompleted");
        Assert.Contains(events, e => e!["kind"]!.GetValue<string>() == "turretShot");
        Assert.True(step["frames"]!.AsArray().Last()!["entities"]![0]!["pos"]![0]!.GetValue<double>() > 0);
        var observation = Result(await client.Query("scenario.observe", new { sessionId = id, owner = "red" }));
        Assert.Empty(observation["unsupported"]!.AsArray());
        Assert.Equal("b", JsonNode.Parse(observation["memory"]!.GetValue<string>())!["ships"]!["Alpha"]!["target"]!
            .GetValue<string>());
        using var file = new ReplayTestFile();
        Result(await client.Query("scenario.export", new { sessionId = id, path = file.Path }));
        Assert.Single(file.Read()[0]["bundles"]!.AsObject());
        var verification = ReplayVerifier.Verify(Shared.Data, file.Path);
        Assert.True(verification.Valid, verification.ToString());
        Assert.Equal(0, ReplayTestFile.Cli(file.Path).ExitCode);
        Result(await client.Query("scenario.close", new { sessionId = id }));
    }

    [Fact]
    public async Task Navigation_maneuvers_persist_and_carry_requested_range()
    {
        var source = "module.exports.loop=()=>{const s=Game.ships.Alpha;"
            + "if(Game.time===0)s.orbit('b',1000);"
            + "if(Game.time===1)s.orbit('b',1000);"
            + "if(Game.time===2)s.keepAtRange('b',1500);"
            + "if(Game.time===3)s.alignTo('b');};";
        var session = CombatReplaySession.Open(Shared.Data, Input(source, 4));
        try
        {
            var result = session.Step("maneuvers", 0, 4);
            var commands = result.Records.SelectMany(r => r.Commands).ToArray();
            Assert.Equal(new[] { "orbit", "keepAtRange", "alignTo" },
                commands.Select(c => c.Command.Action).ToArray());
            Assert.Equal(new double?[] { 1000, 1500, null }, commands.Select(c => c.Command.Range));
            var navigation = result.Frames.Select(f => f.Entities[0].Nav!).ToArray();
            Assert.Equal(new[] { "orbit", "orbit", "keepAtRange", "alignTo" }, navigation.Select(n => n.Mode));
            Assert.Equal(new double?[] { 1000, 1000, 1500, null }, navigation.Select(n => n.Distance));
            using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
        }
        finally { await session.CloseAsync(); }
    }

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
        var exportPath = listed["result"]!["tools"]!.AsArray().Single(tool =>
            tool!["name"]!.GetValue<string>() == "scenario.export")!["inputSchema"]!["properties"]!["path"]!;
        Assert.Equal(@"\u0000", exportPath["not"]!["pattern"]!.GetValue<string>());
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
        var rejected = await client.Tool("scenario.export", new { sessionId, path = "invalid\0path" });
        Assert.True(rejected["isError"]!.GetValue<bool>());
        var error = rejected["structuredContent"]!["data"]!;
        Assert.Equal("EXPORT_FAILED", error["code"]!.GetValue<string>());
        Assert.Equal("path", error["path"]!.GetValue<string>());
        await client.Tool("scenario.export", new { sessionId, path = file.Path });
        Assert.Single(file.Read()[0]["bundles"]!.AsObject());
        var verification = ReplayTestFile.Cli(file.Path);
        Assert.Equal(0, verification.ExitCode);
        Assert.Contains("\"valid\":true", verification.Output);
        var closed = await client.Tool("scenario.close", new { sessionId });
        Assert.False(closed["isError"]?.GetValue<bool>() ?? false);
    }

    [Theory]
    [InlineData("module.exports.loop=()=>{RawMemory.set('changed');Game.ships.Alpha.approach('b');while(true){}};")]
    [InlineData("while(true){}")]
    [InlineData("module.exports.loop=()=>{Memory.toJSON=()=>{while(true){}};Game.ships.Alpha.approach('b');};")]
    public async Task Timeout_in_initialization_loop_or_serialization_discards_intents_and_memory(string source)
    {
        var session = CombatReplaySession.Open(Shared.Data, Input(source));
        try
        {
            var step = session.Step("timeout", 0, 2, 30000);
            Assert.Equal(2, step.Tick);
            Assert.All(step.Records, record => Assert.Empty(record.Commands));
            Assert.All(step.Records, record =>
            {
                var diagnostics = Node(record)["scripts"]![0]!;
                Assert.Equal("TIMEOUT", diagnostics["fault"]!.GetValue<string>());
                Assert.Equal("keep", diagnostics["memory"]!["op"]!.GetValue<string>());
                Assert.Equal(20, diagnostics["cpuUsed"]!.GetValue<double>());
            });
            Assert.Equal("{}", Node(session.Observe("red"))["memory"]!.GetValue<string>());
            using var file = new ReplayTestFile(); session.Export(file.Path);
            Assert.True(ReplayVerifier.Verify(Shared.Data, file.Path).Valid);
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Owner_snapshots_memory_and_command_merge_are_independent_and_ordered()
    {
        const string script = "module.exports.loop=()=>{Memory.n=(Memory.n||0)+1;"
            + "for(const s of Object.values(Game.ships)){s.approach(s.system.find(FIND_HOSTILE_SHIPS)[0]);}};";
        var input = Input(script) with { Scripts = new Dictionary<string, IReadOnlyDictionary<string, string>>
            { ["red"] = Bundle(script), ["blue"] = Bundle(script) },
            Commands = [new(1, "red", new("a", "stop"))] };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            session.Apply("manual", 0, "blue", [new("b", "stop")]);
            var first = session.Step("first", 1);
            Assert.Equal(new[] { "blue/script", "blue/manual", "red/script", "red/input" },
                first.Records.Single().Commands.Select(c => c.Owner + "/" + c.Source));
            Assert.All(first.Frames[0].Entities, e => Assert.Equal("stop", e.Nav!.Mode));
            session.Step("second", 2);
            Assert.Equal("{\"n\":2}", Node(session.Observe("red"))["memory"]!.GetValue<string>());
            Assert.Equal("{\"n\":2}", Node(session.Observe("blue"))["memory"]!.GetValue<string>());
            Assert.Single(session.ReplayHeader.GetProperty("bundles").EnumerateObject());
            using var file = new ReplayTestFile(); session.Export(file.Path);
            Assert.True(ReplayVerifier.Verify(Shared.Data, file.Path).Valid);
        }
        finally { await session.CloseAsync(); }
    }

    [Theory]
    [InlineData("Memory.x=1;throw new Error('loop error');", "{\"x\":1}")]
    [InlineData("Memory.self=Memory;", "{}")]
    [InlineData("RawMemory.set('non-json');", "non-json")]
    [InlineData("Memory.x=1;RawMemory.set('raw wins');", "raw wins")]
    [InlineData("RawMemory.set('x'.repeat(2097153));", "{}")]
    public async Task Exceptions_and_raw_memory_preserve_the_documented_commit_policy(string body, string memory)
    {
        var session = CombatReplaySession.Open(Shared.Data,
            Input("module.exports.loop=()=>{if(Game.time<5)return;Game.ships.Alpha.approach('b');" + body + "};"));
        try
        {
            // Accumulate a burst allowance before testing multi-megabyte submission, independently of CPU speed.
            var result = session.Step("first", 0, 6);
            Assert.True(result.Records.Last().Commands.Count == 1,
                JsonSerializer.Serialize(result.Records.Last().Scripts));
            Assert.Equal(memory, Node(session.Observe("red"))["memory"]!.GetValue<string>());
            using var file = new ReplayTestFile(); session.Export(file.Path);
            Assert.True(ReplayVerifier.Verify(Shared.Data, file.Path).Valid);
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Last_successful_maneuver_call_wins_and_unchanged_final_state_is_not_recorded()
    {
        var path = Path.Combine(ScenarioStdioClient.Root, "tests/fixtures/script-maneuver-arbitration.json");
        foreach (var sample in JsonNode.Parse(File.ReadAllText(path))!.AsArray())
        {
            var input = Input("module.exports.loop=()=>{const s=Game.ships.Alpha;"
                + sample!["source"]!.GetValue<string>() + "Memory.calls=(Memory.calls||0)+1;};", 3)
                with { Stations = [new("jita", 5_000_000, 185, 10)] };
            input = input with { Ships = input.Ships.Select(s => s with { Fit = input.Ships[0].Fit }).ToArray() };
            var session = CombatReplaySession.Open(Shared.Data, input);
            try
            {
                var result = session.Step(sample["name"]!.GetValue<string>(), 0, 3);
                Same(sample["actions"], Node(result.Records.SelectMany(r => r.Commands).Select(c => c.Command.Action)));
                Same(sample["memory"], JsonNode.Parse(Node(session.Observe("red"))["memory"]!.GetValue<string>()));
                Assert.All(result.Frames, f => Assert.Equal(sample["state"]!.GetValue<string>(), f.Entities[0].State));
                Assert.All(result.Frames, f => Same(sample["mode"], Node(f.Entities[0].Nav!.Mode)));
                using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
            }
            finally { await session.CloseAsync(); }
        }
    }

    [Fact]
    public async Task Memory_checkpoints_record_historical_values_and_verification_never_executes_source()
    {
        var session = CombatReplaySession.Open(Shared.Data,
            Input("module.exports.loop=()=>{RawMemory.set(String(Game.time));};", 301));
        try
        {
            session.Step("first", 0, 300, 30000); session.Step("second", 1);
            using var file = new ReplayTestFile(); session.Export(file.Path);
            var lines = file.Read();
            Assert.Equal("299", lines.Single(l => l["type"]!.GetValue<string>() == "checkpoint")
                ["memory"]!["red"]!.GetValue<string>());
            var source = JsonNode.Parse("{\"main.js\":\"while(true){}\"}")!;
            lines[0]["input"]!["scripts"]!["red"] = source.DeepClone();
            lines[0]["bundles"] = new JsonObject { [ReplayJson.Hash(source)] = source.DeepClone() };
            file.Write(lines);
            Assert.True(ReplayVerifier.Verify(Shared.Data, file.Path).Valid);
            lines[0]["bundles"]!.AsObject().First().Value!["main.js"] = "altered"; file.Write(lines);
            Assert.StartsWith("header.bundles", ReplayVerifier.Verify(Shared.Data, file.Path).Path);
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Initial_bundle_budget_is_atomic_counts_duplicate_input_and_deduplicates_table()
    {
        var input = Input("module.exports.loop=()=>{};" + new string(' ', 100000));
        var session = CombatReplaySession.Open(Shared.Data, input);
        var bytes = session.RecordBytes; await session.CloseAsync();
        Assert.True(bytes > 200000);
        var baseline = CombatReplaySession.Open(Shared.Data, Input("module.exports.loop=()=>{};"));
        var budget = baseline.RecordBytes + 1000; await baseline.CloseAsync();
        await using var client = new ScenarioStdioClient(new FittingRpcServer(new(Shared.Data),
            new CombatRuleSet(Shared.Data, budget)));
        for (var i = 0; i < 5; i++)
            Assert.Equal(-32003, (await client.Query("scenario.open", input))["error"]!["code"]!.GetValue<int>());
        var small = Input("module.exports.loop=()=>{};");
        var ids = new List<string>();
        for (var i = 0; i < 4; i++) ids.Add(Result(await client.Query("scenario.open", small))
            ["sessionId"]!.GetValue<string>());
        var replace = await client.Query("scenario.apply", new { sessionId = ids[0], opId = Guid.NewGuid(),
            expectedRevision = 0, owner = "red",
            source = Bundle("/*" + new string('x', 100000) + "*/module.exports.loop=()=>{};") });
        Assert.Equal(-32003, replace["error"]!["code"]!.GetValue<int>());
        Result(await client.Query("scenario.step", new { sessionId = ids[0], opId = Guid.NewGuid(),
            expectedRevision = 0 }));
        foreach (var id in ids) Result(await client.Query("scenario.close", new { sessionId = id }));
    }

    [Theory]
    [InlineData("require('../outside');")]
    [InlineData("require('fs');")]
    [InlineData("require('missing');")]
    public async Task Package_only_require_reports_errors_without_faulting_combat(string body)
    {
        var session = CombatReplaySession.Open(Shared.Data, Input("module.exports.loop=()=>{" + body + "};"));
        try
        {
            var result = session.Step("all", 0, 2);
            Assert.Equal(2, result.Tick);
            Assert.Empty(result.Records.Last().Commands);
            Assert.NotNull(Node(result.Records.Last())["scripts"]![0]!["fault"]);
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Raw_memory_parses_lazily_and_access_failure_keeps_registered_intents()
    {
        var session = CombatReplaySession.Open(Shared.Data, Input("""
            module.exports.loop=()=>{
              if(Game.time<5) return;
              Game.ships.Alpha.approach('b');
              if(Game.time===5) RawMemory.set('not json');
              else if(Game.time===7) Memory.x=1;
            };
            """));
        try
        {
            var result = session.Step("all", 0, 8);
            Assert.Null(Node(result.Records[6])["scripts"]![0]!["fault"]);
            Assert.NotNull(Node(result.Records[7])["scripts"]![0]!["fault"]);
            Assert.Equal("not json", Node(session.Observe("red"))["memory"]!.GetValue<string>());
            using var file = new ReplayTestFile(); session.Export(file.Path);
            Assert.True(ReplayVerifier.Verify(Shared.Data, file.Path).Valid);
        }
        finally { await session.CloseAsync(); }
    }
}
