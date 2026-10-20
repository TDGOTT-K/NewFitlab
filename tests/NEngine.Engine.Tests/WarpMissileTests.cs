using NEngine.Host.CombatReplay;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class WarpMissileTests
{
    [Theory, InlineData(true), InlineData(false)]
    public async Task Airborne_missile_loses_warping_target_but_does_not_require_its_source_to_stay(bool targetLeaves)
    {
        var launcher = CombatReplaySessionTests.Fit(
            "[Kestrel, launcher]\n\n\nLight Missile Launcher I, Scourge Light Missile\n");
        var target = CombatReplaySessionTests.Fit("[Rifter, target]\n");
        var leaving = targetLeaves ? "victim" : "launcher";
        var input = new ScenarioInput(17, 30, [new("red", "Red", "#fff")],
            [new("launcher", "red", "L", launcher), new("victim", "red", "V", target),
                new("beacon", "red", "B", target)],
            Commands: [new(1, "red", new(leaving, "warpTo", Target: "beacon", TimeUs: 1_000_000))],
            Setup: "setup.place('victim',[20000,0,0],[0,0,0]);setup.place('beacon',[500000,0,0],[0,0,0]);"
                + $"setup.place('{leaving}',[{(targetLeaves ? 20000 : 0)},0,0],[400,0,0]);"
                + "setup.lock('launcher','victim');setup.setModuleTarget('launcher','high:0','victim');"
                + "setup.setModuleState('launcher','high:0','active');");
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            Assert.Contains(session.InitialFrame.Events, e => e.Kind == "missileLaunched");
            while (session.Tick < 30) session.Step("step-" + session.Tick, session.Revision, budgetMs: 1);
            var events = session.Frames(1, 30).Frames.SelectMany(f => f.Events).ToArray();
            var departure = events.Single(e => e.Kind == "warpDeparted").TimeUs;
            Assert.InRange(departure, 1_000_000, 3_000_000);
            if (targetLeaves)
            {
                Assert.DoesNotContain(events, e => e.Kind == "missileImpact");
                Assert.Contains(events, e => e.Kind == "despawned" && e.TimeUs > departure
                    && e.TimeUs <= departure + 1_000_000);
            }
            else
            {
                // Frozen53ac Simulation.ResolveDamage loses unavailable targets, not detached launch sources.
                Assert.Contains(events, e => e.Kind == "missileImpact" && e.TimeUs > departure);
            }
            Assert.Single(events, e => e.Kind == "warpArrived");
            using var replay = new ReplayTestFile(); session.Export(replay.Path); replay.Verify();
        }
        finally { await session.CloseAsync(); }
    }
}
