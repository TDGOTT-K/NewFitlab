using System.Text.Json.Nodes;
using NEngine.Host.CombatReplay;
using Xunit;
namespace NEngine.Engine.Tests;
public sealed partial class ScenarioScriptTests
{
    internal static string DroneCall(ReplayCommand command) => command.Action switch {
        "droneLaunch" => "g.launch()", "droneReturnToBay" => "g.returnToBay()",
        "droneReturnAndOrbit" => "g.returnAndOrbit()",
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
            var far = Snapshot(session);
            foreach (var drone in far["ships"]!.AsArray().Where(s => (string?)s!["kind"] == "drone"))
                drone!["pos"]!["x"] = 1e9;
            Assert.Equal(-9, RunSnapshot(far, "Memory.code=Game.ships.Alpha.droneGroups['drone:1'].returnAndOrbit();")
                ["code"]!.GetValue<int>());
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
              if(Game.time===1){Memory.codes.push(g.engage('b'),g.returnAndOrbit(),g.returnToBay(),
                g.engage('c'),g.engage('hidden'));
                s.unlockTarget('c');}
              if(Game.time===2){Memory.codes.push(g.engage('b'),g.returnToBay(),g.launch());}
              if(Game.time===3)Memory.codes.push(g.returnToBay(),g.returnAndOrbit());
              if(Game.time===4)Memory.codes.push(g.engage('b'),g.returnToBay(),g.returnAndOrbit());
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
            Assert.Equal(new[] { 0, -4, -4, 0, 0, 0, 0, -7, 0, 0, 0, 0, 0, 0, 0, 0 },
                memory["codes"]!.AsArray().Select(n => n!.GetValue<int>()));
            var records = session.Frames(1, 5).Records.SelectMany(r => r!.Commands).ToArray();
            Assert.Equal(new[] { "droneLaunch", "droneLaunch", "droneEngage", "unlock", "droneReturnAndOrbit" },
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
