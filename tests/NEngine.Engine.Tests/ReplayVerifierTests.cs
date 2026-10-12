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
        Assert.Single(a.Read(), l => (string?)l["type"] == "checkpoint");
        var retarget = CombatReplaySession.Open(Shared.Data, Guns());
        retarget.Step("first", 0, 2);
        retarget.Apply("target", 1, "red", [new("a", "activate", "high:0", "c")]);
        retarget.Apply("reject", 2, "blue", [new("a", "activate", "high:0", "b")]);
        retarget.Step("second", 3, 3);
        Assert.Contains(retarget.Frames(3, 3).Frames[0].Events, e => e.Kind == "commandRejected");
        retarget.Export(b.Path);
        Assert.True(ReplayVerifier.Verify(Shared.Data, b.Path).Valid);
        Assert.False(b.Read()[^1]["completed"]!.GetValue<bool>());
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

    [Theory]
    [InlineData("engineVersion")]
    [InlineData("dataBuild")]
    [InlineData("ruleSetId")]
    [InlineData("parameters")]
    [InlineData("coverage")]
    [InlineData("rehash")]
    [InlineData("inputId")]
    public void Incompatible_packages_fail_before_world_admission(string field)
    {
        using var file = Export(Guns());
        var lines = file.Read(); var header = lines[0];
        switch (field)
        {
            case "engineVersion": header["manifest"]![field] = "other"; break;
            case "dataBuild": header["manifest"]![field] = -1; break;
            case "ruleSetId": header["manifest"]![field] = "sha256:bad"; break;
            case "inputId": header["input"]!["ruleSetId"] = "sha256:bad"; break;
            case "coverage": header["ruleSet"]!["staticCoverage"]![0]!["reason"] = "changed"; break;
            default:
                header["ruleSet"]!["parameters"]!["tickUs"] = 2;
                if (field == "rehash") header["manifest"]!["ruleSetId"] = ReplayJson.Hash(header["ruleSet"]);
                break;
        }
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
    }

    internal static ScenarioInput Guns()
    {
        var fit = CombatReplaySessionTests.Fit("[Rifter, gun]\n\n\n200mm AutoCannon II, EMP S\n", true);
        var target = CombatReplaySessionTests.Fit("[Rifter, target]\n");
        return new(17, 10, [new("red", "Red", "#c44"), new("blue", "Blue", "#44c")],
            [new("a", "red", "A", fit, Vec3.Zero, Vec3.Zero),
             new("b", "blue", "B", target, new(1000, 0, 0), Vec3.Zero),
             new("c", "blue", "C", target, new(1100, 0, 0), Vec3.Zero)],
            [new(1, "red", new("a", "activate", "high:0", "b"))]);
    }

    [Fact]
    public void Downgraded_and_budget_exhausted_replays_keep_their_admission_and_partial_footer()
    {
        var input = CombatReplaySessionTests.Webs();
        var ship = input.Ships[0] with
            { Fit = CombatReplaySessionTests.Fit("[Scorpion, burst]\n\nBurst Jammer II\n", true) };
        input = input with { Ships = [ship, input.Ships[2]], AllowOfflineUnsupported = true };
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
    private static ReplayTestFile Export(ScenarioInput input)
    {
        var session = CombatReplaySession.Open(Shared.Data, input);
        session.Step("all", 0, 5);
        var file = new ReplayTestFile(); session.Export(file.Path); return file;
    }
}
