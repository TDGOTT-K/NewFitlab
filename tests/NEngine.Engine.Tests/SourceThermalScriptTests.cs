using System.Text.Json.Nodes;
using NEngine.Host.CombatReplay;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed partial class ScenarioScriptTests
{
    [Theory]
    [InlineData("Rocket Launcher II, Scourge Rocket", "H1")]
    [InlineData("Small Armor Repairer II", "L1")]
    [InlineData("Small Shield Booster II", "M1")]
    [InlineData("Small Remote Armor Repairer II", "H1")]
    [InlineData("Small Remote Shield Booster II", "H1")]
    [InlineData("Small Energy Neutralizer II", "H1")]
    [InlineData("Small Energy Nosferatu II", "H1")]
    [InlineData("Small Remote Capacitor Transmitter II", "H1")]
    [InlineData("Multispectral ECM II", "M1")]
    [InlineData("Remote Sensor Dampener II", "M1")]
    [InlineData("Tracking Disruptor II", "M1")]
    [InlineData("Warp Disruptor II", "M1")]
    [InlineData("Stasis Webifier II", "M1")]
    [InlineData("Target Painter II", "M1")]
    [InlineData("Small Capacitor Booster II, Cap Booster 200", "M1", false)]
    public async Task Supported_offline_sources_have_state_errors_and_owner_only_availability(
        string module, string slot, bool supported = true)
    {
        var eft = "[Rifter, eligibility]\n" + (slot[0] == 'L' ? module + "\n\n\n"
            : slot[0] == 'M' ? "\n" + module + "\n\n" : "\n\n" + module + "\n");
        var input = ThermalCombatTests.Input();
        var path = slot[0] == 'L' ? "low:0" : slot[0] == 'M' ? "med:0" : "high:0";
        input = input with { Ships = input.Ships.Select(s => s.Id == "owner"
                ? s with { Fit = CombatReplaySessionTests.Fit(eft) } : s).ToArray(),
            Setup = input.Setup + $"setup.setModuleState('owner','{path}','offline');" };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            var snapshot = Snapshot(session);
            var own = Ship(snapshot, "owner"); var enemy = Ship(snapshot, "target");
            var observed = own["modules"]![slot]!;
            Assert.Equal(supported, observed["canOverload"]!.GetValue<bool>());
            Assert.Null(observed["heat"]); Assert.Null(enemy["modules"]); Assert.Null(enemy["heat"]);
            var memory = RunSnapshot(snapshot, "const s=Game.ships.Owner;Memory.codes=["
                + $"s.setOverload('{slot}',true),s.setOverload('{slot}',false),s.activate('{slot}')];");
            Assert.Equal(new[] { supported ? -103 : -100, supported ? -103 : -100, -103 },
                memory["codes"]!.AsArray().Select(c => c!.GetValue<int>()));
            if (!supported) Assert.Null(observed["overload"]);
            observed["burnedOut"] = true;
            memory = RunSnapshot(snapshot, $"Memory.code=Game.ships.Owner.setOverload('{slot}',true);");
            Assert.Equal(supported ? -103 : -100, memory["code"]!.GetValue<int>());
        }
        finally { await session.CloseAsync(); }
    }

    [Theory]
    [InlineData("Small Capacitor Booster II, Cap Booster 200", "med:0", "M1")]
    [InlineData("Small Armor Repairer II\n200mm Steel Plates II", "low:0", "L1")]
    public async Task Unproven_source_or_capacity_rack_remains_explicitly_unsupported(
        string modules, string path, string slot)
    {
        var eft = "[Rifter, bounded]\n" + (slot[0] == 'L' ? modules + "\n\n\n" : "\n" + modules + "\n\n");
        var input = ThermalCombatTests.Input();
        input = input with { Ships = input.Ships.Select(s => s.Id == "owner"
            ? s with { Fit = CombatReplaySessionTests.Fit(eft) } : s).ToArray() };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            var memory = RunSnapshot(Snapshot(session),
                $"Memory.code=Game.ships.Owner.setOverload('{slot}',true);");
            Assert.Equal(-100, memory["code"]!.GetValue<int>());
        }
        finally { await session.CloseAsync(); }
        Assert.Throws<ScenarioFault>(() => CombatReplaySession.Open(Shared.Data, input with
            { Setup = input.Setup + $"setup.setModuleState('owner','{path}','overload');" }));
    }
}
