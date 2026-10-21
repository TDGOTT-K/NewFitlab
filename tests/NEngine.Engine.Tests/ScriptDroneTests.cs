using System.Text.Json.Nodes;
using NEngine.Host;
using NEngine.Host.CombatReplay;
using Xunit;
namespace NEngine.Engine.Tests;
public sealed partial class ScenarioScriptTests
{
    [Theory, InlineData("orders", new[] { 0, 0, 0, 0, 0, 0 })]
    [InlineData("rejections", new[] { -4, 0, 0, -102, -9, -7, 0, -102, -9, -7, 0, -4 })]
    [InlineData("count", new[] { 0, -8, 0, 0, -8, 0 })]
    [InlineData("bandwidth", new[] { 0, -8, 0, 0, -8, 0 })]
    [InlineData("target-loss", new[] { 0, 0, -7, 0 })]
    public async Task Script_drone_orders_match_public_commands_and_replay_without_a_new_oracle(string suffix,
        int[] codes)
    {
        var c = CombatCase.Read(Path.Combine(ScenarioStdioClient.Root,
            "cases/combat/combat-drone-runtime-" + suffix + ".json"));
        var captured = RuntimeDroneTests.PublicInput(c);
        // Observe one idle decision before runtime orders; keep real quotas and assert every tick's result.
        var input = captured with { DurationSeconds = captured.DurationSeconds + 1,
            Commands = captured.Commands!.Select(c => c with { Tick = c.Tick + 1 }).ToArray() };
        var calls = input.Commands!.Select(command =>
            $"if(Game.time==={command.Tick - 1}){{const g=s.droneGroups['{command.Command.Module}'];"
            + "Memory.codes.push(" + DroneCall(command.Command) + ");" + DroneCall(command.Command) + ";}");
        var source = "module.exports.loop=()=>{const s=Game.ships.alpha;Memory.codes||=[];"
            + "Memory.groups||={};if([0,9,31,41].includes(Game.time))Memory.groups[Game.time]=s.droneGroups;"
            + "Memory.last=s.droneGroups;" + string.Concat(calls) + "};";
        var scripts = new Dictionary<string, IReadOnlyDictionary<string, string>> { ["alpha"] = Bundle(source) };
        var session = CombatReplaySession.Open(Shared.Data, input with { Commands = null, Scripts = scripts });
        var accepted = input.Commands!.Where((_, i) => codes[i] == 0)
            .Where(command => suffix != "rejections" || command.Tick != 4)
            .Select(command => command with { Command = command.Command with { TimeUs = null } }).ToArray();
        var manual = CombatReplaySession.Open(Shared.Data, input with { Commands = accepted,
            Scripts = new Dictionary<string, IReadOnlyDictionary<string, string>>
                { ["alpha"] = Bundle("module.exports.loop=()=>{};") } });
        try
        {
            for (var tick = 1; tick <= input.DurationSeconds; tick++)
            {
                var actual = session.Step("tick" + tick, session.Revision);
                var expected = manual.Step("tick" + tick, manual.Revision);
                Assert.All(actual.Records, r => Assert.True(Node(r)["scripts"]![0]!["fault"] is null,
                    Node(r)["scripts"]!.ToJsonString()));
                Assert.True(JsonNode.DeepEquals(Node(expected.Frames), Node(actual.Frames)),
                    $"{suffix} tick{tick}: {Node(actual.Records)}");
            }
            var memory = JsonNode.Parse(Node(session.Observe("alpha"))["memory"]!.GetValue<string>())!;
            Assert.Equal(codes, memory["codes"]!.AsArray().Select(n => n!.GetValue<int>()));
            var records = session.Frames(1, session.Tick).Records.SelectMany(r => r!.Commands).ToArray();
            Assert.Equal(accepted.Select(command => command.Command), records.Select(r => r.Command));
            Assert.All(records, r => Assert.Equal("script", r.Source));
            var groups = memory["groups"]!;
            Assert.Equal(groups["0"]!["drone:0"]!["members"]!.AsArray()
                .Select(m => m!["id"]!.GetValue<string>()),
                memory["last"]!["drone:0"]!["members"]!.AsArray()
                    .Select(m => m!["id"]!.GetValue<string>()));
            if (suffix == "orders")
            {
                Assert.Equal("inBay", groups["31"]!["drone:0"]!["status"]!.GetValue<string>());
                Assert.Equal("launch", groups["41"]!["drone:0"]!["order"]!.GetValue<string>());
                Assert.Null(groups["41"]!["drone:0"]!["target"]);
            }
            if (suffix == "target-loss")
            { Assert.Equal("deployed", groups["9"]!["drone:0"]!["status"]!.GetValue<string>());
              Assert.Null(groups["9"]!["drone:0"]!["order"]); }
            using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
        }
        finally { await session.CloseAsync(); await manual.CloseAsync(); }
    }
    private static string DroneCall(ReplayCommand command) => command.Action switch
    {
        "droneLaunch" => "g.launch()", "droneReturnToBay" => "g.returnToBay()",
        _ => $"g.engage('{command.Target}')",
    };
    [Fact]
    public async Task Drone_group_live_api_is_frozen_and_redacts_targets_leaving_the_grid()
    {
        var input = Input() with { Scripts = null, Grids = TwoGrids(),
            Ships = [Input().Ships[0] with { Fit = CombatReplaySessionTests.Fit(
                "[Tristan, privacy]\nMining Drone I x1\nHobgoblin II x2\n") }, Input().Ships[1]],
            Setup = "setup.place('b',[5000,0,0],[300,0,0]);setup.lock('a','b');"
                + "setup.setDroneState('a','drone:1',2);setup.setDroneTarget('a','drone:1','b');" };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            Assert.Equal("b", Ship(Snapshot(session), "a")["droneGroups"]!["drone:1"]!["target"]!.GetValue<string>());
            session.Step("hide", 0, 7); var snapshot = Snapshot(session);
            var group = Ship(snapshot, "a")["droneGroups"]!.AsObject().Single();
            Assert.Equal("drone:1", group.Key); Assert.Null(group.Value!["target"]);
            Assert.Equal("notObserved", group.Value["availability"]!["target"]!.GetValue<string>());
            Assert.All(group.Value["members"]!.AsArray(), m => { Assert.Null(m!["target"]);
                Assert.Equal("notObserved", m["availability"]!["target"]!.GetValue<string>()); });
            Assert.Empty(new ScriptApiContract(Reference("nengine.d.ts"))
                .Compare(ScriptApiProbe.Capture(snapshot.ToJsonString())));
            Assert.True(RunSnapshot(snapshot, "const gs=Game.ships.Alpha.droneGroups,g=gs['drone:1'];"
                + "Memory.frozen=[gs,g,g.members,g.members[0],g.availability].every(Object.isFrozen);")
                ["frozen"]!.GetValue<bool>());
        }
        finally { await session.CloseAsync(); }
    }
    [Fact]
    public async Task Drone_group_arbitration_visibility_and_late_member_results_are_owner_filtered()
    {
        const string source = """
            module.exports.loop=()=>{
              const s=Game.ships.A,g=s.droneGroups['drone:0'];
              Memory.codes||=[];Memory.events=(Memory.events||[]).concat(Game.events);
              if(Game.time===0){Memory.codes.push(g.launch(),g.engage('b'),g.returnAndOrbit());
                s.droneGroups['drone:1'].launch();}
              if(Game.time===1){Memory.codes.push(g.engage('b'),g.returnToBay(),g.engage('c'),g.engage('hidden'));
                s.unlockTarget('c');}
              if(Game.time===2){Memory.codes.push(g.engage('b'),g.returnToBay(),g.launch());}
              if(Game.time===3)Memory.codes.push(g.returnToBay());
            };
            """;
        var input = new ScenarioInput(17, 5, [new("red", "Red", "#fff"), new("blue", "Blue", "#000")],
            [new("a", "red", "A", CombatReplaySessionTests.Fit(
                "[Tristan, scripted]\nHobgoblin II x4\nWarrior II x2\n")),
             new("b", "blue", "B", CombatReplaySessionTests.Fit("[Rifter, target]\n")),
             new("c", "blue", "C", CombatReplaySessionTests.Fit("[Rifter, target]\n"))],
            Scripts: new Dictionary<string, IReadOnlyDictionary<string, string>> { ["red"] = Bundle(source) },
            Setup: "setup.place('b',[6000,0,0],[0,0,0]);setup.place('c',[6500,0,0],[0,0,0]);"
                + "setup.lock('a','b');setup.lock('a','c');");
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            session.Step("all", 0, 5, 30000);
            var memory = JsonNode.Parse(Node(session.Observe("red"))["memory"]!.GetValue<string>())!;
            Assert.Equal(new[] { 0, -4, -100, 0, 0, 0, -7, 0, 0, 0, 0 },
                memory["codes"]!.AsArray().Select(n => n!.GetValue<int>()));
            var records = session.Frames(1, 5).Records.SelectMany(r => r!.Commands).ToArray();
            Assert.Equal(new[] { "droneLaunch", "droneLaunch", "droneEngage", "unlock", "droneReturnToBay" },
                records.Select(r => r.Command.Action));
            var outcomes = memory["events"]!.AsArray().Where(e => e!["memberId"] is not null).ToArray();
            Assert.Contains(outcomes, e => e!["code"]!.GetValue<int>() == -8
                && e["reason"]!.GetValue<string>() == "DRONE_ACTIVE_LIMIT");
            Assert.Contains(outcomes, e => e!["code"]!.GetValue<int>() == -102
                && e["reason"]!.GetValue<string>() == "DRONE_OWNER_LOCK_REQUIRED");
            Assert.All(outcomes, e => { Assert.Equal("a", e!["sourceId"]!.GetValue<string>());
                Assert.Null(e["seq"]); Assert.Null(e["commandSeq"]); Assert.Null(e["details"]); });
            var enemy = Ship(Node(session.Observe("blue"))["observation"]!, "a");
            Assert.Null(enemy["droneGroups"]);
            Assert.Equal("notObserved", enemy["availability"]!["droneGroups"]!.GetValue<string>());
            Assert.DoesNotContain(Node(session.Observe("blue"))["observation"]!["events"]!.AsArray(),
                e => e!["memberId"] is not null);
            using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
        }
        finally { await session.CloseAsync(); }
    }
}
