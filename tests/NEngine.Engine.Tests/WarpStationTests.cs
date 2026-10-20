using NEngine.Host.CombatReplay;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class WarpStationTests
{
    [Theory, InlineData(2_000_001), InlineData(2_050_000)]
    public async Task Docking_replaces_preparation_without_failure_or_resuming_after_undock(long dockUs)
    {
        var fit = CombatReplaySessionTests.Fit("[Rifter, station]\n\n\n200mm AutoCannon II, EMP S\n");
        var input = new ScenarioInput(17, 31, [new("red", "Red", "#f00")],
            [new("alpha", "red", "A", fit), new("beacon", "red", "B", fit)],
            Stations: [new("station", 5_000_000, 185)], Commands: [
                new(1, "red", new("alpha", "warpTo", Target: "beacon", TimeUs: 1_000_000)),
                new(3, "red", new("alpha", "dock", Target: "station", TimeUs: dockUs)),
                new(13, "red", new("alpha", "undock", TimeUs: 13_000_000))],
            Setup: "setup.place('beacon',[500000,0,0],[0,0,0]);");
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            while (session.Tick < 30) session.Step("step-" + session.Tick, session.Revision, budgetMs: 1);
            var frames = session.Frames(1, 30).Frames;
            var events = frames.SelectMany(f => f.Events).ToArray();
            Assert.Single(events, e => e.Kind == "warpRequested");
            var cancelled = Assert.Single(events, e => e.Kind == "warpCancelled");
            Assert.Equal(dockUs, cancelled.TimeUs);
            Assert.Equal("beacon", cancelled.TargetId);
            Assert.Single(events, e => e.Kind == "docked" && e.TimeUs == dockUs);
            Assert.Single(events, e => e.Kind == "undocked" && e.TimeUs == 13_000_000);
            Assert.DoesNotContain(events, e => e.Kind is "warpFailed" or "warpPaid" or "warpDeparted" or "warpArrived");
            var ship = frames.Last().Entities.Single(e => e.Id == "alpha");
            Assert.Equal("alive", ship.State);
            Assert.Equal("stop", ship.Nav!.Mode);
            Assert.All(ship.Vel, v => Assert.Equal(0, v));
            using var replay = new ReplayTestFile(); session.Export(replay.Path); replay.Verify();
        }
        finally { await session.CloseAsync(); }
    }
}
