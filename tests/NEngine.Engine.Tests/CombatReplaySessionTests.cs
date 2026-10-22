using System.Text.Json;
using NEngine.Dogma.Fit;
using NEngine.Host.CombatReplay;
using NEngine.Host.Fitting;
using NEngine.Rules.Eve.Combat;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class CombatReplaySessionTests
{
    internal static FitEvalRequest Fit(string text, bool active = false)
    {
        var fit = Eft.Parse(Shared.Data, text, SkillProfile.AllFive).Fit!;
        return new(FitEvalContract.Version, fit.HullTypeId,
            fit.Modules.Select(m => new FitModuleRequest(m.Rack, m.Index, m.TypeId,
                active ? ModuleState.Active : m.State, m.ChargeTypeId)).ToArray(),
            fit.Drones.Select(d => new FitDroneRequest(d.Index, d.TypeId, d.Count, d.Active)).ToArray(),
            fit.Implants, fit.Boosters, fit.Skills);
    }

    internal static ScenarioInput Webs()
    {
        var web = Fit("[Rifter, web]\n\nStasis Webifier II\n", true);
        var target = Fit("[Rifter, target]\nOverdrive Injector System II\n");
        return new(17, 30, [new("red", "Red", "#c44"), new("blue", "Blue", "#44c")],
            [new("a", "red", "A", web), new("b", "red", "B", web), new("c", "blue", "C", target)],
            Setup: Targets("a", "b"));
    }

    internal static string Targets(params string[] sources) =>
        "setup.place('c',[5000,0,0],[0,0,0]);" + string.Concat(sources.Select(id =>
            $"setup.lock('{id}','c');setup.setModuleState('{id}','med:0','active');"
            + $"setup.setModuleTarget('{id}','med:0','c');"));

    internal static ScenarioInput Burst(bool degrade = true) => Webs() with
    {
        Ships = [new("a", "red", "A", Fit("[Scorpion, burst]\n\nBurst Jammer II\n")), Webs().Ships[2]],
        Setup = "setup.lock('a','c');setup.setModuleState('a','med:0','active');",
        Commands = null, AllowOfflineUnsupported = degrade,
    };

    [Theory, InlineData(false), InlineData(true)]
    public void Combat_controls_are_independent_of_script_bundle_presence(bool scheduled) {
        var commands = new ReplayCommand[] { new("a", "lock", Target: "c"), new("a", "approach", Target: "c") };
        var bundles = new Dictionary<string, IReadOnlyDictionary<string, string>>?[] { null, new(),
            new() { ["red"] = new Dictionary<string, string> { ["main.js"] = "module.exports.loop=()=>{};" } } };
        var inputs = bundles.Select(scripts => Webs() with { Scripts = scripts,
            Setup = "setup.place('c',[5000,0,0],[0,0,0]);", Commands = scheduled
                ? commands.Select(c => new ScenarioCommand(1, "red", c)).ToArray() : null });
        var sessions = inputs.Select(input => CombatReplaySession.Open(Shared.Data, input)).ToArray();
        foreach (var session in sessions) {
            if (!scheduled) session.Apply("manual", 0, "red", commands);
            session.Step("step", scheduled ? 0 : 1, 5);
            Assert.True(session.Frames(5, 5).Frames.Single().Entities.Single(e => e.Id == "a").Pos[0] > 0);
        }
        for (var tick = 0; tick <= 5; tick++)
            foreach (var session in sessions.Skip(1)) {
                var expected = sessions[0].Frames(tick, tick).Frames.Single();
                var actual = session.Frames(tick, tick).Frames.Single();
                Assert.Equal(ReplayJson.Bytes(new { expected.Entities, expected.Events }),
                    ReplayJson.Bytes(new { actual.Entities, actual.Events }));
            }
        foreach (var s in sessions) { using var file = new ReplayTestFile(); s.Export(file.Path); file.Verify(); }
    }

    [Fact]
    public void Multi_source_webs_and_random_seek_have_complete_independent_snapshots()
    {
        var session = CombatReplaySession.Open(Shared.Data, Webs());
        var result = session.Step("step", 0, 10);
        Assert.Equal(2, result.Frames[5].ActiveEffects.Count);
        Assert.Equal(new[] { "a", "b" }, result.Frames[5].ActiveEffects.Select(e => e.SourceId));
        var seek = session.Frames(6, 6).Frames.Single();
        Assert.Same(result.Frames[5], seek);
        Assert.True(seek.Entities.Single(e => e.Id == "c").Cur["maxSpeed"]
            < session.Manifest.Entities.Single(e => e.Id == "c").Base["maxSpeed"]);
        var applied = session.Apply("stop", 1, "red",
            [new("a", "deactivate", "med:0"), new("b", "deactivate", "med:0")]);
        Assert.Equal(11, applied.EffectiveTick);
        var stopping = session.Step("step2", 2).Frames.Single();
        Assert.Equal(2, stopping.ActiveEffects.Count);
        Assert.All(stopping.Entities.Where(e => e.Id is "a" or "b"), e =>
            Assert.True(Assert.Single(e.Modules).Deactivating));
        var stopped = session.Step("cycle-end", 3, 4).Frames.Last();
        Assert.Empty(stopped.ActiveEffects);
        Assert.All(stopped.Entities.Where(e => e.Id is "a" or "b"), e =>
        {
            var module = Assert.Single(e.Modules);
            Assert.Equal("online", module.State);
            Assert.Null(module.CycleStartUs);
        });
        Assert.All(seek.Entities.Where(e => e.Id is "a" or "b"), e =>
            Assert.NotNull(Assert.Single(e.Modules).CycleStartUs));
        Assert.DoesNotContain("maxSpeed", stopped.Entities.Single(e => e.Id == "c").Cur.Keys);
        Assert.Equal(2, stopping.Events.Count(e => e.Kind == "commandApplied"));
        Assert.All(stopped.Entities.Where(e => e.Id is "a" or "b"), e =>
        {
            Assert.Equal(0, e.Heat.High);
            Assert.True(Assert.Single(e.Modules).CanOverload);
        });
        Assert.Null(stopped.Entities.Single(e => e.Id == "c").Heat.High);
        Assert.NotEmpty(session.Manifest.MissingFields);
    }

    [Fact]
    public void Indexed_module_projection_keeps_fit_order_and_live_state_in_recorded_frames()
    {
        var fit = Fit("[Rifter, indexed modules]\n\nStasis Webifier II\nStasis Webifier II\n");
        var input = Webs() with
        {
            Ships = [new("a", "red", "A", fit), Webs().Ships[2]],
            Setup = "setup.place('c',[5000,0,0],[0,0,0]);setup.lock('a','c');"
                + "setup.setModuleState('a','med:0','active');setup.setModuleTarget('a','med:0','c');"
                + "setup.setModuleState('a','med:1','active');setup.setModuleTarget('a','med:1','c');",
        };
        var session = CombatReplaySession.Open(Shared.Data, input);

        var active = session.Step("active", 0).Frames.Single().Entities.Single(e => e.Id == "a");
        Assert.Equal(new[] { "med:0", "med:1" }, active.Modules.Select(m => m.Path));
        Assert.All(active.Modules, module => Assert.Equal("c", module.TargetId));

        session.Apply("deactivate", 1, "red", [new("a", "deactivate", "med:0")]);
        var later = session.Step("later", 2).Frames.Single().Entities.Single(e => e.Id == "a");
        Assert.Equal("active", active.Modules[0].State);
        Assert.Equal("active", later.Modules[0].State);
        Assert.True(later.Modules[0].Deactivating);
        Assert.Equal("active", later.Modules[1].State);
        Assert.All(later.Modules, module => Assert.Equal("c", module.TargetId));
    }

    [Fact]
    public void OpId_retries_revision_mismatch_and_cache_eviction_do_not_repeat_changes()
    {
        var session = CombatReplaySession.Open(Shared.Data, Webs());
        var apply = session.Apply("a", 0, "red", [new("a", "deactivate", "med:0")]);
        Assert.Same(apply, session.Apply("a", 0, "red", []));
        Assert.Equal("REVISION_MISMATCH",
            Assert.Throws<ScenarioFault>(() => session.Apply("old", 0, "red", [])).Code);
        var step = session.Step("s", 1, 2);
        Assert.Same(step, session.Step("s", 1, 2));
        Assert.Single(step.Records.SelectMany(r => r.Commands));
        for (var i = 0; i < 64; i++) session.Apply("e" + i, session.Revision, "red", []);
        Assert.Equal("REVISION_MISMATCH",
            Assert.Throws<ScenarioFault>(() => session.Step("s", 1)).Code);
        Assert.Same(step.Frames[0], session.Frames(1, 1).Frames[0]);
    }

    public static IEnumerable<object[]> UnsupportedActions() => JsonSerializer.Deserialize<JsonElement[]>(
        File.ReadAllText(Path.Combine(ScenarioStdioClient.Root, "tests/fixtures/combat-replay-v1/unsupported.json")))!
        .Select(c => new object[] { c.GetRawText() });

    [Theory, MemberData(nameof(UnsupportedActions))]
    public async Task Unsupported_effect_has_path_offline_downgrade_is_explicit_and_reactivation_is_recorded(
        string json)
    {
        using var data = JsonDocument.Parse(json); var test = data.RootElement;
        var path = test.GetProperty("path").GetString()!; var effect = test.GetProperty("effect").GetInt32();
        var input = Webs() with { Ships = [Webs().Ships[0] with
            { Fit = Fit(test.GetProperty("eft").GetString()!) }, Webs().Ships[2]],
            Setup = test.GetProperty("setup").GetString() };
        var error = Assert.Throws<ScenarioFault>(() => CombatReplaySession.Open(Shared.Data, input));
        Assert.Equal(("UNSUPPORTED_MECHANISM", "a/" + path), (error.Code, error.Path));
        Assert.Contains(Assert.IsAssignableFrom<IEnumerable<MechanismDiagnostic>>(error.Details),
            d => d.Path == error.Path && d.EffectId == effect && d.TypeId == input.Ships[0].Fit.Modules[0].TypeId);
        var offline = CombatReplaySession.Open(Shared.Data, input with { AllowOfflineUnsupported = true });
        var online = CombatReplaySession.Open(Shared.Data, input with
            { Setup = input.Setup + $"setup.setModuleState('a','{path}','online');" });
        Assert.Equal(effect, Assert.Single(offline.Manifest.Degraded, d => d.Path == error.Path).EffectId);
        Assert.Empty(online.Manifest.Degraded);
        Assert.Equal(ReplayJson.Bytes(online.Manifest.Entities), ReplayJson.Bytes(offline.Manifest.Entities));
        foreach (var session in new[] { offline, online }) { var state = session == offline ? "offline" : "online";
            Assert.Equal(state, session.InitialFrame.Entities[0].Modules.Single().State);
            Assert.Empty(session.InitialFrame.Entities[0].Cur); Assert.Empty(session.InitialFrame.ActiveEffects);
            session.Apply("on", 0, "red", [new("a", "activate", path, "c")]);
            var step = session.Step("tick", 1); Assert.Single(step.Records.Single().Commands);
            Assert.Equal("UNSUPPORTED_MECHANISM", Assert.Single(step.Frames.Single().Events,
                e => e.Kind == "commandRejected").Details["reason"]);
            Assert.Equal(state, step.Frames.Single().Entities[0].Modules.Single().State);
            using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify(); await session.CloseAsync();
        }
    }

    [Fact]
    public void Offline_readmission_rejects_passive_effect_outside_selected_coverage()
    {
        var input = Webs();
        var passive = Shared.Data.TypeEffects(Shared.Data.Type(input.Ships[2].Fit.Modules[0].TypeId)).ToArray()
            .First(e => Shared.Data.Effect(e.EffectId).Category == NEngine.Data.EffectCategory.Passive).EffectId;
        var rules = new CombatRuleSet(Shared.Data, disabledEffects: [passive]);
        var fault = Assert.Throws<ScenarioFault>(() => CombatReplaySession.Open(Shared.Data,
            input with { AllowOfflineUnsupported = true }, rules));
        Assert.Equal("UNSUPPORTED_MECHANISM", fault.Code);
        Assert.Contains("effective while offline",
            Assert.IsType<MechanismDiagnostic[]>(fault.Details).First().Reason);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Injector_reserve_is_rejected_with_mechanism_diagnostic(bool active)
    {
        var fit = Fit("[Rifter, injector]\n\nSmall Capacitor Booster II, Cap Booster 100\n", active);
        var input = Webs() with { Ships = [Webs().Ships[0] with { Fit = fit }],
            Setup = "setup.setSupplies('a',{'med:0':{loaded:1,reserve:1}});" };
        var fault = Assert.Throws<ScenarioFault>(() => CombatReplaySession.Open(Shared.Data, input));
        Assert.Equal("UNSUPPORTED_MECHANISM", fault.Code);
        Assert.Equal("a/med:0", fault.Path);
        var diagnostic = Assert.Single(Assert.IsType<MechanismDiagnostic[]>(fault.Details));
        Assert.Equal(fault.Path, diagnostic.Path);
        Assert.Equal(fit.Modules[0].TypeId, diagnostic.TypeId);
        Assert.Equal(48, diagnostic.EffectId);
        Assert.Contains("reserve", diagnostic.Reason);
    }

    [Fact]
    public void Injector_zero_reserve_preserves_loaded_stock_and_stops_when_exhausted()
    {
        var fit = Fit("[Rifter, injector]\n\nSmall Capacitor Booster II, Cap Booster 100\n", true);
        var input = Webs() with { Ships = [Webs().Ships[0] with { Fit = fit }],
            Setup = "setup.setFractions('a',{capacitor:.1});setup.setSupplies('a',{'med:0':{loaded:2,reserve:0}});"
                + "setup.setModuleState('a','med:0','active');" };
        var session = CombatReplaySession.Open(Shared.Data, input);
        Assert.Equal(1, Assert.Single(Assert.Single(session.InitialFrame.Entities).Modules).Charges);
        Assert.NotNull(Assert.Single(Assert.Single(session.InitialFrame.Entities).Modules).CycleStartUs);
        var step = session.Step("exhaust", 0, 30);
        var module = Assert.Single(Assert.Single(step.Frames[^1].Entities).Modules);
        Assert.Equal(0, module.Charges);
        Assert.Equal("online", module.State);
        Assert.All(step.Frames, f =>
        {
            var snapshot = Assert.Single(Assert.Single(f.Entities).Modules);
            Assert.Null(snapshot.Reload);
            if (snapshot.State == "online") Assert.Null(snapshot.CycleStartUs);
            else Assert.NotNull(snapshot.CycleStartUs);
        });
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(4, 0)]
    [InlineData(1, -1)]
    public void Injector_invalid_supply_is_rejected(int loaded, int reserve)
    {
        var fit = Fit("[Rifter, injector]\n\nSmall Capacitor Booster II, Cap Booster 100\n");
        var input = Webs() with { Ships = [Webs().Ships[0] with { Fit = fit }],
            Setup = $"setup.setSupplies('a',{{'med:0':{{loaded:{loaded},reserve:{reserve}}}}});" };
        var fault = Assert.Throws<ScenarioFault>(() => CombatReplaySession.Open(Shared.Data, input));
        Assert.Equal("INVALID_INPUT", fault.Code);
        Assert.Equal("a/supplies/med:0", fault.Path);
    }

    [Fact]
    public void Recording_budget_is_admitted_atomically_and_stops_only_after_complete_tick()
    {
        var input = Webs();
        var defaultSession = CombatReplaySession.Open(Shared.Data, input);
        var tiny = new CombatRuleSet(Shared.Data, 1);
        Assert.Equal("RECORD_BUDGET_EXHAUSTED",
            Assert.Throws<ScenarioFault>(() => CombatReplaySession.Open(Shared.Data, input, tiny)).Code);
        var rules = new CombatRuleSet(Shared.Data, defaultSession.RecordBytes + 20000);
        var session = CombatReplaySession.Open(Shared.Data, input, rules);
        var before = session.RecordBytes;
        var commands = Enumerable.Repeat(new ReplayCommand("a", "activate", new string('x', 1000), "c"), 100).ToArray();
        Assert.Throws<ScenarioFault>(() => session.Apply("large", 0, "red", commands));
        Assert.Equal(before, session.RecordBytes);
        Assert.Equal(0, session.Revision);
        var result = session.Step("budget", 0, 30);
        Assert.False(result.Completed);
        Assert.Equal("RECORD_BUDGET", result.StopReason);
        Assert.Equal(result.Tick, result.Frames.Count);
        Assert.Equal(result.Tick, result.Records.Count);
        Assert.Throws<ScenarioFault>(() => session.Step("new", 1));
        Assert.Same(result, session.Step("budget", 0));
        Assert.Equal(result.Tick + 1, session.Frames(0, result.Tick).Frames.Count);
    }

    [Fact]
    public void Step_batching_does_not_change_frames_records_or_rule_set_binding()
    {
        var rules = new CombatRuleSet(Shared.Data, 8_000_000);
        var a = CombatReplaySession.Open(Shared.Data, Webs(), rules);
        var b = CombatReplaySession.Open(Shared.Data, Webs(), rules);
        a.Step("all", 0, 10);
        for (var tick = 0; tick < 10; tick++) b.Step("one" + tick, tick);
        Assert.Equal(ReplayJson.Bytes(a.Frames(0, 10)), ReplayJson.Bytes(b.Frames(0, 10)));
        Assert.Equal(rules.Id, a.Manifest.RuleSetId);
        Assert.NotEqual(rules.Id, new CombatRuleSet(Shared.Data).Id);
        Assert.Equal("VERSION_MISMATCH", Assert.Throws<ScenarioFault>(() => CombatReplaySession.Open(Shared.Data,
            Webs() with { RuleSetId = rules.Id })).Code);
    }
}
