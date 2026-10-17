using System.Text.Json.Nodes;
using NEngine.Host.CombatReplay;
using NEngine.Scripting;
using Xunit;
namespace NEngine.Engine.Tests;
public sealed partial class ScenarioScriptTests
{
    [Fact]
    public void Independent_run_repeat_slots_keep_only_the_last_successful_call()
    {
        var data = JsonNode.Parse(File.ReadAllText(Path.Combine(ScenarioStdioClient.Root,
            "tests/fixtures/script-cycle-arbitration.json")))!;
        foreach (var row in data["samples"]!.AsArray())
        {
            var source = "module.exports.loop=()=>{const s=Game.ships.A;" + row!["source"]!.GetValue<string>() + "};";
            using var script = new ScenarioScript(System.Text.Encoding.UTF8.GetString(ReplayJson.Bytes(Bundle(source))),
                17, 0.01);
            var snapshot = data["snapshot"]!.DeepClone();
            if (row["desiredActive"] is not null)
                snapshot["ships"]![0]!["modules"]!["H2"]!["desiredActive"] = row["desiredActive"]!.DeepClone();
            var output = JsonNode.Parse(script.Tick(snapshot.ToJsonString()).Serialized!)!;
            Assert.Null(output["fault"]); Assert.True(JsonNode.DeepEquals(row["commands"], output["commands"]));
            var memory = JsonNode.Parse(output["memory"]!.GetValue<string>())!;
            Assert.True(JsonNode.DeepEquals(row["returns"], memory["r"]));
            if (row["old"] is not null) Assert.True(memory["old"]!.GetValue<bool>());
        }
    }

    [Fact]
    public async Task Cli_script_cycle_commands_match_manual_commands_and_exported_replay()
    {
        const string source = "module.exports.loop=()=>{const s=Game.ships.Alpha;"
            + "if(Game.time===0)s.activate('H1','b');if(Game.time===1)s.deactivate('H1');"
            + "if(Game.time===2){s.setAutoRepeat('H1',false);s.activate('H1','b');}};";
        var input = Input(source, 8) with { Setup = Input().Setup + "setup.lock('a','b');" };
        var manual = CombatReplaySession.Open(Shared.Data, input with { Scripts =
            input.Scripts!.ToDictionary(p => p.Key, p => Bundle("module.exports.loop=()=>{};")),
            Commands =
            [new(1,"red",new("a","activate","high:0","b")),new(2,"red",new("a","deactivate","high:0")),
             new(3,"red",new("a","setAutoRepeat","high:0",Enabled:false)),
             new(3,"red",new("a","activate","high:0","b"))] });
        try
        {
            await using var client = new ScenarioStdioClient();
            var id = Result(await client.Query("scenario.open", input))["sessionId"]!.GetValue<string>();
            var result = Result(await client.Query("scenario.step", new { sessionId=id, opId=Guid.NewGuid(),
                expectedRevision=0, ticks=8, budgetMs=30000 }));
            var expected = manual.Step("all",0,8,30000);
            Assert.Equal(expected.Frames.Select(f=>f.Hash), result["frames"]!.AsArray()
                .Select(f=>f!["hash"]!.GetValue<string>()));
            Assert.True(JsonNode.DeepEquals(Node(expected.Records.SelectMany(r=>r.Commands).Select(c=>c.Command)),
                Node(result["records"]!.AsArray().SelectMany(r=>r!["commands"]!.AsArray()).Select(c=>c!["command"]))));
            using var file = new ReplayTestFile();
            Result(await client.Query("scenario.export", new { sessionId=id,path=file.Path })); file.Verify();
            Result(await client.Query("scenario.close", new { sessionId=id }));
        }
        finally { await manual.CloseAsync(); }
    }
}
