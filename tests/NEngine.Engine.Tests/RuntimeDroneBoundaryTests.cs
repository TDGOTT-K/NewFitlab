using NEngine.Host.CombatReplay;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class RuntimeDroneBoundaryTests
{
    private static ScenarioInput Input(string drones = "Hobgoblin II x2") => new(17, 3,
        [new("red", "Red", "#fff")],
        [new("a", "red", "A", CombatReplaySessionTests.Fit("[Tristan, bay]\n" + drones))]);

    [Theory]
    [InlineData("Mining Drone I"), InlineData("Hornet EC-300"), InlineData("Salvage Drone I")]
    public async Task Inactive_utility_drones_do_not_enter_the_combat_roster(string drone)
    {
        var input = Input(drone + " x1\nHobgoblin II x2");
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            var group = Assert.Single(Assert.Single(session.InitialFrame.Entities).DroneGroups!);
            Assert.Equal("drone:1", group.Path);
            Assert.Equal(2, group.Members.Count);
            session.Apply("launch", 0, "red", [new("a", "droneLaunch", "drone:0")]);
            var frame = Assert.Single(session.Step("step", 1).Frames);
            Assert.Contains(frame.Events, e => e.Kind == "commandRejected"
                && (string?)e.Details["reason"] == "UNSUPPORTED_MECHANISM");
            using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
        }
        finally { await session.CloseAsync(); }
        var error = Assert.Throws<ScenarioFault>(() => CombatReplaySession.Open(Shared.Data, input with
            { Setup = "setup.setDroneState('a','drone:0',1);" }));
        Assert.Equal("UNSUPPORTED_MECHANISM", error.Code);
    }

    [Theory]
    [InlineData(false), InlineData(true)]
    public async Task Oversized_group_bursts_have_outcomes_and_do_not_poison_later_ticks(bool manual)
    {
        var commands = Enumerable.Range(0, 256).Select(_ =>
            new ReplayCommand("a", "droneLaunch", "drone:0")).ToArray();
        var input = Input() with { Commands = manual ? null
            : commands.Select(c => new ScenarioCommand(1, "red", c)).ToArray() };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            if (manual) session.Apply("burst", 0, "red", commands);
            var frame = Assert.Single(session.Step("burst-step", session.Revision).Frames);
            Assert.Equal(256, session.Frames(1, 1).Records.Single()!.Commands.Count);
            Assert.Equal(128, frame.Events.Count(e => e.Kind == "commandRejected"
                && (string?)e.Details["reason"] == "COMMAND_LIMIT"));
            Assert.Equal(2, frame.Events.Count(e => e.Kind == "commandApplied"));
            Assert.Equal(254, frame.Events.Count(e => e.Kind == "commandRejected"
                && (string?)e.Details["reason"] == "DRONE_ALREADY_DEPLOYED"));
            session.Apply("recall", session.Revision, "red", [new("a", "droneReturnToBay", "drone:0")]);
            frame = Assert.Single(session.Step("later", session.Revision).Frames);
            Assert.Equal(2, frame.Events.Count(e => e.Kind == "commandApplied"));
            using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Full_batches_preserve_capacity_for_carried_lock_deadlines_and_runtime_events()
    {
        var input = Input() with { DurationSeconds = 8,
            Ships = [Input().Ships[0], new("b", "red", "B", CombatReplaySessionTests.Fit("[Rifter, target]\n"))],
            Setup = "setup.place('b',[1000,0,0],[0,0,0]);setup.lock('a','b');" };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            session.Apply("launch", 0, "red", [new("a", "droneLaunch", "drone:0")]);
            session.Step("initial", session.Revision);
            for (var tick = 2; tick <= 8; tick++)
            {
                var time = tick % 2 == 0 ? tick * 1000000L - 1 : (tick - 1) * 1000000L + 1;
                var commands = Enumerable.Range(0, 128).Select(_ =>
                    new ReplayCommand("a", "droneEngage", "drone:0", "b", time)).ToArray();
                session.Apply("apply" + tick, session.Revision, "red", commands);
                var frame = Assert.Single(session.Step("step" + tick, session.Revision).Frames);
                Assert.Equal(256, frame.Events.Count(e => e.Kind == "commandApplied"));
                Assert.DoesNotContain(frame.Events, e => e.Kind == "commandRejected");
            }
            using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
        }
        finally { await session.CloseAsync(); }
    }
}
