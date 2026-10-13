using System.Text.Json.Nodes;
using NEngine.Host.CombatReplay;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed partial class ScenarioScriptTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Script_reload_fills_existing_charge_once_and_replays(bool missile)
    {
        const string source = """
            module.exports.loop=()=>{
              const s=Game.ships.Alpha, m=s.modules[0];
              Memory.codes=[m.reload(m.charge),m.reload(m.charge)];
              if(Game.time===0) {
                Memory.before=m.charges;
                m.memory.called=true;
                Memory.same=Game.getObjectById(m.id)===m;
              }
              Memory.charges=m.charges; Memory.reload=m.reloadState;
              if(m.reloadState) Memory.deadline=m.reloadState.endUs;
              Memory.hp=s.hp; Memory.cap=s.capacitor; Memory.attributes=s.attributes;
              Memory.frozen=[s.velocity,s.hp,s.attributes,s.lockDetails].every(Object.isFrozen);
            };
            """;
        var input = Input(source, 15);
        if (missile) input = input with { Ships = [input.Ships[0] with
            { Fit = CombatReplaySessionTests.Fit("[Kestrel, script]\n\n\nRocket Launcher II, Mjolnir Rocket\n") },
            input.Ships[1]] };
        input = input with { Setup = input.Setup + "setup.setSupplies('a',{'high:0':{loaded:1,reserve:1000}});" };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            var result = session.Step("reload", 0, 15);
            var command = Assert.Single(result.Records.SelectMany(r => r.Commands)).Command;
            Assert.Equal("reload", command.Action);
            Assert.Equal(input.Ships[0].Fit.Modules[0].ChargeTypeId, command.ChargeType);
            Assert.Single(result.Frames.SelectMany(f => f.Events), e => e.Kind == "reloadStarted");
            Assert.Single(result.Frames.SelectMany(f => f.Events), e => e.Kind == "reloadCompleted");
            var memory = JsonNode.Parse(Node(session.Observe("red"))["memory"]!.GetValue<string>())!;
            Assert.Equal("[0,0]", memory["codes"]!.ToJsonString());
            Assert.True(memory["same"]!.GetValue<bool>() && memory["frozen"]!.GetValue<bool>());
            Assert.Equal(1, memory["before"]!.GetValue<int>());
            Assert.True(memory["charges"]!.GetValue<int>() > 1);
            Assert.Equal(result.Frames.SelectMany(f => f.Events).Single(e => e.Kind == "reloadCompleted").TimeUs,
                memory["deadline"]!.GetValue<long>());
            Assert.True(memory["modules"]!["fit:a/high:0"]!["called"]!.GetValue<bool>());
            Assert.Equal(session.Manifest.Entities[0].Base["lockRange"],
                memory["attributes"]!["lockRange"]!.GetValue<double>());
            using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Script_drone_group_recall_is_persistent_observable_and_replays()
    {
        var input = Input("""
            module.exports.loop=()=>{
              const s=Game.ships.Alpha, d=s.drones[0];
              Memory.unsupported=[d.launch(),d.attack('b')];
              Memory.codes=[d.recall(),d.recall()];
              Memory.orders=(Memory.orders||[]).concat(d.order);
              d.memory.called=true;
              Memory.same=Game.getObjectById(d.id)===d;
              Memory.inBay=d.inBay; Memory.count=d.count;
              Memory.frozen=Object.isFrozen(d.members)&&d.members.every(Object.isFrozen);
            };
            """, 15);
        input = input with { Ships = [input.Ships[0] with { Fit = CombatReplaySessionTests.Fit(
            "[Vexor, script]\n\n\n\nHobgoblin II x2\n") }, input.Ships[1]],
            Setup = "setup.place('b',[5000,0,0],[0,0,0]);setup.lock('a','b');"
                + "setup.setDroneState('a','drone:0',1);setup.setDroneTarget('a','drone:0','b');" };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            var result = session.Step("recall", 0, 15);
            var command = Assert.Single(result.Records.SelectMany(r => r.Commands)).Command;
            Assert.Equal(new("a", "deactivate", "drone:0"), command);
            Assert.Single(result.Frames.SelectMany(f => f.Events), e => e.Kind == "despawned");
            var memory = JsonNode.Parse(Node(session.Observe("red"))["memory"]!.GetValue<string>())!;
            Assert.Equal("[0,0]", memory["codes"]!.ToJsonString());
            Assert.Equal("[-100,-100]", memory["unsupported"]!.ToJsonString());
            Assert.Equal("attack", memory["orders"]![0]!.GetValue<string>());
            Assert.Equal("idle", memory["orders"]!.AsArray().Last()!.GetValue<string>());
            Assert.Equal(2, memory["inBay"]!.GetValue<int>());
            Assert.True(memory["same"]!.GetValue<bool>() && memory["frozen"]!.GetValue<bool>());
            Assert.True(memory["drones"]!["fit:a/drone:0"]!["called"]!.GetValue<bool>());
            using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Unsupported_and_invalid_script_commands_do_not_enter_replay()
    {
        var input = Input("""
            module.exports.loop=()=>{
              const s=Game.ships.Alpha, m=s.modules[0], enemy=Game.getObjectById('b');
              Memory.codes=[s.orbit('b',1000),s.keepRange('b',1000),s.warp('b'),s.dock(),s.undock(),
                m.setOverload(true),m.reload(m.charge+1),m.reload('EMP S'),m.reload(NaN),
                m.reload(m.charge),enemy.modules[0].reload(m.charge),m.reload(2147483648)];
            };
            """);
        input = input with { Ships = [input.Ships[0], input.Ships[1] with { Fit = input.Ships[0].Fit }],
            Setup = input.Setup + "setup.setSupplies('a',{'high:0':{loaded:1,reserve:0}});" };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            var result = session.Step("invalid", 0, 2);
            Assert.All(result.Records, r => Assert.Empty(r.Commands));
            var memory = JsonNode.Parse(Node(session.Observe("red"))["memory"]!.GetValue<string>())!;
            Assert.Equal("[-100,-100,-100,-100,-100,-100,-100,-10,-10,-6,-1,-10]",
                memory["codes"]!.ToJsonString());
            using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Script_reads_settled_effects_and_inactive_overload_without_parsing_memory()
    {
        var input = CombatReplaySessionTests.Webs() with { Scripts = new Dictionary<string,
            IReadOnlyDictionary<string, string>> { ["red"] = Bundle("""
                module.exports.loop=()=>{
                  const s=Game.ships.A, t=Game.getObjectById('c');
                  RawMemory.set(JSON.stringify({speed:t.maxSpeed,effects:t.effects.length,
                    overload:s.modules[0].overload,active:s.modules[0].active}));
                  if(Game.time===1) s.modules[0].deactivate();
                };
                """) }, Setup = CombatReplaySessionTests.Targets("a", "b")
                    + "setup.setModuleState('a','med:0','overload');" };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try {
            session.Step("observe", 0, 3);
            var memory = JsonNode.Parse(Node(session.Observe("red"))["memory"]!.GetValue<string>())!;
            Assert.True(memory["speed"]!.GetValue<double>() < session.Manifest.Entities[2].Base["maxSpeed"]);
            Assert.Equal(1, memory["effects"]!.GetValue<int>());
            Assert.True(memory["overload"]!.GetValue<bool>()); Assert.False(memory["active"]!.GetValue<bool>());
            using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
        }
        finally { await session.CloseAsync(); }
    }
}
