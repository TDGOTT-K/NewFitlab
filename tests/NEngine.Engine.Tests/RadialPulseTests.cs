using System.Text.Json;
using NEngine.Host.CombatReplay;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Admission;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class RadialPulseTests
{
    private const long At = 500_000;
    private static ReplayCommand Pulse => new("source", "radialPulse", TimeUs: At)
        { RadialPulse = new(1000, 50) };
    private const long Due = 2_500_000;
    private static ReplayCommand DelayedPulse => new("source", "radialPulseAfter", TimeUs: At)
        { RadialPulseAfter = new(new(1000, 200, -300), Due - At, 100, 50) };

    private static ScenarioInput Input(params ScenarioCommand[] commands)
    {
        var fit = CombatReplaySessionTests.Fit("[Rifter, sandbox]\n");
        return new(1002, 2, [new("red", "Red", "#f00"), new("blue", "Blue", "#00f")],
            [new("source", "red", "Source", fit), new("inside", "blue", "Inside", fit),
                new("outside", "blue", "Outside", fit), new("edge", "red", "Edge", fit)], commands,
            Setup: """
                setup.place('source',[0,0,0],[200,0,0]);
                setup.place('edge',[0,0,1000],[200,0,0]);
                setup.place('inside',[1010,0,0],[0,0,0]);
                setup.place('outside',[-999,0,0],[0,0,0]);
                """);
    }

    [Fact]
    public async Task Samples_moving_source_and_resolves_inclusive_hits_in_ship_order()
    {
        var session = CombatReplaySession.Open(Shared.Data, Input(new ScenarioCommand(1, "red", Pulse)));
        try
        {
            Assert.True(session.Apply("manual", 0, "red", [Pulse]).Accepted);
            var frames = session.Step("step", session.Revision, 2, 30_000).Frames;
            var hits = frames[0].Events.Where(e => e.Kind == "radialPulseHit").ToArray();
            Assert.Equal(new[] { "edge", "inside" }, hits.Select(e => e.TargetId));
            Assert.All(hits, hit =>
            {
                Assert.Equal("source", hit.SourceId);
                Assert.Equal(At, hit.TimeUs);
                var damage = JsonSerializer.SerializeToElement(hit.Details["damage"]);
                Assert.Equal(50, damage.GetProperty("th").GetDouble());
                var applied = JsonSerializer.SerializeToElement(hit.Details["applied"]);
                Assert.Equal(40, applied.GetProperty("shield").GetDouble());
                Assert.Equal(0, applied.GetProperty("armor").GetDouble());
                Assert.Equal(0, applied.GetProperty("hull").GetDouble());
            });
            Assert.Equal("UNSUPPORTED_MECHANISM",
                Assert.Single(frames[0].Events, e => e.Kind == "commandRejected").Details["reason"]);
            Assert.DoesNotContain(frames[1].Events, e => e.Kind == "radialPulseHit");
            using var file = new ReplayTestFile();
            session.Export(file.Path);
            file.Verify();
            var lines = file.Read();
            lines[2]["record"]!["commands"]![0]!["command"]!["radialPulse"]!["thermalDamage"] = 51;
            file.Write(lines);
            Assert.Equal("record.commands", ReplayVerifier.Verify(Shared.Data, file.Path).Path);
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Same_time_pulses_share_the_existing_command_budget()
    {
        const int limit = CombatAdmission.ReplayCommandSeedLimit;
        var pulse = Pulse with { RadialPulse = new(10_000, 1) };
        var commands = Enumerable.Repeat(new ScenarioCommand(1, "red", pulse), limit + 1).ToArray();
        var session = CombatReplaySession.Open(Shared.Data, Input(commands));
        try
        {
            var events = Assert.Single(session.Step("step", 0).Frames).Events;
            Assert.Equal(limit * 3, events.Count(e => e.Kind == "radialPulseHit"));
            Assert.Equal("COMMAND_LIMIT",
                Assert.Single(events, e => e.Kind == "commandRejected").Details["reason"]);
        }
        finally { await session.CloseAsync(); }
    }

    [Theory]
    [InlineData(0, 50)]
    [InlineData(double.PositiveInfinity, 50)]
    [InlineData(1000, -1)]
    [InlineData(1000, double.NaN)]
    public void Rejects_invalid_authored_payload(double radius, double damage)
    {
        var command = Pulse with { RadialPulse = new(radius, damage) };
        var input = Input(new ScenarioCommand(1, "red", command));
        var fault = Assert.Throws<ScenarioFault>(() => CombatReplaySession.Open(Shared.Data, input));
        Assert.Equal("INVALID_INPUT", fault.Code);
        Assert.Equal("commands/0/command/radialPulse", fault.Path);
    }

    [Fact]
    public async Task Destroyed_ships_cannot_emit_or_receive_later_pulses()
    {
        var lethal = Pulse with { RadialPulse = new(1000, 10_000) };
        var deadSource = Pulse with { Ship = "inside", TimeUs = At + 1 };
        var followUp = Pulse with { TimeUs = At + 2, RadialPulse = new(10_000, 1) };
        var session = CombatReplaySession.Open(Shared.Data,
            Input(new(1, "red", lethal), new(1, "blue", deadSource), new(1, "red", followUp)));
        try
        {
            var events = Assert.Single(session.Step("step", 0).Frames).Events;
            var rejected = Assert.Single(events, e => e.Kind == "commandRejected");
            Assert.Equal("ENTITY_NOT_IN_SPACE", rejected.Details["reason"]);
            Assert.Equal("inside", rejected.SourceId);
            var hit = Assert.Single(events, e => e.Kind == "radialPulseHit" && e.TimeUs == At + 2);
            Assert.Equal("outside", hit.TargetId);
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Fixed_point_pulse_samples_due_positions_after_displacement_and_replays()
    {
        var move = new ReplayCommand("inside", "displaceAfter", TimeUs: At)
            { Displacement = new(new(-101, 0, 0), Due - At) };
        var input = Input(new(1, "red", DelayedPulse), new(1, "blue", move)) with
        {
            DurationSeconds = 4,
            Setup = """
                setup.place('source',[1100,200,-300],[0,0,0]);
                setup.place('edge',[900,200,-300],[0,0,0]);
                setup.place('inside',[1101,200,-300],[0,0,0]);
                setup.place('outside',[1000,200,-300],[200,0,0]);
                """,
        };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            Assert.True(session.Apply("manual", 0, "red", [DelayedPulse]).Accepted);
            var pending = session.Step("pending", session.Revision, 2, 30_000).Frames;
            Assert.Single(pending[0].Events,
                e => e.Kind == "commandApplied" && e.SourceId == "source" && e.TimeUs == At);
            Assert.Equal("UNSUPPORTED_MECHANISM",
                Assert.Single(pending[0].Events, e => e.Kind == "commandRejected").Details["reason"]);
            Assert.All(pending, frame =>
            {
                Assert.DoesNotContain(frame.Events, e => e.Kind == "radialPulseHit");
                Assert.Equal(session.InitialFrame.Entities.Select(e => e.Hp![0]), frame.Entities.Select(e => e.Hp![0]));
            });
            using var file = new ReplayTestFile();
            session.Export(file.Path);
            file.Verify();
            var frames = session.Step("due", session.Revision, 2, 30_000).Frames;
            var hits = frames[0].Events.Where(e => e.Kind == "radialPulseHit").ToArray();
            Assert.Equal(new[] { "edge", "inside", "source" }, hits.Select(e => e.TargetId));
            Assert.All(hits, hit =>
            {
                Assert.Equal("source", hit.SourceId);
                Assert.Equal(Due, hit.TimeUs);
                var applied = JsonSerializer.SerializeToElement(hit.Details["applied"]);
                Assert.Equal(40, applied.GetProperty("shield").GetDouble());
            });
            Assert.DoesNotContain(frames[1].Events, e => e.Kind == "radialPulseHit");
            session.Export(file.Path);
            file.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public void Rejects_second_delayed_pulse_even_on_another_tick()
    {
        var input = Input(new(1, "red", DelayedPulse), new(2, "red", DelayedPulse));
        var fault = Assert.Throws<ScenarioFault>(() => CombatReplaySession.Open(Shared.Data, input));
        Assert.Equal("INVALID_INPUT", fault.Code);
        Assert.Equal("commands/1/command/radialPulseAfter", fault.Path);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, -1)]
    [InlineData(double.NaN, 1)]
    public void Rejects_invalid_delayed_geometry(double x, long delayUs)
    {
        var request = new DelayedRadialPulseRequest(new(x, 200, -300), delayUs, 100, 50);
        var input = Input(new ScenarioCommand(1, "red", DelayedPulse with { RadialPulseAfter = request }));
        var fault = Assert.Throws<ScenarioFault>(() => CombatReplaySession.Open(Shared.Data, input));
        Assert.Equal("INVALID_INPUT", fault.Code);
        Assert.Equal("commands/0/command/radialPulseAfter", fault.Path);
    }
}
