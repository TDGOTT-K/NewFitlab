using System.Text.Json.Nodes;
using NEngine.Host.CombatReplay;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed partial class ScenarioScriptTests
{
    [Fact]
    public async Task Overload_has_its_own_last_successful_intent_slot_and_owner_only_observation()
    {
        const string script = """
            module.exports.loop=()=>{
              const s=Game.ships.Owner,t=Game.getObjectById('target');
              if(Game.time===0){
                Memory.codes=[s.setOverload('H1',true),s.setOverload('H1',false),
                  s.setOverload('H1',true),s.setOverload('H1',1),s.setOverload('G1',true),
                  t.setOverload('bad',1)];
                Memory.unchanged=s.modules.H1.overload;
              }
              s.setOverload('H1',Game.time<3);
              s.activate('H1',t);
            };
            """;
        var input = ThermalCombatTests.Input() with { Scripts =
            new Dictionary<string, IReadOnlyDictionary<string, string>> { ["red"] = Bundle(script) } };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            session.Step("all", 0, 8, 30000);
            var observation = Node(session.Observe("red"));
            var memory = JsonNode.Parse(observation["memory"]!.GetValue<string>())!;
            Assert.Equal(new[] { 0, 0, 0, -10, -100, -1 }, memory["codes"]!.AsArray()
                .Select(c => c!.GetValue<int>()));
            Assert.False(memory["unchanged"]!.GetValue<bool>());
            var commands = session.Frames(1, 8).Records.SelectMany(r => r!.Commands).ToArray();
            Assert.Equal(3, commands.Length);
            Assert.Equal(new[] { "setOverload", "activate", "setOverload" }, commands.Select(c => c.Command.Action));
            Assert.False(commands[^1].Command.Enabled);
            var snapshot = Snapshot(session);
            var own = Ship(snapshot, "owner"); var enemy = Ship(snapshot, "target");
            Assert.NotNull(own["heat"]!["high"]); Assert.Null(own["modules"]!["H1"]!["heat"]);
            Assert.NotNull(own["modules"]!["H1"]!["damaged"]);
            Assert.Null(enemy["heat"]); Assert.Null(enemy["modules"]);
            Assert.Equal("notObserved", enemy["availability"]!["heat"]!.GetValue<string>());
            using var replay = new ReplayTestFile(); session.Export(replay.Path); replay.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Local_burned_state_error_priority_does_not_claim_a_simulated_burnout()
    {
        var session = CombatReplaySession.Open(Shared.Data, ThermalCombatTests.Input());
        try
        {
            var snapshot = Snapshot(session);
            var module = Ship(snapshot, "owner")["modules"]!["H1"]!;
            module["burnedOut"] = true;
            var memory = RunSnapshot(snapshot, "const s=Game.ships.Owner;"
                + "Memory.codes=[s.setOverload('H1',true),s.setOverload('H1',false),"
                + "s.activate('H1'),s.setOverload('H1',1)];");
            Assert.Equal(new[] { -104, -104, -104, -10 }, memory["codes"]!.AsArray()
                .Select(c => c!.GetValue<int>()));
            module["canOverload"] = false;
            memory = RunSnapshot(snapshot, "Memory.code=Game.ships.Owner.setOverload('H1',true);");
            Assert.Equal(-100, memory["code"]!.GetValue<int>());
        }
        finally { await session.CloseAsync(); }
    }
}
