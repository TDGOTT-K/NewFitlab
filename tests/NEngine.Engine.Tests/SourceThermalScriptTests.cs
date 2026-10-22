using NEngine.Host.CombatReplay;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed partial class ScenarioScriptTests
{
    [Theory, MemberData(nameof(CycleControlTests.Families), MemberType = typeof(CycleControlTests))]
    public async Task Supported_offline_sources_have_state_errors_and_owner_only_availability(
        string eft, string path, bool enabled)
    {
        var slot = char.ToUpperInvariant(path[0]) + "1";
        var input = ThermalCombatTests.Input();
        input = input with { Ships = input.Ships.Select(s => s.Id == "owner"
                ? s with { Fit = CombatReplaySessionTests.Fit(eft) } : s).ToArray(),
            Setup = input.Setup + $"setup.setModuleState('owner','{path}','offline');" };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            var snapshot = Snapshot(session);
            var own = Ship(snapshot, "owner"); var enemy = Ship(snapshot, "target");
            var observed = own["modules"]![slot]!;
            Assert.True(observed["canOverload"]!.GetValue<bool>());
            Assert.Null(observed["heat"]); Assert.Null(enemy["modules"]); Assert.Null(enemy["heat"]);
            var memory = RunSnapshot(snapshot, "const s=Game.ships.Owner;Memory.codes=["
                + $"s.setOverload('{slot}',{(enabled ? "true" : "false")}),s.activate('{slot}')];");
            Assert.Equal(new[] { -103, -103 },
                memory["codes"]!.AsArray().Select(c => c!.GetValue<int>()));
        }
        finally { await session.CloseAsync(); }
        if (!enabled || !eft.Contains("Capacitor Booster", StringComparison.Ordinal)) return;
        var live = CombatReplaySession.Open(Shared.Data, input with { Setup = null, Commands = [
            new(1, "red", new("owner", "setOverload", path, Enabled: true)),
            new(2, "red", new("owner", "setOverload", path, Enabled: false))] });
        try
        {
            var frames = live.Step("toggle", 0, 2, 30000).Frames;
            var modules = frames.Select(f => f.Entities.Single(e => e.Id == "owner").Modules[0]).ToArray();
            Assert.True(modules[0].Overload); Assert.True(modules[0].OverloadApplied);
            Assert.False(modules[1].Overload); Assert.False(modules[1].OverloadApplied);
            using var replay = new ReplayTestFile(); live.Export(replay.Path); replay.Verify();
        }
        finally { await live.CloseAsync(); }
    }

    [Fact]
    public async Task Capacity_rack_supports_overload_commands_initial_state_and_public_replay()
    {
        const string eft = "[Rifter, bounded]\nSmall Armor Repairer II\n200mm Steel Plates II\n";
        var input = ThermalCombatTests.Input();
        input = input with { Ships = input.Ships.Select(s => s.Id == "owner"
            ? s with { Fit = CombatReplaySessionTests.Fit(eft) } : s).ToArray(),
            Scripts = new Dictionary<string, IReadOnlyDictionary<string, string>> { ["red"] = Bundle(
                "module.exports.loop=()=>{Memory.code=Game.ships.Owner.setOverload('L1',true);};") } };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            session.Step("script", 0, 1, 30000);
            var memory = System.Text.Json.Nodes.JsonNode.Parse(
                Node(session.Observe("red"))["memory"]!.GetValue<string>())!;
            Assert.Equal(0, memory["code"]!.GetValue<int>());
        }
        finally { await session.CloseAsync(); }
        var initial = CombatReplaySession.Open(Shared.Data, input with
            { Setup = input.Setup + "setup.setModuleState('owner','low:0','overload');" });
        try
        {
            Assert.True(initial.InitialFrame.Entities.Single(e => e.Id == "owner").Modules[0].Overload);
            initial.Step("capacity", 0, 2, 30000);
            using var replay = new ReplayTestFile(); initial.Export(replay.Path); replay.Verify();
        }
        finally { await initial.CloseAsync(); }
    }
}
