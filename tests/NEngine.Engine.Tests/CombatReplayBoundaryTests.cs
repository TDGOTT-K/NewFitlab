using System.Text;
using System.Text.Json;
using NEngine.Dogma.Fit;
using NEngine.Host.CombatReplay;
using NEngine.Rules.Eve.Combat;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class CombatReplayBoundaryTests(ITestOutputHelper output)
{
    [Fact]
    public void Published_launcher_magazines_match_existing_decimal_floor_and_report_every_raw_count_change()
    {
        Assert.Equal(46, MagazineCapacity.FromVolumes(2.3, 0.05));
        var data = Shared.Data;
        var pairs = 0;
        foreach (var launcher in data.Types)
        {
            if (!launcher.Published || launcher.CategoryId != 7
                || !data.TypeEffects(launcher).ToArray().Any(e => e.EffectId == 40)) continue;
            Assert.True(data.TryGetTypeAttribute(launcher, 38, out var capacity));
            foreach (var charge in data.Types)
            {
                if (!charge.Published || charge.CategoryId != 8
                    || !FitCharges.DeclaredCompatible(data, launcher, charge)) continue;
                Assert.True(data.TryGetTypeAttribute(charge, 161, out var volume));
                var expected = checked((int)decimal.Floor((decimal)capacity / (decimal)volume));
                Assert.Equal(expected, MagazineCapacity.FromVolumes(capacity, volume));
                var raw = checked((int)(capacity / volume));
                if (raw != expected) output.WriteLine($"{launcher.TypeId} x {charge.TypeId}: "
                    + $"capacity={capacity:R} volume={volume:R} raw={raw} decimal={expected}; binary boundary");
                pairs++;
            }
        }
        output.WriteLine($"Published compatible launcher/charge pairs compared: {pairs}");
        Assert.True(pairs > 0);
    }

    [Fact]
    public async Task Close_cancels_inflight_step_at_complete_tick_and_preserves_its_immutable_response()
    {
        var session = CombatReplaySession.Open(Shared.Data,
            CombatReplaySessionTests.Webs() with { DurationSeconds = 3600 });
        using var release = new ManualResetEventSlim();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var boundary = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var snapshot = session.Frames(0, session.Tick);
        var original = ReplayJson.Bytes(snapshot);
        // The existing observer runs after publication, outside the gate, before the cancellation check.
        session.MeasureTick = (_, _) => { boundary.TrySetResult(); release.Wait(); };
        var step = Task.Factory.StartNew(() =>
        {
            started.SetResult();
            return session.Step("long", 0, 3600, 30000);
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        try
        {
            var reached = await Task.WhenAny(boundary.Task, step)
                .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            await reached; // Surface an early worker fault instead of reporting only a rendezvous timeout.
            Assert.Same(boundary.Task, reached);
            Assert.Equal(1, session.Revision);
            Assert.Equal(1, session.Tick);
            Assert.Single(snapshot.Frames); // The live session has published a later frame.
            Assert.False(step.IsCompleted);
            Assert.Equal("SESSION_BUSY", Assert.Throws<ScenarioFault>(() => session.Step("long", 0)).Code);
            var close = session.CloseAsync();
            Assert.Same(close, session.CloseAsync());
            Assert.False(close.IsCompleted);
            release.Set();
            var result = await step;
            await close;
            Assert.False(result.Completed);
            Assert.Equal("CANCELED", result.StopReason);
            Assert.Equal(1, result.Tick);
            Assert.InRange(result.Tick, 1, 3599);
            Assert.Equal(result.Tick, result.Frames.Count);
            Assert.Equal(result.Tick, result.Records.Count);
            Assert.Equal(result.Tick * 1_000_000L, result.Frames.Last().TimeUs);
            Assert.Equal(original, ReplayJson.Bytes(snapshot));
            Assert.Throws<NotSupportedException>(() => ((IList<ReplayFrame>)result.Frames).Clear());
            Assert.Throws<NotSupportedException>(() => session.InitialFrame.Events[0].Details.Clear());
            Assert.Equal("SESSION_NOT_FOUND", Assert.Throws<ScenarioFault>(() => session.Step("after", 1)).Code);
        }
        finally
        {
            output.WriteLine($"Replay-close rendezvous: worker={started.Task.Status}, "
                + $"boundary={boundary.Task.Status}, step={step.Status}.");
            release.Set();
            await session.CloseAsync();
            // Observe the worker even after a failed assertion, without masking that original failure.
            var error = await Record.ExceptionAsync(async () => { await step; });
            if (error is not null) output.WriteLine(error.ToString());
        }
    }

    [Fact]
    public void Input_then_manual_commands_are_owner_sorted_recorded_once_and_all_have_outcomes()
    {
        var input = CombatReplaySessionTests.Webs() with
        {
            Commands = [new(1, "red", new("a", "unsupported")), new(1, "blue", new("c", "unsupported"))],
        };
        var session = CombatReplaySession.Open(Shared.Data, input);
        session.Apply("red", 0, "red", [new("a", "deactivate", "med:0")]);
        session.Apply("blue", 1, "blue", [new("c", "unsupported")]);
        var step = session.Step("step", 2);
        var record = step.Records.Single();
        Assert.Equal(new[] { "blue/input", "blue/manual", "red/input", "red/manual" },
            record.Commands.Select(c => c.Owner + "/" + c.Source));
        Assert.Equal(new[] { 0, 1, 2, 3 }, record.Commands.Select(c => c.Order));
        var outcomes = step.Frames.Single().Events
            .Where(e => e.Kind is "commandApplied" or "commandRejected").ToArray();
        Assert.Equal(4, outcomes.Length);
        Assert.Equal(record.Commands.Select(c => c.CommandSeq).Order(),
            outcomes.Select(e => (long)e.Details["commandSeq"]!).Order());
    }

    [Fact]
    public void Projectile_birth_and_impact_inside_one_tick_have_geometry_and_never_reuse_ids()
    {
        var launcher = CombatReplaySessionTests.Fit(
            "[Kestrel, missiles]\n\n\nLight Missile Launcher I, Scourge Light Missile\n", true);
        var target = CombatReplaySessionTests.Fit("[Rifter, target]\n");
        var input = new ScenarioInput(17, 30, [new("a", "A", "#fff"), new("b", "B", "#000")],
            [new("missile-1", "a", "Launcher", launcher), new("target", "b", "Target", target)],
            Setup: "setup.place('target',[10,0,0],[0,0,0]);setup.lock('missile-1','target');"
                + "setup.setModuleTarget('missile-1','high:0','target');"
                + "setup.setModuleState('missile-1','high:0','active');");
        var session = CombatReplaySession.Open(Shared.Data, input);
        session.Step("all", 0, 30, 30000);
        var frames = session.Frames(0, 30).Frames;
        var events = frames.SelectMany(f => f.Events).ToArray();
        var births = events.Where(e => e.Kind == "spawned").ToArray();
        Assert.True(births.Length >= 2);
        var ids = births.Select(e => Assert.IsType<EntityInfo>(e.Details["entity"]).Id).ToArray();
        Assert.Equal(ids.Length, ids.Distinct().Count());
        Assert.DoesNotContain("missile-1", ids);
        Assert.Equal(ids.Order(), events.Where(e => e.Kind == "despawned")
            .Select(e => (string)e.Details["entityId"]!).Order());
        Assert.All(frames, f => Assert.Equal(2, f.Entities.Count));
        Assert.All(events.Where(e => e.Kind == "missileImpact"), e =>
        {
            using var json = JsonDocument.Parse(ReplayJson.Bytes(e));
            var output = json.RootElement;
            Assert.Equal(3, output.GetProperty("pos").GetArrayLength());
            Assert.True(output.GetProperty("applied").GetProperty("shield").GetDouble() >= 0);
        });
    }

    [Fact]
    public void Destroyed_hull_stops_repairs_and_incoming_and_outgoing_web_instances()
    {
        var weapon = CombatReplaySessionTests.Fit(
            "[Rifter, killer]\n\n\n125mm Gatling AutoCannon II, EMP S\n", true);
        var victim = CombatReplaySessionTests.Fit(
            "[Rifter, victim]\nSmall Armor Repairer II\n\nStasis Webifier II\n", true);
        var web = CombatReplaySessionTests.Fit("[Rifter, observer]\n\nStasis Webifier II\n", true);
        var input = new ScenarioInput(839, 10, [new("a", "A", "#fff"), new("b", "B", "#000")],
            [new("killer", "a", "Killer", weapon), new("victim", "b", "Victim", victim),
             new("observer", "a", "Observer", web)],
            [new(1, "a", new("killer", "activate", "high:0", "victim")),
             new(1, "a", new("observer", "activate", "med:0", "victim"))],
            Setup: "setup.place('victim',[500,0,0],[0,0,0]);setup.place('observer',[100,0,0],[0,0,0]);"
                + "setup.setFractions('victim',{shield:0,armor:0,hull:.00001});"
                + "setup.lock('killer','victim');setup.setModuleTarget('killer','high:0','victim');"
                + "setup.lock('observer','victim');setup.setModuleTarget('observer','med:0','victim');"
                + "setup.lock('victim','killer');setup.setModuleTarget('victim','med:0','killer');"
                + "setup.setModuleState('killer','high:0','active');setup.setModuleState('observer','med:0','active');"
                + "setup.setModuleState('victim','low:0','active');setup.setModuleState('victim','med:0','active');");
        var session = CombatReplaySession.Open(Shared.Data, input);
        Assert.Contains("\"kind\":\"destroyed\"", Encoding.UTF8.GetString(ReplayJson.Bytes(session.Observe("a"))));
        var result = session.Step("all", 0, 10, 30000);
        Assert.Equal("destroyed", result.Frames.Last().Entities.Single(e => e.Id == "victim").State);
        Assert.Empty(result.Frames.Last().ActiveEffects);
        Assert.All(result.Frames.Last().Entities.Single(e => e.Id == "victim").Modules,
            m => Assert.Equal("online", m.State));
        Assert.All(result.Frames, f => Assert.DoesNotContain(f.Events, e => e.Kind == "repair"));
        Assert.Contains(session.InitialFrame.Events, e => e.Kind == "effectEnded");
    }

    [Fact]
    public void Configured_station_routes_dock_resupply_and_undock_through_replay()
    {
        var fit = CombatReplaySessionTests.Fit("[Rifter, station]\nExpanded Cargohold II\n\n\n"
            + "200mm AutoCannon II, EMP S\n");
        var input = new ScenarioInput(17, 13, [new("red", "Red", "#c44")],
            [new("rifter", "red", "Rifter", fit)],
            [new(1, "red", new("rifter", "dock", Target: "jita")),
             new(2, "red", new("rifter", "resupply", TimeUs: 1_500_000, Quantity: 100)),
             new(12, "red", new("rifter", "undock"))],
            Stations: [new("jita", 5_000_000, 185, 10)]);
        var session = CombatReplaySession.Open(Shared.Data, input);
        var result = session.Step("station", 0, 13);
        var events = result.Frames.SelectMany(f => f.Events).ToArray();
        Assert.Contains(events, e => e.Kind == "docked" && e.TargetId == "jita");
        Assert.Contains(events, e => e.Kind == "resupplied" && e.TimeUs == 6_500_000
            && (double)e.Details["quantity"]! == 100);
        Assert.Contains(events, e => e.Kind == "undocked" && e.TargetId == "jita");
        Assert.Equal("undocked", result.Frames[^1].Stations!.Single().Ships["rifter"]);
        Assert.Equal(3, events.Count(e => e.Kind is "commandApplied" or "commandRejected"));
    }

    [Fact]
    public void Station_admission_rejects_unfitted_or_over_capacity_ammunition_and_ambiguous_ids()
    {
        var fit = CombatReplaySessionTests.Fit("[Rifter, station]\nExpanded Cargohold II\n\n\n"
            + "200mm AutoCannon II, EMP S");
        var input = new ScenarioInput(17, 13, [new("red", "Red", "#c44")],
            [new("rifter", "red", "Rifter", fit)]);
        var missing = input with { Stations = [new("jita", 5_000_000, 999_999, 1)] };
        Assert.Equal("INVALID_INPUT", Assert.Throws<ScenarioFault>(() =>
            CombatReplaySession.Open(Shared.Data, missing)).Code);
        var overCapacity = input with { Stations = [new("jita", 5_000_000, 185, long.MaxValue)] };
        Assert.Equal("INVALID_INPUT", Assert.Throws<ScenarioFault>(() =>
            CombatReplaySession.Open(Shared.Data, overCapacity)).Code);
        var collision = input with { Stations = [new("rifter", 5_000_000, 185, 10)] };
        Assert.Equal("stations", Assert.Throws<ScenarioFault>(() =>
            CombatReplaySession.Open(Shared.Data, collision)).Path);
        Assert.Equal("stations", Assert.Throws<ScenarioFault>(() =>
            CombatReplaySession.Open(Shared.Data, input with { Stations = [null!] })).Path);
    }

    [Fact]
    public void First_resupply_command_preserves_its_sequence_when_rejected()
    {
        var fit = CombatReplaySessionTests.Fit("[Rifter, station]\nExpanded Cargohold II\n\n\n"
            + "200mm AutoCannon II, EMP S");
        var input = new ScenarioInput(17, 2, [new("red", "Red", "#c44")],
            [new("rifter", "red", "Rifter", fit)],
            [new(1, "red", new("rifter", "resupply", Quantity: 1))],
            Stations: [new("jita", 5_000_000, 185, 10)]);
        var result = CombatReplaySession.Open(Shared.Data, input).Step("resupply", 0, 2);
        Assert.Contains(result.Frames.SelectMany(f => f.Events), e => e.Kind == "commandRejected");
    }
}
