using System.Diagnostics;
using System.Text.Json.Nodes;
using NEngine.Host;
using NEngine.Host.CombatReplay;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class ScenarioRpcTests
{
    private static string Op() => Guid.NewGuid().ToString();
    private static JsonNode Input => JsonNode.Parse(File.ReadAllText(Path.Combine(ScenarioStdioClient.Root,
        "tests/fixtures/combat-replay-v1/rifter.request.json")))!;
    private static JsonNode DirectionalContacts => JsonNode.Parse(File.ReadAllText(Path.Combine(
        ScenarioStdioClient.Root, "tests/fixtures/combat-replay-v1/directional-contacts.json")))!;
    private static JsonNode Fit => Input["ships"]![0]!["fit"]!;
    private static JsonNode Result(JsonNode reply)
    { Assert.True(reply["error"] is null, reply.ToJsonString()); return reply["result"]!; }
    private static string Session(JsonNode reply) => Result(reply)["sessionId"]!.GetValue<string>();
    private static void Error(JsonNode reply, int code)
    { Assert.Null(reply["result"]); Assert.Equal(code, reply["error"]!["code"]!.GetValue<int>()); }

    [Fact]
    public async Task Directional_contacts_filter_the_current_owner_observation_over_stdio()
    {
        var fixture = DirectionalContacts;
        await using var client = new ScenarioStdioClient();
        var sessionId = Session(await client.Query("scenario.open", fixture["input"]!));
        Result(await client.Query("scenario.step", new { sessionId, opId = Op(), expectedRevision = 0 }));
        var range = new { sessionId, fromTick = 0, toTick = 1 };
        var before = Result(await client.Query("scenario.frames", range));
        foreach (var sample in fixture["queries"]!.AsArray())
        {
            var parameters = sample!["params"]!;
            parameters["sessionId"] = sessionId;
            var reply = await client.Query("scenario.directionalContacts", parameters);
            var payload = sample["result"] is null ? "error" : "result";
            Assert.True(JsonNode.DeepEquals(sample[payload], reply[payload]), reply.ToJsonString());
        }
        Assert.True(JsonNode.DeepEquals(before, Result(await client.Query("scenario.frames", range))));
        Assert.Equal(1, Result(await client.Query("scenario.observe", new { sessionId, owner = "red" }))
            ["revision"]!.GetValue<int>());
    }

    [Fact]
    public async Task Directional_contacts_are_discoverable_and_read_only_over_mcp()
    {
        const string name = "scenario.directionalContacts", observe = "scenario.observe";
        await using var client = new McpStdioClient();
        Result(await client.Query("initialize", new { protocolVersion = "2025-06-18" }));
        var tools = Result(await client.Query("tools/list", new { }))["tools"]!.AsArray();
        var tool = Assert.Single(tools, t => t!["name"]!.GetValue<string>() == name)!;
        var fixture = DirectionalContacts;
        var schema = tool["inputSchema"]!;
        foreach (var readTool in new[] { tool, Assert.Single(tools, t => (string?)t!["name"] == observe)! })
            Assert.True((bool?)readTool["annotations"]?["readOnlyHint"] == true
                && JsonNode.DeepEquals(fixture["mcpOwner"], readTool["inputSchema"]!["properties"]!["owner"]));
        var tick = schema["properties"]!["tick"]!;
        Assert.Equal("integer", tick["type"]!.GetValue<string>());
        Assert.Equal(0, tick["minimum"]!.GetValue<int>());
        Assert.Equal(3600, tick["maximum"]!.GetValue<int>());
        Assert.True(JsonNode.DeepEquals(fixture["mcpRequired"], schema["required"]));
        Assert.True(JsonNode.DeepEquals(fixture["mcpObserverId"], schema["properties"]!["observerId"]));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""["x","y","z"]"""),
            schema["properties"]!["direction"]!["required"]));
        Assert.All(schema["properties"]!["direction"]!["properties"]!.AsObject(),
            axis => Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{"type":"number"}"""), axis.Value)));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{"const":{"x":0,"y":0,"z":0}}"""),
            schema["properties"]!["direction"]!["not"]));
        const string open = "scenario.open";
        var openSchema = Assert.Single(tools, t => t!["name"]!.GetValue<string>() == open)!["inputSchema"]!;
        const string offline = "allowOfflineUnsupported";
        Assert.DoesNotContain(openSchema["required"]!.AsArray(), field => field!.GetValue<string>() == offline);
        var offlineSchema = new JsonObject
        {
            ["type"] = "boolean",
            ["default"] = false,
            ["description"] = "Rejects effective unsupported combat effects by default. "
                + "Set to true to try taking affected modules offline.",
        };
        Assert.True(JsonNode.DeepEquals(offlineSchema, openSchema["properties"]![offline]));
        Assert.DoesNotContain(openSchema["required"]!.AsArray(), field => field!.GetValue<string>() == "grids");
        var grids = Assert.IsType<JsonObject>(openSchema["properties"]!["grids"])["oneOf"]!.AsArray();
        Assert.Equal(new[] { "array", "null" }, grids.Select(option => option!["type"]!.GetValue<string>()));
        var grid = grids[0]!["items"]!;
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""["id","min","max"]"""), grid["required"]));
        Assert.Equal("string", grid["properties"]!["id"]!["type"]!.GetValue<string>());
        var point = JsonNode.Parse("""
            {"type":"object","properties":{"x":{"type":"number"},"y":{"type":"number"},"z":{"type":"number"}},
             "required":["x","y","z"],"additionalProperties":false}
            """);
        Assert.True(JsonNode.DeepEquals(point, grid["properties"]!["min"]));
        Assert.True(JsonNode.DeepEquals(point, grid["properties"]!["max"]));
        Assert.False(fixture["input"]!.AsObject().ContainsKey(offline));
        var opened = await client.Tool(open, fixture["input"]!);
        var sessionId = opened["structuredContent"]!["sessionId"]!.GetValue<string>();
        var step = await client.Tool("scenario.step", new { sessionId, opId = Op(), expectedRevision = 0 });
        foreach (var (method, args) in fixture["sessionMethods"]!.AsObject())
        {
            var input = Assert.Single(tools, t => (string?)t!["name"] == method)!["inputSchema"]!;
            Assert.Contains(input["required"]!.AsArray(), field => (string?)field == "sessionId");
            var idSchema = input["properties"]!["sessionId"]!;
            Assert.True(JsonNode.DeepEquals(fixture["sessionSchema"], idSchema));
            var pattern = new System.Text.RegularExpressions.Regex((string)idSchema["pattern"]!);
            Assert.Matches(pattern, sessionId);
            foreach (var (id, error) in fixture["sessionErrors"]!.AsObject())
            {
                args!["sessionId"] = id;
                Assert.Equal(id == "missing", pattern.IsMatch(id));
                var reply = await client.Tool(method, args);
                Assert.True((bool?)reply["isError"] == true
                    && JsonNode.DeepEquals(error, reply["structuredContent"]), reply.ToJsonString());
            }
        }
        foreach (var sample in fixture["queries"]!.AsArray())
        {
            var args = sample!["params"]!;
            args["sessionId"] = sessionId;
            var reply = await client.Tool(name, args);
            Assert.Equal(sample["error"] is not null, reply["isError"]?.GetValue<bool>() ?? false);
            var payload = reply["structuredContent"];
            Assert.True(JsonNode.DeepEquals(sample["result"] ?? sample["error"], payload), reply.ToJsonString());
        }
        foreach (var owner in fixture["observationOwners"]!.AsArray())
        {
            var reply = await client.Tool(observe, new { sessionId, owner = (string?)owner!["id"] });
            var payload = reply["structuredContent"]!;
            Assert.True(JsonNode.DeepEquals((bool)owner!["matches"]! ? step["structuredContent"]!["revision"]
                : fixture["ownerError"], payload["revision"] ?? payload), reply.ToJsonString());
        }
        const string apply = "scenario.apply";
        var properties = Assert.Single(tools, t => (string?)t!["name"] == apply)!["inputSchema"]!["properties"]!;
        var commands = properties["commands"]!;
        var command = (commands["oneOf"]?.AsArray().Single(s => (string?)s!["type"] == "array") ?? commands)
            ["items"]!["properties"]!;
        foreach (var field in new[] { properties["owner"], command["ship"], command["action"] })
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{"type":"string","minLength":1}"""), field));
        foreach (var (expected, payloads) in fixture["applyPayloads"]!.AsObject())
        foreach (var payload in payloads!.AsArray())
        {
            payload!["sessionId"] = sessionId; payload["opId"] = Op(); payload["expectedRevision"] = 1;
            var reply = await client.Tool(apply, payload);
            Assert.Equal(expected, (reply["structuredContent"]!["code"] ?? reply["structuredContent"]!["revision"])
                ?.ToJsonString());
        }
    }

    [Fact]
    public async Task Directional_queries_include_the_published_distance_and_exclude_its_lower_neighbor()
    {
        var input = JsonNode.Parse(File.ReadAllText(Path.Combine(ScenarioStdioClient.Root,
            "tests/fixtures/combat-replay-v1/directional-distance-boundary.json")))!;
        await using var client = new ScenarioStdioClient(new FittingRpcServer(new(Shared.Data),
            new(Shared.Data) { ScriptSpeed = 0.01 }));
        var sessionId = Session(await client.Query("scenario.open", input));
        const string owner = "red", observerId = "observer";
        var observed = Result(await client.Query("scenario.observe", new { sessionId, owner }));
        var tick = observed["tick"]!.GetValue<int>();
        var contact = observed["observation"]!["ships"]!.AsArray().Single(s => (string?)s!["id"] == "contact")!;
        var distance = contact["relative"]![observerId]!["distance"]!.GetValue<double>();
        Task<JsonNode> Query(double rangeMetres) => client.Query("scenario.directionalContacts", new
            { sessionId, owner, tick, observerId, direction = new { x = 1, y = 0, z = 0 }, rangeMetres,
                coneDegrees = 360 });
        Assert.Equal((0, 3d), (tick, distance));
        Assert.Equal("contact", (string?)Assert.Single(Result(await Query(distance)).AsArray()));
        Assert.Empty(Result(await Query(double.BitDecrement(distance))).AsArray());
        Result(await client.Query("scenario.step", new { sessionId, opId = Op(), expectedRevision = 0 }));
        var memory = (string?)Result(await client.Query("scenario.observe", new { sessionId, owner }))["memory"];
        Assert.Equal("{\"boundary\":[0,3,[\"contact\"],[]]}", memory);
    }

    private const string Station =
        """[{"id":"jita","serviceDurationUs":5000000,"chargeTypeId":185,"initialQuantity":10}]""";
    [Theory]
    [InlineData(true, Station)]
    [InlineData(true, null)]
    [InlineData(true, "null")]
    [InlineData(true, "[]")]
    [InlineData(false, Station)]
    public async Task Station_and_neutralizer_families_open_and_step_over_stdio(bool neutralizer, string? stations)
    {
        var input = Input;
        var modules = JsonNode.Parse("""
            [{"rack":"high","index":0,"typeId":2889,"state":"online","chargeTypeId":185}]
            """)!.AsArray();
        if (neutralizer) modules.Add(JsonNode.Parse("""
            {"rack":"high","index":1,"typeId":13003,"state":"online"}
            """));
        input["ships"]![0]!["fit"]!["modules"] = modules;
        await using var client = new ScenarioStdioClient();
        if (stations == Station && neutralizer)
        {
            input["stations"] = new JsonArray((JsonNode?)null);
            var error = (await client.Query("scenario.open", input))["error"]!;
            Assert.Equal((-32602, "INVALID_INPUT", "stations"),
                ((int)error["code"]!, (string?)error["message"], (string?)error["data"]!["path"]));
        }
        if (stations is not null) input["stations"] = JsonNode.Parse(stations);
        var station = stations == Station;
        var sessionId = Session(await client.Query("scenario.open", input));
        if (station) Result(await client.Query("scenario.apply", new { sessionId, opId = Op(), expectedRevision = 0,
            owner = "red", commands = new[] { new ReplayCommand("r1", "dock", Target: "jita") } }));
        var frames = Result(await client.Query("scenario.step", new { sessionId, opId = Op(),
            expectedRevision = station ? 1 : 0, ticks = 7, budgetMs = 30000 }))["frames"]!.AsArray();
        Assert.Equal(station ? "docked" : null, (string?)frames[^1]!["stations"]?[0]?["ships"]?["r1"]);
        Result(await client.Query("scenario.close", new { sessionId }));
    }

    public static IEnumerable<object[]> OpeningInputs => new[] { "offline", "online", "active", "overload" }
        .SelectMany(state => new[] { false, true }.SelectMany(explicitSetup =>
            new[] { false, true }.Select(inProcess => new object[] { state, explicitSetup, inProcess })));

    [Theory]
    [MemberData(nameof(OpeningInputs))]
    public async Task Stdio_opening_defaults_overrides_retries_and_export_preserve_records(
        string state, bool explicitSetup, bool inProcess)
    {
        await using var client = new ScenarioStdioClient(inProcess ? new FittingRpcServer(new(Shared.Data)) : null);
        var input = Input; var fit = input["ships"]![0]!["fit"]!;
        var target = input["ships"]![0]!.DeepClone(); target["id"] = "target"; target["name"] = "Target";
        fit["hullTypeId"] = 626;
        fit["modules"] = JsonNode.Parse($$"""[{"rack":"low","index":0,"typeId":1183,"state":"{{state}}"}]""");
        fit["drones"] = JsonNode.Parse("""[{"index":0,"typeId":2456,"count":1,"active":1}]""");
        input["ships"]!.AsArray().Add(target);
        if (explicitSetup) input["setup"] = $"setup.setModuleState('r1','low:0','{state}');"
            + "setup.lock('r1','target');setup.setDroneState('r1','drone:0',1);"
            + "setup.setDroneTarget('r1','drone:0','target');";
        var opened = Result(await client.Query("scenario.open", input));
        var id = opened["sessionId"]!.GetValue<string>();
        var initial = opened["frame"]!; var module = initial["entities"]![0]!["modules"]![0]!;
        Assert.Equal(explicitSetup || state == "offline" ? state : "online", module["state"]!.GetValue<string>());
        Assert.Equal(explicitSetup && state is "active" or "overload", module["cycleStartUs"] is not null);
        Assert.Equal(explicitSetup ? 3 : 2, initial["entities"]!.AsArray().Count);
        if (!explicitSetup) Assert.DoesNotContain(initial["events"]!.AsArray(),
            e => e!["kind"]!.GetValue<string>() is "activated" or "missileLaunched");
        var opId = Op();
        var apply = Result(await client.Query("scenario.apply",
            new { sessionId = id, opId, expectedRevision = 0, owner = "red",
                commands = new[] { new { ship = "r1", action = "unsupported" } } }));
        var retry = Result(await client.Query("scenario.apply",
            new { sessionId = id, opId, expectedRevision = 0, owner = "red", commands = Array.Empty<object>() }));
        Assert.True(JsonNode.DeepEquals(apply, retry));
        var stale = await client.Query("scenario.step", new { sessionId = id, opId = Op(), expectedRevision = 0 });
        Error(stale, -32001);
        Assert.Equal(1, stale["error"]!["data"]!["details"]!["revision"]!.GetValue<int>());
        Assert.Equal(0, stale["error"]!["data"]!["details"]!["tick"]!.GetValue<int>());
        var stepId = Op();
        var step = Result(await client.Query("scenario.step",
            new { sessionId = id, opId = stepId, expectedRevision = 1, ticks = 2 }));
        Assert.Single(step["records"]![0]!["commands"]!.AsArray());
        Assert.Empty(step["records"]![1]!["commands"]!.AsArray());
        Assert.True(JsonNode.DeepEquals(step, Result(await client.Query("scenario.step",
            new { sessionId = id, opId = stepId, expectedRevision = 1, ticks = 2 }))));
        for (var revision = 2; revision < 66; revision++)
            Result(await client.Query("scenario.apply", new { sessionId = id, opId = Op(),
                expectedRevision = revision, owner = "red", commands = Array.Empty<object>() }));
        Error(await client.Query("scenario.step",
            new { sessionId = id, opId = stepId, expectedRevision = 1 }), -32001);
        var range = Result(await client.Query("scenario.frames", new { sessionId = id, fromTick = 1, toTick = 2 }));
        Assert.True(JsonNode.DeepEquals(step["frames"], range["frames"]));
        Assert.True(JsonNode.DeepEquals(step["records"], range["records"]));
        Assert.Equal(2, Result(await client.Query("scenario.observe", new { sessionId = id, owner = "red" }))
            ["tick"]!.GetValue<int>());
        Error(await client.Query("scenario.export", new { sessionId = id, path = "invalid\0path" }), -32010);
        Result(await client.Query("fit.evaluate", Fit));
        using var file = new ReplayTestFile();
        var exported = Result(await client.Query("scenario.export", new { sessionId = id, path = file.Path }));
        var rows = file.Read();
        Assert.Equal("header", rows[0]["type"]!.GetValue<string>());
        Assert.NotNull(rows[0]["initialState"]); Assert.Null(rows[0]["input"]!["setup"]);
        Assert.Null(rows[1]["record"]);
        Assert.True(JsonNode.DeepEquals(initial, rows[1]["frame"]));
        Assert.True(JsonNode.DeepEquals(range["frames"]![1], rows[3]["frame"]));
        Assert.Equal(rows[^1]["finalHash"]!.GetValue<string>(), exported["finalHash"]!.GetValue<string>());
        Assert.Equal(new FileInfo(file.Path).Length, exported["bytes"]!.GetValue<long>());
        file.Verify();
        Result(await client.Query("scenario.close", new { sessionId = id }));
        Error(await client.Query("scenario.frames", new { sessionId = id, fromTick = 0, toTick = 0 }), -32005);
    }

    [Fact]
    public async Task Budget_errors_are_atomic_and_completed_ticks_remain_readable_over_stdio()
    {
        var typed = System.Text.Json.JsonSerializer.Deserialize<ScenarioInput>(Input.ToJsonString(),
            FitEvalContract.Json)!;
        var initialBytes = CombatReplaySession.Open(Shared.Data, typed).RecordBytes;
        await using var tiny = new ScenarioStdioClient(new FittingRpcServer(new(Shared.Data),
            new CombatRuleSet(Shared.Data, 1)));
        for (var i = 0; i < 5; i++) Error(await tiny.Query("scenario.open", Input), -32003);
        await using var client = new ScenarioStdioClient(new FittingRpcServer(new(Shared.Data),
            new CombatRuleSet(Shared.Data, initialBytes + 1000)));
        var id = Session(await client.Query("scenario.open", Input));
        Error(await client.Query("scenario.apply", new { sessionId = id, opId = Op(), expectedRevision = 0,
            owner = "red", commands = new[] { new { ship = "r1", action = new string('x', 2000) } } }), -32003);
        var opId = Op();
        var step = Result(await client.Query("scenario.step", new { sessionId = id, opId,
            expectedRevision = 0, ticks = 30 }));
        Assert.Equal("RECORD_BUDGET", step["stopReason"]!.GetValue<string>());
        Assert.False(step["completed"]!.GetValue<bool>());
        Assert.Equal(step["tick"]!.GetValue<int>(), step["frames"]!.AsArray().Count);
        Error(await client.Query("scenario.step", new { sessionId = id, opId = Op(), expectedRevision = 1 }), -32003);
        Assert.True(JsonNode.DeepEquals(step, Result(await client.Query("scenario.step",
            new { sessionId = id, opId, expectedRevision = 0 }))));
        Result(await client.Query("scenario.frames",
            new { sessionId = id, fromTick = 0, toTick = step["tick"]!.GetValue<int>() }));
        Result(await client.Query("scenario.close", new { sessionId = id }));
    }

    [Fact]
    public async Task Idle_sessions_can_be_repeatedly_opened_and_closed_over_stdio()
    {
        await using var client = new ScenarioStdioClient();
        var input = Input;
        for (var i = 0; i < 128; i++)
        {
            var sessionId = Session(await client.Query("scenario.open", input));
            Assert.Empty(Result(await client.Query("scenario.close", new { sessionId })).AsObject());
        }
    }

    [Fact]
    public async Task Long_step_does_not_queue_fitting_and_close_delivers_step_before_releasing_session()
    {
        await using var client = new ScenarioStdioClient();
        var input = Input; input["durationSeconds"] = 3600;
        var ship = input["ships"]![0]!.DeepClone();
        for (var i = 1; i < 100; i++)
        {
            var copy = ship.DeepClone(); copy["id"] = "r" + (i + 1); copy["name"] = "Rifter " + (i + 1);
            input["ships"]!.AsArray().Add(copy);
        }
        var id = Session(await client.Query("scenario.open", input));
        var other = Session(await client.Query("scenario.open", Input));
        Result(await client.Query("fit.evaluate", Fit)); // Warm reader-thread evaluation.
        var step = await client.Send("scenario.step", new { sessionId = id, opId = Op(),
            expectedRevision = 0, ticks = 3600, budgetMs = 60000 });
        var busy = await client.Send("scenario.apply", new { sessionId = id, opId = Op(),
            expectedRevision = 1, owner = "red", commands = Array.Empty<object>() });
        var clock = Stopwatch.StartNew();
        var fit = await client.Send("fit.evaluate", Fit);
        Result(await client.Receive(fit)); Assert.True(clock.ElapsedMilliseconds < 2000);
        Error(await client.Receive(busy), -32002);
        var observation = Result(await client.Query("scenario.observe", new { sessionId = id, owner = "red" }));
        Assert.True(observation["tick"]!.GetValue<int>() < 3600);
        Result(await client.Query("scenario.step", new { sessionId = other, opId = Op(), expectedRevision = 0 }));
        var close = await client.Send("scenario.close", new { sessionId = id });
        var closeAgain = await client.Send("scenario.close", new { sessionId = id });
        var closing = await client.Send("scenario.observe", new { sessionId = id, owner = "red" });
        Result(await client.Query("engine.info", new { }));
        var final = Result(await client.Receive(step));
        Assert.False(final["completed"]!.GetValue<bool>());
        Assert.InRange(final["tick"]!.GetValue<int>(), 1, 3599);
        Result(await client.Receive(close)); Result(await client.Receive(closeAgain));
        Assert.True(client.ArrivalOrder.IndexOf(fit) < client.ArrivalOrder.IndexOf(step));
        Assert.True(client.ArrivalOrder.IndexOf(step) < client.ArrivalOrder.IndexOf(close));
        Assert.Contains((await client.Receive(closing))["error"]!["code"]!.GetValue<int>(), new[] { -32005, -32006 });
        var cancelStep = await client.Send("scenario.step", new { sessionId = other, opId = Op(),
            expectedRevision = 1, ticks = 30, budgetMs = 60000 });
        Result(await client.Query("scenario.cancel", new { sessionId = other }));
        var canceled = Result(await client.Receive(cancelStep));
        Assert.True(canceled["tick"]!.GetValue<int>() >= 2);
        Result(await client.Query("scenario.close", new { sessionId = other }));
    }

    [Fact]
    public void Goldens_admission_batches_and_four_session_limit_lock_the_wire_contract()
    {
        var server = new FittingRpcServer(new(Shared.Data));
        JsonNode Query(string method, object parameters)
            => JsonNode.Parse(server.ProcessLine(System.Text.Json.JsonSerializer.Serialize(
                new { jsonrpc = "2.0", id = 1, method, @params = parameters }, FitEvalContract.Json))!)!;
        JsonNode Fixture(string name) => JsonNode.Parse(File.ReadAllText(Path.Combine(ScenarioStdioClient.Root,
            "tests/fixtures/combat-replay-v1", name)))!;
        var open = Result(Query("scenario.open", Input));
        var id = open["sessionId"]!.GetValue<string>();
        open["sessionId"] = "__SESSION_ID__";
        open["manifest"]!["engineVersion"] = "__ENGINE_VERSION__";
        open["manifest"]!["ruleSetId"] = "__RULE_SET_ID__";
        Assert.True(JsonNode.DeepEquals(Fixture("rifter.response.json"), open));
        var applied = Result(Query("scenario.apply", new { sessionId = id,
            opId = "00000000-0000-4000-8000-000000000001", expectedRevision = 0,
            owner = "red", commands = Array.Empty<object>() }));
        Assert.True(JsonNode.DeepEquals(Fixture("apply.response.json"), applied));
        var step = Result(Query("scenario.step", new { sessionId = id,
            opId = "00000000-0000-4000-8000-000000000002", expectedRevision = 1, ticks = 2 }));
        var expected = Fixture("step.response.json");
        // Header engineVersion length varies by build; accounting is separately tested against live budgets.
        Assert.True(step["recordBytes"]!.GetValue<long>() > 0);
        step.AsObject().Remove("recordBytes"); expected.AsObject().Remove("recordBytes");
        Assert.True(JsonNode.DeepEquals(expected, step), step.ToJsonString());
        Assert.True(JsonNode.DeepEquals(Fixture("frames.response.json"), Result(Query("scenario.frames",
            new { sessionId = id, fromTick = 0, toTick = 2 }))));
        Assert.True(JsonNode.DeepEquals(Fixture("observe.response.json"), Result(Query("scenario.observe",
            new { sessionId = id, owner = "red" }))));
        foreach (var sample in Fixture("errors.json").AsArray())
        {
            var parameters = sample!["params"]!.DeepClone();
            if (parameters["sessionId"]!.GetValue<string>() == "__SESSION_ID__") parameters["sessionId"] = id;
            Assert.True(JsonNode.DeepEquals(sample["error"],
                Query(sample["method"]!.GetValue<string>(), parameters)["error"]));
        }
        var ids = new List<string> { id };
        for (var i = 0; i < 3; i++) ids.Add(Session(Query("scenario.open", Input)));
        Error(Query("scenario.open", Input), -32007);
        foreach (var sessionId in ids) Result(Query("scenario.close", new { sessionId }));
        var malformed = Input; malformed["ships"]!.AsArray().Add(null);
        Error(Query("scenario.open", malformed), -32602);
        Error(Query("scenario.step", new { sessionId = "missing", opId = Op(), expectedRevision = 0, extra = 1 }),
            -32602);
        var batch = server.ProcessLine("[{\"jsonrpc\":\"2.0\",\"method\":\"engine.info\"},"
            + "{\"jsonrpc\":\"2.0\",\"id\":\"fit\",\"method\":\"engine.info\"}]");
        Assert.Single(JsonNode.Parse(batch!)!.AsArray());
    }
}
