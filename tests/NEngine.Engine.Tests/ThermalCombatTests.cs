using System.Text.Json;
using NEngine.Check;
using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Host.CombatReplay;
using NEngine.Kernel.Admission;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Fitted;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection<MotionAllocationCollection>]
public sealed class ThermalCombatTests
{
    private static string Root => ScenarioStdioClient.Root;
    private static string File(string suffix) => Path.Combine(Root,
        "cases/combat/commands/combat-heat-" + suffix + ".json");

    [Theory]
    [InlineData("runtime-toggle", 461), InlineData("self-burnout", 412), InlineData("neighbour-burnout", 1623)]
    public void Unchanged_capture_matches_every_observation_including_restore(string suffix, int count)
    {
        var c = HeatCombatCase.Read(File(suffix));
        using var document = JsonDocument.Parse(System.IO.File.ReadAllText(Path.Combine(Root,
            "cases/ref/legacy/" + c.Id + ".json")));
        CombatProvenance.Validate(File(suffix), Root, c.Id, document.RootElement);
        var reference = CaseFiles.ReadReference(Root, "legacy", c.Id)!;
        var judge = new Comparer(Shared.Data, CaseFiles.ReadTolerance(Root), []);
        var actual = c.Run(Shared.Data);
        Assert.Equal(count, actual.Count);
        Assert.Equal(actual, c.Run(Shared.Data, restore: true));
        var mismatches = judge.JudgeStats(actual, [reference]).Mismatches;
        Assert.True(mismatches.Count == 0, string.Join("\n", mismatches.Select(m => m.Detail)));
        if (suffix == "runtime-toggle") return;
        var burned = suffix == "self-burnout" ? "gun1" : "gun2";
        Assert.Equal(1, actual["4000000/modules/owner/" + burned + "/thermal/burned"]);
        Assert.Equal(3350000, actual["4000000/modules/owner/" + burned + "/thermal/burnedAtUs"]);
        Assert.Equal(suffix == "self-burnout" ? 1 : 0, actual["4000000/modules/owner/" + burned + "/activations"]);
        Assert.Equal(-104, actual["64000000/commands/heat/owner/" + burned + "/60000000/activate/code"]);
    }

    [Theory]
    [InlineData(2000000, false), InlineData(3349999, false), InlineData(3350000, false)]
    [InlineData(3350001, false), InlineData(11599999, true), InlineData(11600000, true)]
    public void Burnout_snapshot_events_and_timers_replay_bitwise_without_tick_allocation(long checkpoint,
        bool injector)
    {
        var c = injector ? HeatCombatCase.Read(Path.Combine(Root, "tests/fixtures/injector-heat-lifecycle.json"))
            : HeatCombatCase.Read(File("self-burnout"));
        var admitted = c.Compile(Shared.Data);
        Simulation Start()
        {
            var sim = new Simulation(admitted.Simulation);
            Assert.True(sim.Enqueue(FutureInputAdmission.Compile(admitted.Simulation, 0,
                c.Commands(admitted.Definition)).Value!));
            return sim;
        }
        var warm = Start(); warm.AdvanceTo(64000000);
        var simulation = Start(); simulation.AdvanceTo(checkpoint);
        var snapshot = simulation.Capture();
        using (var allocation = new AllocationMeasurement())
        {
            simulation.AdvanceTo(64000000);
            Assert.Equal(0, allocation.AllocatedBytes);
        }
        var hash = simulation.StateHash(); var events = simulation.DrainEvents();
        simulation.Restore(snapshot); simulation.AdvanceTo(64000000);
        Assert.Equal(hash, simulation.StateHash()); Assert.Equal(events, simulation.DrainEvents());
        var fresh = Start(); fresh.Restore(snapshot); fresh.AdvanceTo(64000000);
        Assert.Equal(hash, fresh.StateHash()); Assert.Equal(events, fresh.DrainEvents());
        var heat = fresh.Api<ThermalApi>(EveModules.Id(EveModule.Fitted));
        Assert.True(heat.Burned(admitted.Definition.Module(0)));
        Assert.Equal(0, heat.Read(admitted.Definition.Ship(0), 0).Hitpoints);
    }

    internal static ScenarioInput Input() => new(17, 20,
        [new("red", "Red", "#f00"), new("blue", "Blue", "#00f")],
        [new("owner", "red", "Owner", CombatReplaySessionTests.Fit(
            "[Rifter, heat]\n\n\n125mm Gatling AutoCannon I, EMP S\n")),
         new("target", "blue", "Target", CombatReplaySessionTests.Fit("[Caracal, target]\n"))],
        Setup: "setup.place('target',[1000,0,0],[0,0,0]);setup.lock('owner','target');");

    [Fact]
    public async Task Thermal_chance_uses_online_modules_across_all_racks_as_in_pinned_reference()
    {
        const string eft = "[Rifter, racks]\nDamage Control II\n\nCap Recharger II\n"
            + "\n125mm Gatling AutoCannon I, EMP S\n";
        var input = Input();
        input = input with { Ships = input.Ships.Select(s => s.Id == "owner"
                ? s with { Fit = CombatReplaySessionTests.Fit(eft) } : s).ToArray(),
            Setup = input.Setup + "setup.setModuleState('owner','high:0','overload');"
                + "setup.setModuleTarget('owner','high:0','target');" };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            var chance = session.Step("hot", 0, 4, 30000).Frames.SelectMany(f => f.Events)
                .First(e => e.Kind == "thermalChance");
            var values = FitCompiler.Compile(Shared.Data,
                Eft.Parse(Shared.Data, eft, SkillProfile.AllFive, ModuleState.Online).Fit!).Evaluate().Items;
            var hull = values["ship"];
            var fraction = new RackHeatRow(0, 0, hull[1224] * values["high:0"][1180], hull[1179])
                .At(chance.TimeUs);
            var slots = hull[14] + hull[13] + hull[12] + hull[1137];
            Assert.Equal(fraction * (3 / slots), (double)chance.Details["value"]!, 12);
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public void Burned_modules_still_apply_repeat_and_deactivate_controls_with_command_outcomes()
    {
        var c = HeatCombatCase.Read(File("self-burnout"));
        var admitted = c.Compile(Shared.Data);
        var simulation = new Simulation(admitted.Simulation);
        var entity = admitted.Definition.Module(0);
        EventSeed Control(long time, int code, long token) => new(time,
            EvePhases.Id(EvePhase.PreDecisionReload), 100 + time, EveModules.Id(EveModule.Turrets),
            code, entity, token, -1);
        var commands = c.Commands(admitted.Definition).Concat([
            Control(4000000, 93, 0), Control(4000001, 5, 0), Control(4000002, 93, 1)]).ToArray();
        Assert.True(simulation.Enqueue(FutureInputAdmission.Compile(admitted.Simulation, 0, commands).Value!));
        simulation.AdvanceTo(4000000);
        Assert.True(simulation.Api<ThermalApi>(EveModules.Id(EveModule.Fitted)).Burned(entity));
        var control = simulation.Api<NEngine.Rules.Eve.Combat.Cycles.CycleControlApi>(EveModules.Id(EveModule.Turrets));
        Assert.False(control.Read(entity).AutoRepeat);
        simulation.AdvanceTo(4000002);
        Assert.True(control.Read(entity).AutoRepeat);
        Assert.False(control.Read(entity).DesiredActive);
        var outcomes = simulation.DrainEvents().Where(e => e.TimeUs is >= 4000000 and <= 4000002
            && e.Code is (int)EveEvent.CommandAccepted or (int)EveEvent.CommandRejected).ToArray();
        Assert.Equal(3, outcomes.Length);
        Assert.All(outcomes, e => Assert.Equal((int)EveEvent.CommandAccepted, e.Code));
    }

    [Fact]
    public void Removing_overload_intent_changes_the_real_cycle_and_prevents_captured_burnout()
    {
        var c = HeatCombatCase.Read(File("self-burnout"));
        var admitted = c.Compile(Shared.Data);
        var simulation = new Simulation(admitted.Simulation);
        var commands = c.Commands(admitted.Definition).Select(c => c.Module == EveModules.Id(EveModule.Fitted)
            && c.Code == 94 ? c with { Token = 0 } : c).ToArray();
        Assert.True(simulation.Enqueue(FutureInputAdmission.Compile(admitted.Simulation, 0, commands).Value!));
        simulation.AdvanceTo(64000000);
        var heat = simulation.Api<ThermalApi>(EveModules.Id(EveModule.Fitted));
        Assert.False(heat.Burned(admitted.Definition.Module(0)));
        Assert.Equal(0.1, heat.Read(admitted.Definition.Ship(0), 0).Hitpoints);
        Assert.Equal(0, heat.Rack(admitted.Definition.Ship(0), 0).At(64000000));
        Assert.DoesNotContain(simulation.DrainEvents(), e => e.Code == (int)EveEvent.ThermalRoll);
    }

    [Fact]
    public async Task Lifecycle_removal_cancels_paid_heat_without_a_completion_roll()
    {
        var input = Input();
        input = input with { Setup = input.Setup
            + "setup.setModuleState('owner','high:0','overload');"
            + "setup.setModuleTarget('owner','high:0','target');",
            Ships = input.Ships.Select(s => s with { Fit = input.Ships[0].Fit }).ToArray(),
            Stations = [new("station", 5000000, 185)],
            Commands = [new(1, "red", new("owner", "dock", Target: "station", TimeUs: 500000))] };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            var frames = session.Step("dock", 0, 3, 30000).Frames;
            var owner = frames.Select(f => f.Entities.Single(e => e.Id == "owner")).ToArray();
            Assert.Equal("docked", owner[0].State);
            Assert.True(owner[0].Heat.High > owner[1].Heat.High);
            Assert.False(owner[0].Modules[0].Cycling);
            Assert.DoesNotContain(frames.SelectMany(f => f.Events), e => e.Kind == "thermalRoll");
            using var replay = new ReplayTestFile(); session.Export(replay.Path); replay.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Public_commands_observe_requested_applied_paid_cycle_and_replay()
    {
        var input = Input() with { Commands = [
            new(1, "red", new("owner", "setOverload", "high:0", TimeUs: 1000000, Enabled: true)),
            new(2, "red", new("owner", "activate", "high:0", "target", TimeUs: 2000000)),
            new(3, "red", new("owner", "setOverload", "high:0", TimeUs: 3000000, Enabled: false)),
            new(6, "red", new("owner", "deactivate", "high:0", TimeUs: 6000000))] };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            session.Step("all", 0, 20, 30000);
            ReplayEntity Owner(int tick) => session.Frames(tick, tick).Frames.Single().Entities
                .Single(e => e.Id == "owner");
            Assert.True(Owner(1).Modules[0].Overload); Assert.True(Owner(1).Modules[0].OverloadApplied);
            Assert.False(Owner(3).Modules[0].Overload); Assert.True(Owner(3).Modules[0].OverloadApplied);
            Assert.False(Owner(4).Modules[0].OverloadApplied);
            Assert.True(Owner(3).Heat.High > 0); Assert.True(Owner(20).Heat.High < Owner(4).Heat.High);
            Assert.Null(Owner(3).Modules[0].Heat); Assert.NotNull(Owner(3).Modules[0].Damaged);
            Assert.True(Owner(6).Modules[0].Deactivating); Assert.False(Owner(8).Modules[0].Cycling);
            Assert.Null(session.InitialFrame.Entities.Single(e => e.Id == "target").Heat.High);
            var hot = NEngine.Dogma.Fit.Eft.Parse(Shared.Data,
                "[Rifter, heat]\n\n\n125mm Gatling AutoCannon I, EMP S\n",
                NEngine.Dogma.Fit.SkillProfile.AllFive, NEngine.Dogma.Fit.ModuleState.Overload).Fit!;
            var values = NEngine.Dogma.Fit.FitCompiler.Compile(Shared.Data, hot).Evaluate().Items;
            var charge = values["high:0/charge"];
            var hotDamage = values["high:0"][64] * (charge[114] + charge[116] + charge[117] + charge[118]);
            var shot = session.Frames(2, 2).Frames.Single().Events.Single(e => e.Kind == "turretShot");
            var profile = JsonSerializer.SerializeToElement(shot.Details["damage"]);
            var total = profile.EnumerateObject().Sum(p => p.Value.GetDouble());
            Assert.Equal(total / hotDamage, (double)shot.Details["hitQuality"]!, 12);
            using var replay = new ReplayTestFile(); session.Export(replay.Path); replay.Verify();
        }
        finally { await session.CloseAsync(); }
    }
}
