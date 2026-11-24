using NEngine.Host.CombatReplay;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Space;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class DelayedDisplacementTests
{
    private const long Start = 250_000;
    private const long Due = 2_500_000;
    private static readonly Vec3 Offset = new(1_000, -250, 125);
    private static ReplayCommand Move => new("a", "displaceAfter", TimeUs: Start)
        { Displacement = new DisplacementRequest(Offset, Due - Start) };
    private static ReplayCommand ReportedMove => Move with
        { Displacement = Move.Displacement!.Value with { ReportCompletion = true } };
    private static ScenarioInput Input(params ScenarioCommand[] commands) => new(839, 4,
        [new("red", "Red", "#f00"), new("blue", "Blue", "#00f")],
        [new("a", "red", "A", CombatReplaySessionTests.Fit("[Rifter, sandbox]\n"))], commands,
        Setup: "setup.place('a',[10,20,30],[100,0,0]);");

    [Fact]
    public void Space_moves_once_at_the_due_microsecond_and_restores_a_pending_move()
    {
        var input = Input(new ScenarioCommand(1, "red", Move));
        var setup = ScenarioAdmission.Compile(Shared.Data, new(Shared.Data), input,
            new ScenarioBuilder(input).State, null);
        var actual = new ReplayWorld(setup);
        var control = new ReplayWorld(setup);
        actual.Submit(new(0, "red", "input", 0, Move));
        actual.World.AdvanceTo(1_000_000);
        var saved = actual.Kernel.Capture();
        actual.AdvanceTo(Due - 1);
        control.AdvanceTo(Due - 1);
        var ship = setup.Combat.Definition.Ship(0);
        SpaceRow Body(Simulation sim) => sim.Api<SpaceApi>(EveModules.Id(EveModule.Space)).Read(ship);
        Assert.Equal(Body(control.Kernel), Body(actual.Kernel));

        actual.AdvanceTo(Due);
        control.AdvanceTo(Due);
        var baseline = Body(control.Kernel);
        Assert.NotEqual(new Vec3(10, 20, 30), baseline.Position);
        Assert.Equal(baseline with { Position = baseline.Position + Offset }, Body(actual.Kernel));
        Assert.Equal(control.Kernel.Footprint(), actual.Kernel.Footprint());

        actual.AdvanceTo(4_000_000);
        var expected = actual.StateHash();
        actual.Kernel.Restore(saved);
        actual.AdvanceTo(4_000_000);
        Assert.Equal(expected, actual.StateHash());
        var fork = new Simulation(setup.Combat.Simulation);
        fork.Restore(saved);
        fork.AdvanceTo(4_000_000);
        Assert.Equal(expected, fork.StateHash());
    }

    [Fact]
    public async Task Destroyed_ship_is_not_moved_by_its_pending_command()
    {
        var weapon = CombatReplaySessionTests.Fit("[Rifter, killer]\n\n\n125mm Gatling AutoCannon II, EMP S\n", true);
        var input = Input(new(1, "red", ReportedMove), new(2, "blue", new("k", "activate", "high:0", "a", 1_000_001)));
        input = input with
        {
            Ships = [.. input.Ships, new("k", "blue", "K", weapon)],
            Setup = "setup.place('a',[500,0,0],[0,0,0]);setup.setFractions('a',{shield:0,armor:0,hull:.00001});"
                + "setup.lock('k','a');setup.setModuleState('k','high:0','online');",
        };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            var frames = session.Step("all", 0, 4, 30_000).Frames;
            var destroyed = Assert.Single(frames.SelectMany(f => f.Events), e => e.Kind == "destroyed");
            Assert.InRange(destroyed.TimeUs, Start + 1, Due - 1);
            Assert.DoesNotContain(frames.SelectMany(f => f.Events), e => e.Kind == "displacementCompleted");
            var victim = frames.Last().Entities.Single(e => e.Id == "a");
            Assert.Equal("destroyed", victim.State);
            Assert.Equal(new double[] { 500, 0, 0 }, victim.Pos);
        }
        finally { await session.CloseAsync(); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Export_verifies_pending_and_completed_moves_and_rejects_forged_input(bool report)
    {
        var move = report ? ReportedMove : Move;
        var session = CombatReplaySession.Open(Shared.Data,
            Input(new(1, "red", move), new(1, "red", Move), new(1, "red", move)));
        try
        {
            session.Apply("manual", 0, "red", [Move]);
            var pending = session.Step("pending", 1, 1, 30_000);
            var first = Assert.Single(pending.Frames);
            Assert.Equal(3, first.Events.Count(e => e.Kind == "commandApplied" && e.TimeUs == Start));
            Assert.Single(first.Events, e => e.Kind == "commandRejected");
            Assert.DoesNotContain(first.Events, e => e.Kind == "displacementCompleted");
            using var file = new ReplayTestFile();
            session.Export(file.Path);
            file.Verify();
            var frames = session.Step("finish", pending.Revision, 3, 30_000).Frames;
            var completed = frames.SelectMany(f => f.Events).Where(e => e.Kind == "displacementCompleted");
            Assert.Equal(report ? [(Due, "a", 0L), (Due, "a", 2L)] : [],
                completed.Select(e => (e.TimeUs, e.SourceId, (long)e.Details["commandSeq"]!)));
            Assert.All(completed, e => { Assert.Null(e.TargetId); Assert.Null(e.Module); });
            Assert.Equal(-730, frames[1].Entities.Single().Pos[1]);
            Assert.Equal(-730, frames[2].Entities.Single().Pos[1]);
            session.Export(file.Path);
            file.Verify();
            var lines = file.Read();
            var wireEvents = lines[4]["frame"]!["events"]!.AsArray()
                .Where(e => e!["kind"]!.GetValue<string>() == "displacementCompleted");
            Assert.Equal(report ? [0L, 2L] : [], wireEvents.Select(e => e!["commandSeq"]!.GetValue<long>()));
            Assert.All(wireEvents, e => Assert.False(e!.AsObject().ContainsKey("details")));
            var displacement = lines[2]["record"]!["commands"]![0]!["command"]!["displacement"]!;
            Assert.Equal(report ? true : (bool?)null, displacement["reportCompletion"]?.GetValue<bool>());
            displacement["delayUs"] = 1;
            file.Write(lines);
            Assert.Equal("record.commands", ReplayVerifier.Verify(Shared.Data, file.Path).Path);
        }
        finally { await session.CloseAsync(); }
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(1, -1)]
    [InlineData(double.NaN, 1)]
    [InlineData(double.PositiveInfinity, 1)]
    public void Rejects_invalid_authored_payload(double x, long delayUs)
    {
        var input = Input(new ScenarioCommand(1, "red", Move with { Displacement = new(new(x, 0, 0), delayUs) }));
        var fault = Assert.Throws<ScenarioFault>(() => CombatReplaySession.Open(Shared.Data, input));
        Assert.Equal("INVALID_INPUT", fault.Code);
        Assert.Equal("commands/0/command/displacement", fault.Path);
    }
}
