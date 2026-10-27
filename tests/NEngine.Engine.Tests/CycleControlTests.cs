using NEngine.Host.CombatReplay;
using System.Text.Json;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection(typeof(ScriptTimingCollection))]
public sealed class CycleControlTests
{
    [Fact]
    public void Paid_armor_delivery_after_stop_matches_unchanged_reference_not_its_immediate_active_flag()
    {
        var root = ScenarioStdioClient.Root;
        using var evidence = JsonDocument.Parse(File.ReadAllText(Path.Combine(root,
            "cases/ref/legacy/combat-raw/combat-cycle-end.json")));
        var config = evidence.RootElement.GetProperty("config");
        using var source = JsonDocument.Parse(File.ReadAllText(Path.Combine(root,
            "cases/combat/commands/combat-cycle-end.json")));
        Assert.True(JsonElement.DeepEquals(config, source.RootElement));
        var pilot = config.GetProperty("pilots")[0];
        var input = new ScenarioInput(17, 10, [new("alpha", "Alpha", "#fff")],
            [new("alpha", "alpha", "Alpha", CombatReplaySessionTests.Fit(pilot.GetProperty("eft").GetString()!))],
            [new(1, "alpha", new("alpha", "deactivate", "low:0", TimeUs: 1000000))],
            Setup: "setup.setModuleState('alpha','low:0','active');setup.setFractions('alpha',{armor:0.5});");
        var session = CombatReplaySession.Open(Shared.Data, input);
        session.Step("all", 0, 10, 30000);
        foreach (var observation in evidence.RootElement.GetProperty("capture").GetProperty("observations")
            .EnumerateArray())
        {
            var tick = (int)(observation.GetProperty("timeUs").GetInt64() / 1000000);
            var expected = observation.GetProperty("ships")[0];
            var actual = Assert.Single(session.Frames(tick, tick).Frames.Single().Entities);
            Assert.Equal(expected.GetProperty("armor").GetDouble(), actual.Hp![1]);
        }
        var deactivating = session.Frames(1, 1).Frames.Single().Entities[0].Modules[0];
        Assert.True(deactivating.Cycling);
        Assert.True(deactivating.Deactivating);
        Assert.False(evidence.RootElement.GetProperty("capture").GetProperty("observations")[1]
            .GetProperty("ships")[0].GetProperty("modules")[0].GetProperty("active").GetBoolean());
    }

    public static IEnumerable<object[]> Families()
    {
        var fits = new (string Hull, string Low, string Mid, string High, string Slot)[]
        {
            ("Rifter", "", "", "125mm Gatling AutoCannon II, EMP S", "high:0"),
            ("Kestrel", "", "", "Light Missile Launcher I, Scourge Light Missile", "high:0"),
            ("Rifter", "Small Armor Repairer II", "", "", "low:0"),
            ("Rifter", "", "Small Shield Booster II", "", "med:0"),
            ("Rifter", "", "", "Small Remote Armor Repairer II", "high:0"),
            ("Rifter", "", "", "Small Remote Shield Booster II", "high:0"),
            ("Arbitrator", "", "", "Small Energy Neutralizer II", "high:0"),
            ("Arbitrator", "", "", "Small Energy Nosferatu II", "high:0"),
            ("Rifter", "", "Small Capacitor Booster II, Cap Booster 100", "", "med:0"),
            ("Griffin", "", "Ladar ECM II", "", "med:0"),
            ("Rifter", "", "Remote Sensor Dampener II", "", "med:0"),
            ("Rifter", "", "Tracking Disruptor II", "", "med:0"),
            ("Rifter", "", "Warp Disruptor II", "", "med:0"),
            ("Rifter", "", "Stasis Webifier II", "", "med:0"),
            ("Rifter", "", "Target Painter II", "", "med:0"),
            ("Rifter", "", "", "Small Remote Capacitor Transmitter II", "high:0"),
        };
        foreach (var (hull, low, mid, high, slot) in fits)
            foreach (var repeat in new[] { false, true })
                yield return ["[" + hull + ", cycles]\n" + low + "\n\n" + mid + "\n\n" + high + "\n",
                    slot, repeat];
    }

    [Theory, MemberData(nameof(Families))]
    public async Task Every_admitted_family_finishes_its_paid_cycle(string eft, string slot, bool repeat)
    {
        var targeted = !eft.Contains("Armor Repairer II\n\n") && !eft.Contains("Small Shield Booster")
            && !eft.Contains("Capacitor Booster");
        var input = Input(eft, slot, targeted) with { Scripts = Script("module.exports.loop=()=>{};") };
        // Private functional headroom for both command paths; no warm-up tick or production timing change.
        var rules = new CombatRuleSet(Shared.Data) { ScriptSpeed = 0.01 };
        var session = CombatReplaySession.Open(Shared.Data, input, rules);
        var initial = Module(session.InitialFrame);
        Assert.True(initial.Cycling);
        Assert.True(initial.DesiredActive && (!eft.Contains("Capacitor Booster") || initial.OverloadApplied == true));
        var end = initial.CycleStartUs!.Value + initial.CycleUs!.Value;
        session.Apply("stop", 0, "red", [new("a", repeat ? "setAutoRepeat" : "deactivate", slot,
            TimeUs: 1, Enabled: repeat ? false : null)]);
        var pending = Module(Assert.Single(session.Step("request", 1).Frames));
        Assert.True(pending.Cycling && (!eft.Contains("Capacitor Booster")
            || session.Frames(1, 1).Frames.Single().Entities.Single(e => e.Id == "a").Heat.Mid > 0));
        Assert.True(pending.Deactivating);
        Assert.Equal(initial.TargetId, pending.TargetId);
        Assert.Equal(repeat, pending.DesiredActive);
        Assert.Equal(!repeat, pending.AutoRepeat);
        session.Step("finish", 2, (int)((end + 999999) / 1000000) + 1, 30000);
        var frames = session.Frames(0, session.Tick).Frames;
        Assert.False(Module(frames.Last()).Cycling);
        Assert.False(Module(frames.Last()).DesiredActive);
        Assert.Single(frames.SelectMany(f => f.Events), e => e.Kind == "activated" && e.SourceId == "a");
        Assert.Contains(frames.SelectMany(f => f.Events), e => e.Kind == "deactivated" && e.TimeUs == end);
        if (eft.Contains("Small Armor Repairer"))
            Assert.Contains(frames.SelectMany(f => f.Events), e => e.Kind == "repair" && e.TimeUs == end);
        var address = char.ToUpperInvariant(slot[0]) + "1";
        var action = repeat ? $"s.setAutoRepeat('{address}',false)" : $"s.deactivate('{address}')";
        var scripted = CombatReplaySession.Open(Shared.Data, input with { Scripts =
            Script("module.exports.loop=()=>{const s=Game.ships.A;" + action + ";};") }, rules);
        scripted.Step("same", 0, session.Tick, 30000);
        foreach (var replay in new[] { session, scripted })
            foreach (var record in replay.Frames(1, replay.Tick).Records)
                foreach (var script in record!.Scripts)
                    Assert.True(JsonSerializer.SerializeToElement(script).GetProperty("fault").ValueKind
                        == JsonValueKind.Null, $"{eft}/{slot}/repeat:{repeat}; "
                            + $"path={(replay == session ? "direct" : "scripted")}; "
                            + JsonSerializer.Serialize(record));
        Assert.Equal(frames.Select(f => f.Hash), scripted.Frames(0, scripted.Tick).Frames.Select(f => f.Hash));
        Assert.Single(scripted.Frames(1, scripted.Tick).Records.SelectMany(r => r!.Commands));
        Assert.Equal(session.Frames(1, 1).Records[0]!.Commands[0].Command with { TimeUs = null },
            scripted.Frames(1, 1).Records[0]!.Commands[0].Command);
        using var scriptFile = new ReplayTestFile(); scripted.Export(scriptFile.Path); scriptFile.Verify();
        using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
        await session.CloseAsync(); await scripted.CloseAsync();
    }

    public static IEnumerable<object[]> Boundaries()
    {
        foreach (var family in Families())
            foreach (var offset in new[] { -1, 0, 1 }) yield return [family[0], family[1], family[2], offset];
    }

    [Theory, MemberData(nameof(Families))]
    public void Docking_removes_paid_cycles_effects_and_deliveries_without_undock_resurrection(
        string eft, string slot, bool stop)
    {
        var targeted = !eft.Contains("Armor Repairer II\n\n") && !eft.Contains("Small Shield Booster")
            && !eft.Contains("Capacitor Booster");
        foreach (var dockingShip in targeted ? new[] { "a", "c" } : new[] { "a" })
        {
            var input = Input(eft, slot, targeted);
            var source = input.Ships[0];
            if (!source.Fit.Modules.Any(m => m.ChargeTypeId is not null))
                source = source with { Fit = source.Fit with { Modules = [.. source.Fit.Modules,
                    new(NEngine.Dogma.Fit.Rack.High, 1, source.Fit.HullTypeId == 584 ? 499 : 2889,
                        NEngine.Dogma.Fit.ModuleState.Online, source.Fit.HullTypeId == 584 ? 210 : 185)] } };
            var session = CombatReplaySession.Open(Shared.Data, input with { Ships = [source, input.Ships[1]],
                Stations = [new("station", 5000000)], Commands = [
                    .. stop ? new ScenarioCommand[] { new(1, "red", new("a", "deactivate", slot, TimeUs: 1)) } : [],
                    new(1, "red", new(dockingShip, "dock", Target: "station", TimeUs: 2)),
                    new(12, "red", new(dockingShip, "undock"))] });
            Assert.True(session.InitialFrame.Entities.Single(e => e.Id == "a")
                .Modules.Single(m => m.Path == slot).Cycling);
            var frames = session.Step("all", 0, 45, 30000).Frames;
            foreach (var frame in frames)
            {
                var module = frame.Entities.Single(e => e.Id == "a").Modules.Single(m => m.Path == slot);
                Assert.Equal("online", module.State); Assert.False(module.DesiredActive);
                Assert.False(module.Cycling); Assert.False(module.Deactivating); Assert.Null(module.CycleStartUs);
                Assert.Empty(frame.ActiveEffects);
                Assert.Empty(frame.Entities.Single(e => e.Id == "c").Cur);
            }
            Assert.Equal("docked", frames[0].Entities.Single(e => e.Id == dockingShip).State);
            Assert.Equal("alive", frames.Last().Entities.Single(e => e.Id == dockingShip).State);
            var events = frames.SelectMany(f => f.Events).ToArray();
            Assert.Contains(events, e => e.Kind == "deactivated" && e.TimeUs == 2 && e.Module == slot);
            Assert.DoesNotContain(events, e => e.SourceId == "a" && e.Module == slot
                && e.TimeUs > 2 && e.Kind is "activated" or "repair" or "effectStarted");
            Assert.Equal(session.InitialFrame.Entities.Single(e => e.Id == "a").Hp![1],
                frames.Last().Entities.Single(e => e.Id == "a").Hp![1]);
            using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
        }
    }

    [Theory, MemberData(nameof(Boundaries))]
    public void Stop_respects_the_exact_paid_cycle_boundary(string eft, string slot, bool repeat, int offset)
    {
        var targeted = !eft.Contains("Armor Repairer II\n\n") && !eft.Contains("Small Shield Booster")
            && !eft.Contains("Capacitor Booster");
        var input = Input(eft, slot, targeted);
        var initial = CombatReplaySession.Open(Shared.Data, input).InitialFrame;
        var end = Module(initial).CycleUs!.Value;
        var time = end + offset;
        var session = CombatReplaySession.Open(Shared.Data, input with
        { Commands = [new((int)((time - 1) / 1000000) + 1, "red",
            new("a", repeat ? "setAutoRepeat" : "deactivate", slot,
                TimeUs: time, Enabled: repeat ? false : null))] });
        var cycles = offset > 0 ? 2 : 1;
        session.Step("all", 0, (int)((cycles * end + 999999) / 1000000) + 1, 30000);
        var events = session.Frames(0, session.Tick).Frames.SelectMany(f => f.Events).ToArray();
        Assert.Equal(cycles, events.Count(e => e.Kind == "activated" && e.SourceId == "a"));
        Assert.Contains(events, e => e.Kind == "deactivated" && e.TimeUs == cycles * end);
    }

    [Fact]
    public void Activation_does_not_reset_repeat_and_reactivation_runs_one_more_cycle()
    {
        var input = Input("[Rifter, one shot]\n\n\n125mm Gatling AutoCannon II, EMP S\n", "high:0", true);
        var session = CombatReplaySession.Open(Shared.Data, input);
        session.Apply("repeat", 0, "red", [new("a", "setAutoRepeat", "high:0", Enabled: false),
            new("a", "activate", "high:0", "c")]);
        session.Step("finish", 1, 5, 30000);
        Assert.False(Module(session.Frames(5, 5).Frames.Single()).AutoRepeat);
        session.Apply("again", 2, "red", [new("a", "activate", "high:0", "c")]);
        session.Step("finish2", 3, 5, 30000);
        Assert.Equal(2, session.Frames(0, 10).Frames.SelectMany(f => f.Events)
            .Count(e => e.Kind == "activated" && e.SourceId == "a"));
        Assert.False(Module(session.Frames(10, 10).Frames.Single()).AutoRepeat);
        using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
    }

    internal static Dictionary<string, IReadOnlyDictionary<string, string>> Script(string source) =>
        new() { ["red"] = new Dictionary<string, string> { ["main.js"] = source } };
    private static ReplayModule Module(ReplayFrame frame) => frame.Entities.Single(e => e.Id == "a").Modules[0];

    [Theory, InlineData(false), InlineData(true)]
    public void Resuming_before_the_boundary_cancels_a_pending_stop(bool repeat)
    {
        var session = CombatReplaySession.Open(Shared.Data,
            Input("[Rifter, resume]\n\n\n125mm Gatling AutoCannon II, EMP S\n", "high:0", true));
        session.Apply("control", 0, "red", repeat
            ? [new("a", "setAutoRepeat", "high:0", TimeUs: 1, Enabled: false),
               new("a", "setAutoRepeat", "high:0", TimeUs: 2, Enabled: true)]
            : [new("a", "deactivate", "high:0", TimeUs: 1),
               new("a", "activate", "high:0", "c", TimeUs: 2)]);
        var result = session.Step("run", 1, 5, 30000);
        Assert.True(Module(result.Frames.Last()).DesiredActive);
        Assert.True(Module(result.Frames.Last()).AutoRepeat);
        Assert.True(result.Frames.SelectMany(f => f.Events).Count(e => e.Kind == "activated") > 1);
        using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
    }

    [Fact]
    public void Rejected_timed_activation_does_not_cancel_a_pending_stop()
    {
        var session = CombatReplaySession.Open(Shared.Data,
            Input("[Rifter, rejected]\n\n\n125mm Gatling AutoCannon II, EMP S\n", "high:0", true));
        session.Apply("control", 0, "red", [new("a", "deactivate", "high:0", TimeUs: 1),
            new("a", "unlock", Target: "c", TimeUs: 2), new("a", "activate", "high:0", "c", TimeUs: 3)]);
        var result = session.Step("run", 1, 5, 30000);
        Assert.Contains(result.Frames.SelectMany(f => f.Events), e => e.Kind == "commandRejected"
            && Equals(e.Details["reason"], "TARGET_NOT_LOCKED"));
        Assert.False(Module(result.Frames.Last()).DesiredActive);
        Assert.False(Module(result.Frames.Last()).Cycling);
        Assert.Single(session.Frames(0, session.Tick).Frames.SelectMany(f => f.Events), e => e.Kind == "activated");
    }

    [Theory, InlineData(false, true), InlineData(true, true), InlineData(true, false)]
    public void Slot_script_deduplicates_desired_intent_not_the_paid_cycle_flag(bool pendingStop, bool omit)
    {
        var input = Input("[Kestrel, script]\n\n\nLight Missile Launcher I, Scourge Light Missile\n", "high:0", true);
        var session = CombatReplaySession.Open(Shared.Data, input with { Scripts = Script(
                "module.exports.loop=()=>{const s=Game.ships.A;"
                + $"if(Game.time===0&&{(pendingStop ? "true" : "false")})s.deactivate('H1');"
                + $"else if(Game.time<3)s.activate('H1'{(omit ? "" : ",'c'")});else s.deactivate('H1');}};") });
        var result = session.Step("run", 0, 5, 30000);
        var actions = result.Records.SelectMany(r => r.Commands).Select(c => c.Command.Action);
        Assert.Equal(pendingStop ? "deactivate,activate,deactivate" : "deactivate", string.Join(',', actions));
        Assert.Equal(Module(session.InitialFrame).CycleStartUs, Module(result.Frames[1]).CycleStartUs);
        Assert.False(Module(result.Frames.Last()).DesiredActive);
        using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
    }

    private static ScenarioInput Input(string eft, string slot, bool targeted) => new(17, 60,
        [new("red", "Red", "#f00"), new("blue", "Blue", "#00f")],
        [new("a", "red", "A", CombatReplaySessionTests.Fit(eft, true)),
         new("c", "red", "C", CombatReplaySessionTests.Fit(
             "[Rifter, recipient]\n\n\n125mm Gatling AutoCannon II, EMP S\n"))],
        Setup: "setup.place('c',[1000,0,0],[0,0,0]);setup.lock('a','c');"
            + "setup.setFractions('a',{armor:0.5,shield:0.5,capacitor:0.5});"
            + $"setup.setModuleState('a','{slot}','{(eft.Contains("Capacitor Booster") ? "overload" : "active")}');"
            + (targeted ? $"setup.setModuleTarget('a','{slot}','c');" : ""));
}
