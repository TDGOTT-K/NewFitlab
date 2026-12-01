using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Host.CombatReplay;
using NEngine.Rules.Eve.Combat;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class ReplayVerifierTests
{
    [Fact]
    public void Batch_exports_match_bytes_with_checkpoint_and_verify_nondefault_rules_and_manual_retarget()
    {
        var input = Guns() with { DurationSeconds = 300 };
        var rules = new CombatRuleSet(Shared.Data, 8_000_000, [6470]);
        var all = CombatReplaySession.Open(Shared.Data, input, rules);
        var singles = CombatReplaySession.Open(Shared.Data, input, rules);
        all.Step("all", 0, 300, 30000);
        for (var tick = 0; tick < 300; tick++) singles.Step("tick" + tick, singles.Revision);
        using var a = new ReplayTestFile(); using var b = new ReplayTestFile();
        all.Export(a.Path); singles.Export(b.Path);
        Assert.Equal(File.ReadAllBytes(a.Path), File.ReadAllBytes(b.Path));
        Assert.True(ReplayVerifier.Verify(Shared.Data, a.Path).Valid);
        var lines = a.Read();
        Assert.Single(lines, l => (string?)l["type"] == "checkpoint");
        Assert.All(lines, line => Assert.Equal(ReplayJson.Bytes(line).LongLength + 1, ReplayJson.Size(line)));
        var retarget = CombatReplaySession.Open(Shared.Data, Guns());
        retarget.Step("first", 0, 2);
        retarget.Apply("target", 1, "red", [new("a", "activate", "high:0", "c")]);
        retarget.Apply("reject", 2, "blue", [new("a", "activate", "high:0", "b")]);
        retarget.Step("second", 3, 3);
        Assert.Equal("c", retarget.Frames(3, 3).Frames[0].Entities.Single(e => e.Id == "a").Modules[0].TargetId);
        Assert.Contains(retarget.Frames(3, 3).Frames[0].Events,
            e => e.Kind == "commandApplied" && e.SourceId == "a" && e.TargetId == "c");
        Assert.Contains(retarget.Frames(3, 3).Frames[0].Events, e => e.Kind == "commandRejected");
        retarget.Export(b.Path);
        Assert.True(ReplayVerifier.Verify(Shared.Data, b.Path).Valid);
        Assert.False(b.Read()[^1]["completed"]!.GetValue<bool>());
    }

    [Fact] public async Task Timed_weapon_activation_uses_lock_state_at_its_event_time()
    {
        var original = Guns();
        var input = original with { DurationSeconds = 4, Ships = original.Ships.Take(2).ToArray(),
            Commands = [new(1, "red", new("a", "lock", Target: "b"))],
            Scripts = new Dictionary<string, IReadOnlyDictionary<string, string>>
            { ["red"] = new Dictionary<string, string> { ["main.js"] = "module.exports.loop=()=>{};" } },
            Setup = "setup.place('b',[5000,0,0],[0,0,0]);" };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            var events = session.Step("lock-step", 0).Frames.Single().Events;
            var complete = (long)Assert.Single(events, e => e.Kind == "lockStarted").Details["completeUs"]!;
            session.Step("wait", 1);
            var times = new[] { complete - 1, complete, complete + 1 };
            session.Apply("fire-queue", 2, "red", [new("a", "activate", "high:0", "b", times[0]),
                new("a", "activate", "high:0", "b", times[1]),
                new("a", "activate", "high:0", "b", times[2])]);
            var result = session.Step("fire-step", 3);
            events = result.Frames.Single().Events;
            var outcomes = events.Where(e => e.Kind is "commandApplied" or "commandRejected").ToArray();
            Assert.Equal(new[] { "commandRejected", "commandApplied", "commandApplied" },
                outcomes.Select(e => e.Kind));
            Assert.Equal(times, outcomes.Select(e => e.TimeUs));
            Assert.Equal(complete, Assert.Single(events, e => e.Kind == "lockCompleted").TimeUs);
            Assert.Equal(complete, Assert.Single(events, e => e.Kind == "turretShot").TimeUs);
            Assert.Equal("b", result.Frames.Single().Entities.Single(e => e.Id == "a").Modules[0].TargetId);
            Assert.Equal(times, result.Records.Single().Commands.Select(c => c.Command.TimeUs!.Value));
            session.Apply("implicit-target", 4, "red", [new("a", "activate", "high:0")]);
            events = session.Step("verify-implicit-target", 5).Frames.Single().Events;
            Assert.Contains(events, e => e.Kind == "commandApplied" && e.TargetId == "b");
            using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Theory]
    [InlineData("shield", "0", "frame.entities[0].hp[0]")]
    [InlineData("impact", "0", "frame.events[")]
    [InlineData("typeId", "header", "header.manifest.entities[0].typeId")]
    [InlineData("base", "header", "header.manifest.entities[0].base.shield")]
    public void Output_tampering_reports_first_tick_and_path(string field, string tick, string path)
    {
        using var file = Export(Guns());
        var lines = file.Read();
        if (field == "shield") lines[1]["frame"]!["entities"]![0]!["hp"]![0] = -10;
        if (field == "impact")
        {
            var shot = lines[1]["frame"]!["events"]!.AsArray().First(e => e!["impact"] is not null)!;
            shot["impact"]![0] = -10;
        }
        if (field == "typeId") lines[0]["manifest"]!["entities"]![0]!["typeId"] = 123;
        if (field == "base") lines[0]["manifest"]!["entities"]![0]!["base"]!["shield"] = -10;
        file.Write(lines);
        var result = ReplayVerifier.Verify(Shared.Data, file.Path);
        Assert.False(result.Valid); Assert.Equal(tick, result.Tick); Assert.StartsWith(path, result.Path);
        var cli = ReplayTestFile.Cli(file.Path);
        Assert.Equal(1, cli.ExitCode); Assert.Contains(result.Path, cli.Output);
    }

    [Theory, InlineData("manifest.engineVersion", "other", false), InlineData("manifest.dataBuild", -1, false)]
    [InlineData("manifest.ruleSetId", "sha256:bad", false), InlineData("input.ruleSetId", "sha256:bad", false)]
    [InlineData("ruleSet.parameters.tickUs", 2, false), InlineData("ruleSet.parameters.tickUs", 2, true)]
    [InlineData("ruleSet.formatVersion", "combat-rules-v1", true), InlineData("ruleSet.formatVersion", "other", true)]
    [InlineData("ruleSet.staticCoverage.0.reason", "changed", false)]
    [InlineData("ruleSet.parameters.targetingPolicy", "fitted-lock-acquisition-v1", true)]
    [InlineData("ruleSet.parameters.targeting.capacity", 4, true)]
    [InlineData("ruleSet.parameters.targeting.occupancy", "pending-only", true)]
    [InlineData("ruleSet.parameters.targeting.acquisition", "single", true)]
    [InlineData("ruleSet.parameters.scripts.pendingLocksPerShip", 1, true)]
    public void Incompatible_packages_fail_before_world_admission(string field, object value, bool rehash)
    {
        using var file = Export(Guns()); var lines = file.Read(); var header = lines[0];
        var path = field.Split('.'); var parent = header;
        foreach (var key in path[..^1]) parent = parent is JsonArray ? parent[int.Parse(key)]! : parent[key]!;
        parent[path[^1]] = JsonValue.Create(value);
        if (value is "combat-rules-v1")
        {
            var parameters = header["ruleSet"]!["parameters"]!.AsObject(); parameters.Remove("targeting");
            parameters["targetingPolicy"] = "fitted-lock-acquisition-v1";
            parameters["scripts"]!["pendingLocksPerShip"] = 1;
        }
        if (rehash) header["manifest"]!["ruleSetId"] = ReplayJson.Hash(header["ruleSet"]);
        // Make the fit inadmissible: version failures must still be reported before world construction.
        header["input"]!["ships"]![0]!["fit"]!["hullTypeId"] = -1;
        file.Write(lines);
        var result = ReplayVerifier.Verify(Shared.Data, file.Path);
        Assert.Equal("VERSION_MISMATCH", result.Code); Assert.Equal("header", result.Tick);
        Assert.StartsWith("header.", result.Path);
    }

    [Theory]
    [InlineData("missingZero")]
    [InlineData("gap")]
    [InlineData("time")]
    [InlineData("command")]
    [InlineData("footer")]
    [InlineData("trailing")]
    [InlineData("coordinates")]
    [InlineData("eventOrder")]
    [InlineData("unknownEntity")]
    public void Malformed_structure_and_footer_are_rejected(string fault)
    {
        using var file = Export(Guns()); var lines = file.Read();
        switch (fault)
        {
            case "missingZero": lines.RemoveAt(1); break;
            case "gap": lines[2]["tick"] = 2; break;
            case "time": lines[2]["frame"]!["timeUs"] = 2; break;
            case "command": lines[2]["record"]!["commands"]![0]!["commandSeq"] = 2; break;
            case "footer": lines.RemoveAt(lines.Count - 1); break;
            case "trailing": lines.Add(lines[^1].DeepClone()); break;
            case "coordinates": lines[1]["frame"]!["entities"]![0]!["pos"]![0] = "NaN"; break;
            case "eventOrder": lines[1]["frame"]!["events"]![1]!["seq"] = -1; break;
            case "unknownEntity": lines[1]["frame"]!["entities"]![0]!["id"] = "unspawned"; break;
        }
        file.Write(lines);
        Assert.False(ReplayVerifier.Verify(Shared.Data, file.Path).Valid);
    }

    [Fact]
    public void Normalized_initial_state_is_readmitted_and_setup_source_is_never_executed()
    {
        using var file = Export(Guns()); var lines = file.Read();
        Assert.Null(lines[0]["input"]!["setup"]);
        Assert.Equal(64, lines[0]["manifest"]!["setupSourceHash"]!.GetValue<string>().Length);
        lines[0]["input"]!["setup"] = "while (true) {}";
        file.Write(lines);
        var result = ReplayVerifier.Verify(Shared.Data, file.Path);
        Assert.False(result.Valid); Assert.Equal("header.input.setup", result.Path);
        lines[0]["input"]!.AsObject().Remove("setup");
        lines[0]["initialState"]!["ships"]![0]!["fractions"]!["shield"] = -1;
        file.Write(lines);
        Assert.False(ReplayVerifier.Verify(Shared.Data, file.Path).Valid);
    }

    [Theory]
    [InlineData("input", "header", "header.input")]
    [InlineData("ship", "header", "header.input.ships[0]")]
    [InlineData("initialState", "header", "header.initialState")]
    [InlineData("initialShip", "header", "header.initialState.ships[0]")]
    [InlineData("command", "1", "record.commands[0]")]
    public void Null_admission_objects_are_reported_as_replay_errors(string field, string tick, string path)
    {
        using var file = Export(Guns()); var lines = file.Read();
        if (field == "input") lines[0]["input"] = null;
        if (field == "ship") lines[0]["input"]!["ships"]![0] = null;
        if (field == "initialState") lines[0]["initialState"] = null;
        if (field == "initialShip") lines[0]["initialState"]!["ships"]![0] = null;
        if (field == "command") lines[2]["record"]!["commands"]![0] = null;
        file.Write(lines);
        var result = ReplayVerifier.Verify(Shared.Data, file.Path);
        Assert.False(result.Valid); Assert.Equal(tick, result.Tick); Assert.Equal(path, result.Path);
    }

    [Fact]
    public void Recorded_commands_are_consumed_once_and_number_spelling_is_canonical()
    {
        using var file = Export(Guns()); var lines = file.Read();
        lines[0]["input"]!["commands"] = new JsonArray();
        lines[2]["record"]!["scripts"] = JsonNode.Parse("""
            [{"owner":"red","cpuUsed":123,"logs":["recorded only"],"memory":{"op":"set","value":"{}"}}]
            """);
        // A verifier re-running input commands instead of the record would lose this activation.
        file.Write(lines);
        Assert.True(ReplayVerifier.Verify(Shared.Data, file.Path).Valid);
        Assert.Equal(ReplayJson.Bytes(JsonNode.Parse("{\"x\":1.0,\"y\":1e-7}")),
            ReplayJson.Bytes(JsonNode.Parse("{\"y\":0.0000001,\"x\":1}")));
        Assert.Equal(ReplayJson.Bytes(JsonNode.Parse("1e17")), ReplayJson.Bytes(JsonNode.Parse("100000000000000000")));
        Assert.Equal("18446744073709551615", System.Text.Encoding.UTF8.GetString(ReplayJson.Bytes(ulong.MaxValue)));
        var command = new RecordedCommand(7, "red", "manual", 3, new ReplayCommand("ship", "activate"));
        Assert.Equal(ReplayJson.Bytes(command).LongLength + 1, ReplayJson.Size(command));
    }

    [Theory, InlineData(72057594037927936UL), InlineData(ulong.MaxValue)]
    public void Manifest_seed_must_match_input_exactly(ulong seed)
    {
        using var file = Export(Guns() with { Seed = seed }); var lines = file.Read();
        Assert.True(ReplayVerifier.Verify(Shared.Data, file.Path).Valid);
        Assert.Equal(seed, lines[0]["manifest"]!["seed"]!.GetValue<ulong>());
        lines[0]["manifest"]!["seed"] = 72057594037927940UL;
        file.Write(lines);
        Assert.Equal(new ReplayVerification(false, "REPLAY_MISMATCH", "header", "header.manifest.seed"),
            ReplayVerifier.Verify(Shared.Data, file.Path));
    }

    [Theory, InlineData("null"), InlineData("[]")]
    [InlineData("""{"z":[true,false,null,"λ\\\"\n"],"a":18446744073709551615,"n":1.0,"tiny":1e-7}""")]
    public void Canonical_text_matches_existing_bytes(string json)
    {
        var value = JsonNode.Parse(json);
        if (value is JsonObject obj) obj["padding"] = new string('界', 4096);
        Assert.Equal(ReplayJson.Bytes(value).LongLength + 1, ReplayJson.Size(value));
        var text = (string)typeof(ReplayJson).GetMethod("Text", BindingFlags.Static | BindingFlags.NonPublic)!
            .MakeGenericMethod(typeof(JsonNode)).Invoke(null, [value])!;
        Assert.Equal(Encoding.UTF8.GetString(ReplayJson.Bytes(value)), text);
        Assert.Equal(ReplayJson.Bytes(value), Encoding.UTF8.GetBytes(text));
        using var duplicate = JsonDocument.Parse("{\"z\":1,\"z\":2,\"escaped\\u03bb\":\"界\\n\"}");
        Assert.Equal(ReplayJson.Bytes(duplicate.RootElement).LongLength + 1,
            ReplayJson.Size(duplicate.RootElement));
    }

    [Theory]
    [InlineData("{\"n\":[-9223372036854775808,9223372036854775807,18446744073709551615]}")]
    [InlineData("[-1.7976931348623157e308,1.7976931348623157e308,5e-324,-0.0,1e17,1e-7]")]
    [InlineData("{\"λ😀\":{\"empty\":{},\"array\":[null,[],true,false]}}")]
    public void Count_only_output_matches_canonical_bytes_across_buffer_commits(string json)
    {
        var value = new JsonObject { ["nested"] = JsonNode.Parse(json),
            ["longToken"] = new string('界', 40000) + "😀\"\\\n\r\t\0",
            ["manyTokens"] = new JsonArray(Enumerable.Range(0, 2000)
                .Select(i => (JsonNode?)new JsonObject { ["i"] = i, ["text"] = "λ😀\"\\\n" }).ToArray()) };
        var bytes = ReplayJson.Bytes(value);
        Assert.Equal(bytes.LongLength + 1, ReplayJson.Size(value));
        Assert.Equal(bytes, ReplayJson.Bytes(value));
    }

    [Theory]
    [InlineData("{\"z\":1,\"a\":{},\"z\":[{\"b\":2.0,\"a\":true}]}",
        "{\"a\":{},\"z\":1,\"z\":[{\"a\":true,\"b\":2}]}")]
    [InlineData("{\"\\u0062\":null,\"a\":[{}, {\"z\":false,\"a\":0}]}",
        "{\"a\":[{},{\"a\":0,\"z\":false}],\"b\":null}")]
    [InlineData("""{"displacement":{"delayUs":72057594037927936}}""",
        """{"displacement":{"delayUs":72057594037927940}}""")]
    public void Count_enumeration_preserves_exact_record_bytes(string json, string canonical)
    {
        using var document = JsonDocument.Parse(json);
        var bytes = Encoding.UTF8.GetBytes(canonical);
        Assert.Equal(bytes.LongLength + 1, ReplayJson.Size(document.RootElement));
        Assert.Equal(bytes, ReplayJson.Bytes(document.RootElement));
    }

    internal static ScenarioInput Guns()
    {
        var fit = CombatReplaySessionTests.Fit("[Rifter, gun]\n\n\n200mm AutoCannon II, EMP S\n", true);
        var target = CombatReplaySessionTests.Fit("[Rifter, target]\n");
        return new(17, 10, [new("red", "Red", "#c44"), new("blue", "Blue", "#44c")],
            [new("a", "red", "A", fit), new("b", "blue", "B", target), new("c", "blue", "C", target)],
            [new(1, "red", new("a", "activate", "high:0", "b"))], Setup: """
                setup.place('b', [1000, 0, 0], [0, 0, 0]); setup.place('c', [1100, 0, 0], [0, 0, 0]);
                setup.lock('a', 'b'); setup.lock('a', 'c'); setup.setModuleTarget('a', 'high:0', 'b');
                setup.setModuleState('a', 'high:0', 'active');
                """);
    }

    [Fact]
    public void Downgraded_and_budget_exhausted_replays_keep_their_admission_and_partial_footer()
    {
        var input = CombatReplaySessionTests.Burst();
        var session = CombatReplaySession.Open(Shared.Data, input);
        var limited = CombatReplaySession.Open(Shared.Data, input,
            new CombatRuleSet(Shared.Data, session.RecordBytes + 10000));
        limited.Apply("activate", 0, "red", [new("a", "activate", "med:0", "c")]);
        var result = limited.Step("budget", 1, 30);
        Assert.Equal("RECORD_BUDGET", result.StopReason);
        using var file = new ReplayTestFile(); limited.Export(file.Path);
        Assert.True(ReplayVerifier.Verify(Shared.Data, file.Path).Valid);
        Assert.False(file.Read()[^1]["completed"]!.GetValue<bool>());
    }

    [Theory]
    [InlineData("requested", "header.manifest.degraded[0]")]
    [InlineData("admitted", "header.initialState.ships[0].modules[0].state")]
    [InlineData("effectId", "header.manifest.degraded[0].effectId")]
    [InlineData("reason", "header.manifest.degraded[0].reason")]
    [InlineData("omitted", "header.manifest.degraded[0]")]
    public void Downgrade_requests_admitted_state_and_diagnostics_are_independently_verified(
        string field, string path)
    {
        using var file = Export(CombatReplaySessionTests.Burst());
        var lines = file.Read();
        Assert.True(ReplayVerifier.Verify(Shared.Data, file.Path).Valid);
        if (field == "requested") lines[0]["input"]!["ships"]![0]!["fit"]!["modules"]![0]!["state"] = "offline";
        if (field == "admitted") lines[0]["initialState"]!["ships"]![0]!["modules"]![0]!["state"] = "active";
        if (field == "effectId") lines[0]["manifest"]!["degraded"]![0]!["effectId"] = -1;
        if (field == "reason") lines[0]["manifest"]!["degraded"]![0]!["reason"] = "forged";
        if (field == "omitted") lines[0]["manifest"]!["degraded"] = new JsonArray();
        file.Write(lines);
        var result = ReplayVerifier.Verify(Shared.Data, file.Path);
        Assert.False(result.Valid); Assert.Equal("header", result.Tick);
        Assert.Equal(path, result.Path);
    }

    private static ReplayTestFile Export(ScenarioInput input)
    {
        var session = CombatReplaySession.Open(Shared.Data, input);
        session.Step("all", 0, 5);
        var file = new ReplayTestFile(); session.Export(file.Path); return file;
    }

    [Fact]
    public void Footer_must_follow_the_single_tick_that_exhausts_the_record_budget()
    {
        var input = Guns();
        var initial = CombatReplaySession.Open(Shared.Data, input);
        var limited = CombatReplaySession.Open(Shared.Data, input,
            new CombatRuleSet(Shared.Data, initial.RecordBytes + 100));
        limited.Step("all", 0, 5);
        Assert.Equal(1, limited.Tick);
        using var file = new ReplayTestFile(); limited.Export(file.Path);
        Assert.True(ReplayVerifier.Verify(Shared.Data, file.Path).Valid);
        using var complete = Export(input); var lines = complete.Read();
        lines[0] = JsonNode.Parse(limited.ReplayHeader.GetRawText())!;
        file.Write(lines);
        var result = ReplayVerifier.Verify(Shared.Data, file.Path);
        Assert.False(result.Valid); Assert.Equal("1", result.Tick); Assert.Equal("footer", result.Path);
    }
}
