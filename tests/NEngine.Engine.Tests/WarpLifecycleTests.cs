using NEngine.Host.CombatReplay;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class WarpLifecycleTests
{
    private static void Advance(CombatReplaySession session, int tick)
    {
        while (session.Tick < tick) session.Step("step-" + session.Tick, session.Revision, budgetMs: 1);
    }
    private static ReplayEvent[] Events(CombatReplaySession session) =>
        session.Frames(1, session.Tick).Frames.SelectMany(f => f.Events).ToArray();

    [Theory, InlineData(2_050_000, true), InlineData(4_200_000, false)]
    public async Task Source_damage_cancels_preparation_but_cannot_kill_a_departed_ship(long shotUs, bool dies)
    {
        var fit = CombatReplaySessionTests.Fit("[Rifter, source]\n");
        var gun = CombatReplaySessionTests.Fit("[Rifter, killer]\n\n\n125mm Gatling AutoCannon II, EMP S\n");
        var input = new ScenarioInput(17, 30, [new("red", "Red", "#fff"), new("blue", "Blue", "#00f")],
            [new("alpha", "red", "A", fit), new("beacon", "red", "B", fit),
                new("killer", "blue", "K", gun)], Commands: [
                new(1, "red", new("alpha", "warpTo", Target: "beacon", TimeUs: 1_000_000)),
                new((int)((shotUs + 999_999) / 1_000_000), "blue",
                    new("killer", "activate", "high:0", "alpha", TimeUs: shotUs))],
            Setup: "setup.place('beacon',[500000,0,0],[0,0,0]);setup.place('killer',[500,0,0],[0,0,0]);"
                + "setup.setFractions('alpha',{shield:0,armor:0,hull:.00001});setup.lock('killer','alpha');");
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            Advance(session, 30);
            var events = Events(session);
            Assert.Single(events, e => e.Kind == "warpRequested");
            Assert.DoesNotContain(events, e => e.Kind == "warpFailed");
            if (dies)
            {
                var destroyed = Assert.Single(events, e => e.Kind == "destroyed" && e.TargetId == "alpha");
                Assert.Equal(shotUs, destroyed.TimeUs);
                var cancelled = Assert.Single(events, e => e.Kind == "warpCancelled");
                Assert.Equal(destroyed.TimeUs, cancelled.TimeUs);
                Assert.Equal(("alpha", "beacon"), (cancelled.SourceId, cancelled.TargetId));
                Assert.DoesNotContain(events, e => e.Kind is "warpPaid" or "warpDeparted" or "warpArrived");
            }
            else
            {
                Assert.DoesNotContain(events, e => e.Kind is "destroyed" or "warpCancelled");
                Assert.Equal(shotUs, Assert.Single(events, e => e.Kind == "warpDeparted").TimeUs);
                Assert.Single(events, e => e.Kind == "warpPaid");
                Assert.Single(events, e => e.Kind == "warpArrived");
            }
            using var replay = new ReplayTestFile(); session.Export(replay.Path); replay.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Departure_ends_source_and_target_cycles_and_relock_alone_cannot_restart_them()
    {
        var fit = CombatReplaySessionTests.Fit("[Raven, lifecycle]\n\nTarget Painter II\n\n"
            + "125mm Gatling AutoCannon II, EMP S\n");
        var input = new ScenarioInput(17, 110, [new("red", "Red", "#fff")],
            [new("alpha", "red", "A", fit), new("partner", "red", "P", fit),
                new("beacon", "red", "B", CombatReplaySessionTests.Fit("[Rifter, beacon]\n")),
                new("home", "red", "H", CombatReplaySessionTests.Fit("[Rifter, home]\n"))],
            Commands: [new(1, "red", new("alpha", "warpTo", Target: "beacon", TimeUs: 1_000_000))],
            Setup: "setup.place('beacon',[200000,0,0],[0,0,0]);setup.place('partner',[1000,0,0],[0,0,0]);"
                + "setup.place('home',[2000,0,0],[0,0,0]);"
                + string.Concat(new[] { ("alpha", "partner"), ("partner", "alpha") }.Select(pair =>
                    $"setup.lock('{pair.Item1}','{pair.Item2}');"
                    + string.Concat(new[] { "med:0", "high:0" }.Select(slot =>
                        $"setup.setModuleTarget('{pair.Item1}','{slot}','{pair.Item2}');"
                        + $"setup.setModuleState('{pair.Item1}','{slot}','active');")))));
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            Assert.Equal(2, session.InitialFrame.ActiveEffects.Count);
            Advance(session, 45);
            var departure = Events(session).Single(e => e.Kind == "warpDeparted").TimeUs;
            Assert.Single(Events(session), e => e.Kind == "warpArrived");
            var after = session.Frames((int)(departure / 1_000_000) + 1, 45).Frames;
            Assert.All(after, frame => Assert.Empty(frame.ActiveEffects));
            Assert.All(after.SelectMany(f => f.Entities).SelectMany(e => e.Modules), module =>
            { Assert.False(module.Cycling); Assert.False(module.DesiredActive); });
            Assert.DoesNotContain(Events(session), e => e.Kind == "activated" && e.TimeUs >= departure);
            // Return within range of the same fitted effect bindings; C1-C8 effects cannot retarget.
            session.Apply("return", session.Revision, "red", [new("alpha", "warpTo", Target: "home")]);
            Advance(session, 80);
            Assert.Equal(2, Events(session).Count(e => e.Kind == "warpArrived"));
            session.Apply("relock", session.Revision, "red", [new("alpha", "lock", Target: "partner"),
                new("partner", "lock", Target: "alpha")]);
            Advance(session, 100);
            Assert.All(session.Frames(100, 100).Frames.Single().Entities.Where(e => e.Id is "alpha" or "partner"),
                ship => Assert.Single(ship.Locks!));
            Assert.DoesNotContain(Events(session), e => e.Kind == "activated" && e.TimeUs >= departure);
            session.Apply("reactivate", session.Revision, "red", [
                new("alpha", "activate", "med:0", "partner"), new("alpha", "activate", "high:0", "partner"),
                new("partner", "activate", "med:0", "alpha"), new("partner", "activate", "high:0", "alpha")]);
            Advance(session, 101);
            Assert.True(Events(session).Count(e => e.Kind == "activated" && e.TimeUs >= 100_000_000) == 4,
                string.Join("\n", Events(session).Where(e => e.TimeUs >= 100_000_000).Select(e =>
                    $"{e.TimeUs} {e.Kind} {e.SourceId}/{e.Module}->{e.TargetId} "
                    + string.Join(",", e.Details.Select(p => $"{p.Key}={p.Value}")))));
            Assert.Equal(2, session.Frames(101, 101).Frames.Single().ActiveEffects.Count);
            using var replay = new ReplayTestFile(); session.Export(replay.Path); replay.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Departure_ends_hostile_drone_task_without_destroying_carried_bay_members()
    {
        var fit = CombatReplaySessionTests.Fit("[Vexor, drones]\n\n\n\nHobgoblin II x1\n");
        var input = new ScenarioInput(17, 45, [new("red", "Red", "#fff"), new("blue", "Blue", "#00f")],
            [new("alpha", "red", "A", fit), new("hostile", "blue", "H", fit),
                new("beacon", "red", "B", CombatReplaySessionTests.Fit("[Rifter, beacon]\n"))],
            Commands: [new(1, "red", new("alpha", "warpTo", Target: "beacon", TimeUs: 1_000_000))],
            Setup: "setup.place('beacon',[500000,0,0],[0,0,0]);setup.place('hostile',[1000,0,0],[0,0,0]);"
                + "setup.lock('hostile','alpha');setup.setDroneState('hostile','drone:0',1);"
                + "setup.setDroneTarget('hostile','drone:0','alpha');");
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            var bay = session.InitialFrame.Entities.Single(e => e.Id == "alpha").DroneGroups!.Single();
            Assert.Equal("inBay", bay.Status);
            Advance(session, 45);
            var frame = session.Frames(45, 45).Frames.Single();
            var carried = frame.Entities.Single(e => e.Id == "alpha").DroneGroups!.Single();
            Assert.Equal(bay.Members.Single().Id, carried.Members.Single().Id);
            Assert.Equal("inBay", carried.Status);
            Assert.Equal(0, carried.OccupiedActive);
            Assert.Equal(bay.OccupiedBandwidth, carried.OccupiedBandwidth);
            Assert.Equal(bay.ActiveLimit, carried.ActiveLimit);
            Assert.Equal(bay.BandwidthLimit, carried.BandwidthLimit);
            var hostile = frame.Entities.Single(e => e.Id == "hostile").DroneGroups!.Single();
            Assert.Null(hostile.TargetId);
            var events = Events(session);
            var departure = events.Single(e => e.Kind == "warpDeparted").TimeUs;
            Assert.Contains(events, e => e.SourceId == hostile.Members.Single().Id
                && e.Kind == "activated" && e.TimeUs < departure);
            Assert.Contains(events, e => e.Kind == "lockLost" && e.TimeUs == departure
                && Equals(e.Details["reason"], "TARGET_UNAVAILABLE"));
            Assert.DoesNotContain(events, e => e.SourceId == hostile.Members.Single().Id
                && e.Kind == "activated" && e.TimeUs >= departure);
            Assert.Single(events, e => e.Kind == "warpArrived");
            using var replay = new ReplayTestFile(); session.Export(replay.Path); replay.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Theory, InlineData(999_999), InlineData(1_000_000), InlineData(1_000_001), InlineData(2_000_000)]
    public async Task Live_drone_launch_at_request_or_during_preparation_prevents_departure(long launchUs)
    {
        var fit = CombatReplaySessionTests.Fit("[Vexor, bay]\nHobgoblin II x1\n");
        var input = new ScenarioInput(17, 45, [new("red", "Red", "#fff")],
            [new("alpha", "red", "A", fit),
                new("beacon", "red", "B", CombatReplaySessionTests.Fit("[Rifter, beacon]\n"))],
            Commands: [new(1, "red", new("alpha", "warpTo", Target: "beacon", TimeUs: 1_000_000)),
                new((int)((launchUs + 999_999) / 1_000_000), "red",
                    new("alpha", "droneLaunch", "drone:0", TimeUs: launchUs))],
            Setup: "setup.place('beacon',[500000,0,0],[0,0,0]);");
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            Advance(session, 45);
            var events = Events(session);
            Assert.Contains(events, e => e.Kind == "commandApplied" && e.TimeUs == launchUs
                && e.Module == "drone:0");
            Assert.Contains(events, e => e.Kind is "warpFailed" or "commandRejected"
                && Equals(e.Details["reason"], "UNSUPPORTED_MECHANISM"));
            Assert.DoesNotContain(events, e => e.Kind is "warpPaid" or "warpDeparted" or "warpArrived");
            var bay = session.Frames(45, 45).Frames.Single().Entities.Single(e => e.Id == "alpha").DroneGroups!;
            Assert.Equal("deployed", Assert.Single(bay).Status);
            using var replay = new ReplayTestFile(); session.Export(replay.Path); replay.Verify();
        }
        finally { await session.CloseAsync(); }
    }
}
