using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NEngine.Dogma.Fit;
using NEngine.Host.CombatReplay;
using NEngine.Host.Fitting;
using NEngine.Rules.Eve.Combat;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class CombatReplaySetupTests
{
    private static ScenarioInput Pair(string eft = "[Rifter, bare]\n", bool active = false)
        => new(17, 30, [new("red", "Red", "#c44"), new("blue", "Blue", "#44c")],
            [new("a", "red", "A", CombatReplaySessionTests.Fit(eft, active)),
             new("c", "red", "C", CombatReplaySessionTests.Fit("[Rifter, target]\n"))]);

    [Fact]
    public void Documented_setup_json_initializes_t0_and_hashes_decoded_utf8_source()
    {
        const string source = "// 初始状态\nsetup.place('a',[100,20,30],[1,2,5]);"
            + "setup.setFractions('a',{shield:.25,armor:.5});setup.setFractions('a',{capacitor:.75});"
            + "setup.lock('a','c');";
        var json = JsonSerializer.Serialize(Pair() with { Setup = source }, FitEvalContract.Json);
        var input = JsonSerializer.Deserialize<ScenarioInput>(json, FitEvalContract.Json)!;
        var session = CombatReplaySession.Open(Shared.Data, input);
        var frame = session.InitialFrame.Entities.Single(e => e.Id == "a");
        var basis = session.Manifest.Entities.Single(e => e.Id == "a").Base;
        Assert.Equal(new double[] { 100, 20, 30 }, frame.Pos);
        Assert.Equal(new double[] { 1, 2, 5 }, frame.Vel);
        var inverseSpeed = 1 / Math.Sqrt(30);
        Assert.Equal(ReplayJson.Bytes(new[] { inverseSpeed, 2 * inverseSpeed, 5 * inverseSpeed }),
            ReplayJson.Bytes(frame.Heading));
        Assert.Equal(basis["shield"] * .25, frame.Hp![0]);
        Assert.Equal(basis["armor"] * .5, frame.Hp[1]);
        Assert.Equal(basis["hull"], frame.Hp[2]);
        Assert.Equal(basis["capacitor"] * .75, frame.Cap);
        Assert.Equal("c", Assert.Single(frame.Locks).TargetId);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(source))),
            session.Manifest.SetupSourceHash);
        Assert.False(session.OriginalInput.TryGetProperty("setup", out _));
        Assert.True(session.ReplayHeader.TryGetProperty("initialState", out _));
        Assert.Null(CombatReplaySession.Open(Shared.Data, Pair()).Manifest.SetupSourceHash);
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ScenarioInput>(
            json.Replace("\"name\":\"A\"", "\"name\":\"A\",\"position\":[0,0,0]"), FitEvalContract.Json));
    }

    [Theory, InlineData("1e-175"), InlineData("2e-162"), InlineData("5e-324"), InlineData("1e175")]
    public void Initial_heading_keeps_direction_when_velocity_squares_leave_normal_range(string speed)
    {
        var input = Pair() with { Setup = $"setup.place('c',[1e-150,0,0],[0,{speed},0]);" };
        var session = CombatReplaySession.Open(Shared.Data, input);
        Assert.Equal(new double[] { 0, 1, 0 }, session.InitialFrame.Entities.Single(e => e.Id == "c").Heading);
    }

    [Theory]
    [InlineData("[Rifter, web]\n\nStasis Webifier II\n", "med:0")]
    [InlineData("[Rifter, paint]\n\nTarget Painter II\n", "med:0")]
    [InlineData("[Rifter, warp]\n\nWarp Disruptor II\n", "med:0")]
    [InlineData("[Maulus, damp]\n\nRemote Sensor Dampener II\n", "med:0")]
    [InlineData("[Rifter, disruption]\n\nTracking Disruptor II\n", "med:0")]
    [InlineData("[Rifter, neut]\n\n\nSmall Energy Neutralizer II\n", "high:0")]
    [InlineData("[Rifter, nos]\n\n\nSmall Energy Nosferatu II\n", "high:0")]
    [InlineData("[Rifter, transfer]\n\n\nSmall Remote Capacitor Transmitter II\n", "high:0")]
    [InlineData("[Rifter, repair]\n\n\nSmall Remote Shield Booster II\n", "high:0")]
    [InlineData("[Griffin, ecm]\n\nLadar ECM II\n", "med:0")]
    [InlineData("[Rifter, turret]\n\n\n125mm Gatling AutoCannon II, EMP S\n", "high:0")]
    [InlineData("[Kestrel, missile]\n\n\nLight Missile Launcher I, Scourge Light Missile\n", "high:0")]
    [InlineData("[Raven, torpedo]\n\n\nDread Guristas Torpedo Launcher, Scourge Torpedo\n", "high:0")]
    public void Active_targetless_modules_idle_until_explicit_command_supplies_locked_target(string eft, string path)
    {
        var input = Pair(eft, true) with { Setup = "setup.place('c',[500,0,0],[0,0,0]);setup.lock('a','c');"
            + $"setup.setModuleState('a','{path}','active');",
            Commands = [new(2, "red", new("a", "activate", path, "c")),
                new(2, "red", new("a", "activate", path, "c"))] };
        var session = CombatReplaySession.Open(Shared.Data, input);
        var module = Assert.Single(session.InitialFrame.Entities.Single(e => e.Id == "a").Modules);
        if (eft.Contains("Dread Guristas Torpedo Launcher", StringComparison.Ordinal))
            Assert.Equal(46, module.Charges);
        Assert.Equal("active", module.State);
        Assert.Null(module.TargetId);
        Assert.Null(module.CycleStartUs);
        Assert.Empty(session.InitialFrame.ActiveEffects);
        Assert.DoesNotContain(session.Step("idle", 0).Frames.Single().Events, e => e.Kind == "activated");
        var frame = session.Step("target", 1).Frames.Single();
        Assert.Single(frame.Events, e => e.Kind == "activated" && e.SourceId == "a" && e.TargetId == "c");
        Assert.Equal("c", frame.Entities.Single(e => e.Id == "a").Modules.Single().TargetId);
        Assert.All(frame.ActiveEffects, effect => Assert.Equal("c", effect.TargetId));
    }

    [Fact]
    public void Overload_state_and_offline_ammunition_are_normalized_without_running_target_cycles()
    {
        var input = Pair("[Rifter, turret]\n\n\n125mm Gatling AutoCannon II, EMP S\n") with
        { Setup = "setup.setModuleState('a','high:0','overload');"
            + "setup.setSupplies('a',{'high:0':{loaded:2,reserve:3}});" };
        var active = CombatReplaySession.Open(Shared.Data, input);
        Assert.Equal("overload", active.InitialFrame.Entities.First().Modules.Single().State);
        Assert.Equal(new ScenarioSupply(2, 3), active.InitialState.Ships.First().Supplies["high:0"]);
        Rebuild(active);
        var offline = CombatReplaySession.Open(Shared.Data, input with
        { Setup = input.Setup + "setup.setModuleState('a','high:0','offline');" });
        Assert.Equal(2, offline.InitialFrame.Entities.First().Modules.Single().Charges);
        Assert.Equal(new ScenarioSupply(2, 3), offline.InitialState.Ships.First().Supplies["high:0"]);
        var fault = Assert.Throws<ScenarioFault>(() => CombatReplaySession.Open(Shared.Data, input with
        { Setup = "setup.setModuleState('a','high:0','offline');"
            + "setup.setSupplies('a',{'high:0':{loaded:100000,reserve:0}});" }));
        Assert.Equal("INVALID_INPUT", fault.Code);
        Assert.Equal("a/supplies/high:0", fault.Path);
    }

    [Theory]
    [InlineData("setup.unknown();", "INVALID_SETUP")]
    [InlineData("setup.place('a',[0,0],[0,0,0]);", "INVALID_SETUP")]
    [InlineData("setup.place('a',[NaN,0,0],[0,0,0]);", "INVALID_INPUT")]
    [InlineData("setup.setFractions('a',{hull:0});", "INVALID_INPUT")]
    [InlineData("setup.setFractions('a',{shield:Infinity});", "INVALID_INPUT")]
    [InlineData("setup.setSupplies('a',{'med:0':{loaded:NaN,reserve:0}});", "INVALID_INPUT")]
    [InlineData("setup.setSupplies('a',{'med:0':{loaded:1.5,reserve:0}});", "INVALID_INPUT")]
    [InlineData("setup.lock('a','a');", "INVALID_INPUT")]
    [InlineData("setup.lock('a','missing');", "INVALID_INPUT")]
    [InlineData("setup.setModuleTarget('a','med:0','c');", "INVALID_INPUT")]
    [InlineData("setup.setModuleState('a','high:99','active');", "INVALID_INPUT")]
    public void Setup_faults_classify_arguments_and_admitted_values_and_locate_calls(string source, string code)
    {
        var fault = Assert.Throws<ScenarioFault>(() => CombatReplaySession.Open(Shared.Data,
            Pair("[Rifter, web]\n\nStasis Webifier II\n") with { Setup = "\n" + source }));
        Assert.Equal(code, fault.Code);
        Assert.Equal("setup.js", fault.SetupLocation!.File);
        Assert.Equal(2, fault.SetupLocation.Line);
    }

    [Fact]
    public void Setup_script_failure_retains_diagnostics_without_changing_fault_fields()
    {
        const string marker = "setup-diagnostic-972";
        var fault = Assert.Throws<ScenarioFault>(() => CombatReplaySession.Open(Shared.Data,
            Pair() with { Setup = "throw new Error('" + marker + "');" }));
        var cause = Assert.IsType<NEngine.Scripting.SetupSourceException>(fault.InnerException);
        Assert.Equal(("INVALID_SETUP", "setup", "INVALID_SETUP: setup"), (fault.Code, fault.Path, fault.Message));
        Assert.Equal(cause.Message, fault.Details);
        Assert.Contains(marker, cause.Message);
        Assert.Contains(cause.ToString(), fault.ToString());
    }

    [Fact]
    public void State_capabilities_and_target_references_apply_even_to_inert_modules()
    {
        var input = Pair("[Rifter, passive]\nOverdrive Injector System II\n");
        Assert.Equal("INVALID_INPUT", Assert.Throws<ScenarioFault>(() => CombatReplaySession.Open(Shared.Data,
            input with { Setup = "setup.setModuleState('a','low:0','active');" })).Code);
        Assert.Equal("INVALID_INPUT", Assert.Throws<ScenarioFault>(() => CombatReplaySession.Open(Shared.Data,
            input with { Setup = "setup.lock('a','c');setup.setModuleTarget('a','low:0','c');" })).Code);
        Assert.Equal("INVALID_SETUP", Assert.Throws<ScenarioFault>(() => CombatReplaySession.Open(Shared.Data,
            input with { Setup = "const broken = ;" })).Code);
        Assert.Equal("INVALID_SETUP", Assert.Throws<ScenarioFault>(() => CombatReplaySession.Open(Shared.Data,
            input with { Setup = "while (true) {}" })).Code);
    }

    [Fact]
    public void Commands_cannot_bypass_receiver_admission_by_initially_omitting_target()
    {
        var input = Pair("[Maulus, damp]\n\nRemote Sensor Dampener II\n", true) with
        { Setup = "setup.place('c',[300000,0,0],[0,0,0]);setup.lock('a','c');",
            Commands = [new(1, "red", new("a", "activate", "med:0", "c"))] };
        var session = CombatReplaySession.Open(Shared.Data, input);
        var frame = session.Step("unsupported", 0).Frames.Single();
        Assert.Equal("UNSUPPORTED_MECHANISM", Assert.Single(frame.Events, e => e.Kind == "commandRejected")
            .Details["reason"]);
        Assert.Null(frame.Entities.First().Modules.Single().TargetId);
        Assert.Empty(frame.ActiveEffects);
    }

    [Theory]
    [InlineData("supported")]
    [InlineData("burst")]
    [InlineData("receiver")]
    public void Recorded_initial_state_reconstructs_frames_commands_and_degradation_without_setup(string kind)
    {
        var input = kind == "burst" ? CombatReplaySessionTests.Burst() : CombatReplaySessionTests.Webs();
        if (kind == "receiver") input = input with { Ships = [input.Ships[0] with
            { Fit = CombatReplaySessionTests.Fit("[Maulus, damp]\n\nRemote Sensor Dampener II\n") }, input.Ships[2]],
            Setup = CombatReplaySessionTests.Targets("a") + "setup.place('c',[300000,0,0],[0,0,0]);",
            AllowOfflineUnsupported = true };
        input = input with { Commands = [new(3, "red", new("a", "activate", "med:0", "c"))] };
        var original = CombatReplaySession.Open(Shared.Data, input);
        var rebuilt = Rebuild(original);
        // Step may yield at its wall-clock budget; a single-tick request always commits that tick.
        for (var tick = 1; tick <= 10; tick++)
        {
            Assert.Single(original.Step("tick-" + tick, original.Revision, budgetMs: 1).Frames);
            Assert.Single(rebuilt.Step("tick-" + tick, rebuilt.Revision, budgetMs: 1).Frames);
        }
        Assert.Equal(ReplayJson.Bytes(original.Frames(0, 10)), ReplayJson.Bytes(rebuilt.Frames(0, 10)));
        Assert.Equal("INVALID_INPUT", Assert.Throws<ScenarioFault>(() => CombatReplaySession.FromInitialState(
            Shared.Data, input with { Setup = "while(true){}" }, original.InitialState, null)).Code);
        if (kind == "supported") return;
        var sourceFree = original.OriginalInput.Deserialize<ScenarioInput>(FitEvalContract.Json)!;
        Assert.Equal(ModuleState.Active, sourceFree.Ships[0].Fit.Modules[0].State);
        Assert.Equal(ModuleState.Offline, original.InitialState.Ships[0].Modules[0].State);
        var forged = original.Manifest.Degraded.Select(d => d with { EffectId = 0, Reason = "forged" }).ToArray();
        foreach (var diagnostics in new[] { forged, Array.Empty<MechanismDiagnostic>() })
            Assert.Equal("INVALID_INPUT", Assert.Throws<ScenarioFault>(() => CombatReplaySession.FromInitialState(
                Shared.Data, sourceFree, original.InitialState, original.Manifest.SetupSourceHash,
                degraded: diagnostics)).Code);
    }

    [Theory]
    [InlineData("ship")]
    [InlineData("module")]
    [InlineData("drone")]
    public void Recorded_unknown_identities_fail_normal_admission(string reference)
    {
        var session = CombatReplaySession.Open(Shared.Data, Pair("[Rifter, web]\n\nStasis Webifier II\n"));
        var state = session.InitialState.Ships[0];
        var changed = reference switch
        {
            "ship" => state with { Id = "unknown" },
            "module" => state with { Modules = [state.Modules[0] with { Path = "med:99" }] },
            _ => state with { Drones = [new("drone:99", 0)] },
        };
        var malformed = new ReplayInitialState([changed, session.InitialState.Ships[1]]);
        var sourceFree = session.OriginalInput.Deserialize<ScenarioInput>(FitEvalContract.Json)!;
        Assert.Equal("INVALID_INPUT", Assert.Throws<ScenarioFault>(() => CombatReplaySession.FromInitialState(
            Shared.Data, sourceFree, malformed, null)).Code);
    }

    private static CombatReplaySession Rebuild(CombatReplaySession original)
    {
        var rebuilt = CombatReplaySession.FromInitialState(Shared.Data,
            original.OriginalInput.Deserialize<ScenarioInput>(FitEvalContract.Json)!,
            original.InitialState, original.Manifest.SetupSourceHash, degraded: original.Manifest.Degraded);
        Assert.Equal(ReplayJson.Bytes(original.ReplayHeader), ReplayJson.Bytes(rebuilt.ReplayHeader));
        return rebuilt;
    }
}
