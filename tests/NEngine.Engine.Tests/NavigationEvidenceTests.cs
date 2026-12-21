using NEngine.Check;
using NEngine.Host;
using NEngine.Host.CombatReplay;
using NEngine.Kernel.Admission;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Space;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection<MotionAllocationCollection>]
public sealed class NavigationEvidenceTests
{
    private static string Root => Path.GetFullPath("../../../../..", AppContext.BaseDirectory);

    [Theory]
    [InlineData("combat-navigation-orbit")]
    [InlineData("combat-navigation-orbit-moving")]
    [InlineData("combat-navigation-keep-outside")]
    [InlineData("combat-navigation-keep-inside-moving")]
    public void Captured_motion_matches_and_a_changed_range_cannot_pass(string id)
    {
        var c = CombatCase.Read(Path.Combine(Root, "cases/combat", id + ".json"));
        var judge = new Comparer(Shared.Data, CaseFiles.ReadTolerance(Root), []);
        var reference = CaseFiles.ReadReference(Root, "legacy", id)!;
        var output = CombatCaseRunner.Run(c, Shared.Data);
        Assert.Equal(144, output.Count);
        Assert.Empty(judge.JudgeStats(output, [reference]).Mismatches);
        var commands = c.Input.NavigationCommands!.Select(n => n with { Range = n.Range * 2 }).ToArray();
        var changed = CombatCaseRunner.Run(c with { Input = c.Input with { NavigationCommands = commands } },
            Shared.Data);
        Assert.Contains(judge.JudgeStats(changed, [reference]).Mismatches,
            m => m.Detail.Contains("/motion/", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("combat-navigation-orbit", "orbit")]
    [InlineData("combat-navigation-keep-outside", "keepAtRange")]
    public async Task Public_commands_match_captured_stationary_target_motion(string id, string action)
    {
        var c = CombatCase.Read(Path.Combine(Root, "cases/combat", id + ".json"));
        var input = Align("setup.place('b',[" + c.Input.Ships[1].Position.X + ",0,0],[0,0,0]);") with
        { DurationSeconds = 60,
            Commands = [new(1, "red", new("a", action, Target: "b", TimeUs: 1_000_000, Range: 1000))] };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            Advance(session, 60);
            var reference = CaseFiles.ReadReference(Root, "legacy", id)!;
            foreach (var time in c.ObserveAtUs)
            {
                var frame = session.Frames((int)(time / 1_000_000), (int)(time / 1_000_000)).Frames.Single();
                var source = Ship(frame); var target = Ship(frame, "b");
                var prefix = time + "/ships/alpha/motion/";
                var names = new[] { "x", "y", "z", "vx", "vy", "vz", "speed", "range" };
                var values = source.Pos.Concat(source.Vel).Concat([Speed(source), Math.Sqrt(source.Pos
                    .Zip(target.Pos, (a, b) => (a - b) * (a - b)).Sum())]).ToArray();
                for (var i = 0; i < names.Length; i++)
                    Assert.InRange(Math.Abs(values[i] - reference.Stats[prefix + names[i]]), 0,
                        1e-9 * Math.Max(1, Math.Abs(reference.Stats[prefix + names[i]])));
            }
            using var replay = new ReplayTestFile(); session.Export(replay.Path); replay.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public void Sampled_guidance_restores_bitwise_and_allocates_nothing()
    {
        var c = CombatCase.Read(Path.Combine(Root, "cases/combat/combat-navigation-orbit-moving.json"));
        var admitted = CombatAdmission.Compile(c.Input.Scenario(Shared.Data), replayProjection: true).Value!;
        var simulation = new Simulation(admitted.Simulation);
        var ship = admitted.Definition.Ship(0);
        var replacements = Enumerable.Range(0, 8).Select(i => new EventSeed(1_000_000,
            EvePhases.Id(EvePhase.PreDecisionReload), i, EveModules.Id(EveModule.Space), 4, ship, 1, 1000));
        var seeds = FutureInputAdmission.Compile(admitted.Simulation, 0, replacements.ToArray()).Value!;
        Assert.True(simulation.Enqueue(seeds));
        simulation.AdvanceTo(5_050_000);
        Assert.Equal(2, simulation.Footprint().PendingEvents); // tick plus one guidance clock, not eight chains
        var snapshot = simulation.Capture();
        var unchanged = simulation.StateHash();
        _ = simulation.Api<SpaceApi>(EveModules.Id(EveModule.Space)).Distance(ship, admitted.Definition.Ship(1));
        Assert.Equal(unchanged, simulation.StateHash());
        simulation.AdvanceTo(20_000_000);
        var expected = simulation.StateHash();
        simulation.Restore(snapshot);
        simulation.AdvanceTo(20_000_000);
        Assert.Equal(expected, simulation.StateHash());
        var fork = new Simulation(admitted.Simulation);
        fork.Restore(snapshot); fork.AdvanceTo(20_000_000);
        Assert.Equal(expected, fork.StateHash());
        using var allocation = new AllocationMeasurement();
        simulation.AdvanceTo(100_000_000);
        Assert.Equal(0, allocation.AllocatedBytes);
    }

    [Theory]
    [InlineData(false, 0), InlineData(false, 1), InlineData(false, 2)]
    [InlineData(true, 0), InlineData(true, 1), InlineData(true, 2)]
    public async Task Unrelated_guidance_cannot_change_timed_locks_or_align(bool align, int replacement)
    {
        var input = Align("setup.place('a',[0,0,0],[100,0,0]);setup.place('b',["
            + (align ? "0,10000" : "28130,0") + ",0],[0,0,0]);"
            + "setup.place('c',[1000000,0,0],[0,0,0]);setup.place('d',[1001000,0,0],[0,0,0]);") with
        {
            DurationSeconds = 4,
            Ships = [.. Align("").Ships,
                new("c", "red", "C", CombatReplaySessionTests.Fit("[Rifter, distant]\n")),
                new("d", "red", "D", CombatReplaySessionTests.Fit("[Rifter, distant target]\n"))],
            Commands = [new(1, "red", new("a", align ? "alignTo" : "lock", Target: "b",
                TimeUs: align ? 1 : 500_000))],
        };
        var commands = input.Commands!.Append(new(1, "red",
            new("c", align ? "orbit" : "keepAtRange", Target: "d", Range: 1000))).ToList();
        if (replacement != 0) commands.Add(new(2, "red", replacement == 1
            ? new("c", "stop", TimeUs: 1_250_000)
            : new("c", align ? "keepAtRange" : "orbit", Target: "d", Range: 500, TimeUs: 1_250_000)));
        if (replacement == 2) commands.Add(new(3, "red", new("c", "stop", TimeUs: 2_350_000)));
        var baseline = CombatReplaySession.Open(Shared.Data, input);
        var unrelated = CombatReplaySession.Open(Shared.Data, input with { Commands = commands });
        try
        {
            var expected = Advance(baseline, 4); var actual = Advance(unrelated, 4);
            Assert.Equal(1 + replacement, actual.SelectMany(f => f.Events)
                .Count(e => e.Kind == "commandApplied" && e.SourceId == "c"));
            if (align) { ConstantSpeed(actual); Assert.True(Ship(actual[^1]).Pos[1] > 200); }
            for (var tick = 0; tick < 4; tick++)
                foreach (var id in new[] { "a", "b" })
                {
                    var a = Ship(expected[tick], id); var b = Ship(actual[tick], id);
                    Assert.Equal(ReplayJson.Bytes(new { a.Pos, a.Vel, a.Heading, a.Locks }),
                        ReplayJson.Bytes(new { b.Pos, b.Vel, b.Heading, b.Locks }));
                }
            if (!align)
                foreach (var frames in new[] { expected, actual })
                {
                    var events = frames.SelectMany(f => f.Events).ToArray();
                    Assert.Equal(500_000, Assert.Single(events, e => e.Kind == "lockStarted").TimeUs);
                    Assert.Equal(3_185_927, Assert.Single(events, e => e.Kind == "lockCompleted").TimeUs);
                    Assert.Equal("locked", Assert.Single(Ship(frames[^1]).Locks).State);
                }
            if (!align && replacement != 2)
                Assert.All(actual, f => { Assert.Equal(new double[] { 1000000, 0, 0 }, Ship(f, "c").Pos);
                    Assert.All(Ship(f, "c").Vel, v => Assert.Equal(0, v)); });
            foreach (var session in new[] { baseline, unrelated })
            { using var replay = new ReplayTestFile(); session.Export(replay.Path); replay.Verify(); }
        }
        finally { await baseline.CloseAsync(); await unrelated.CloseAsync(); }
    }

    // Owner-rule regressions, not independent trajectory references (native legacy align-to is absent).
    private static ScenarioInput Align(string setup) => new(17, 20,
        [new("red", "Red", "#c44"), new("blue", "Blue", "#44c")],
        [new("a", "red", "A", CombatReplaySessionTests.Fit("[Rifter, align]\n")),
            new("b", "blue", "B", CombatReplaySessionTests.Fit("[Rifter, target]\n"))],
        Commands: [new(1, "red", new("a", "alignTo", Target: "b"))], Setup: setup);

    private static double Speed(ReplayEntity e) => Math.Sqrt(e.Vel.Sum(v => v * v));
    private static ReplayEntity Ship(ReplayFrame frame, string id = "a") => frame.Entities.Single(e => e.Id == id);
    private static IReadOnlyList<ReplayFrame> Advance(CombatReplaySession session, int ticks)
    {
        var first = session.Tick + 1;
        // Each call commits one tick even if its budget expires; retain every frame for the assertions.
        for (var tick = first; tick < first + ticks; tick++)
            Assert.Single(session.Step("tick-" + tick, session.Revision, budgetMs: 1).Frames);
        Assert.Equal(first + ticks - 1, session.Tick);
        return session.Frames(first, session.Tick).Frames;
    }
    private static void ConstantSpeed(IReadOnlyList<ReplayFrame> frames)
    {
        var speed = Speed(Ship(frames[0]));
        foreach (var frame in frames) Assert.InRange(Math.Abs(Speed(Ship(frame)) - speed), 0, 1e-10);
    }

    [Fact]
    public async Task Stationary_align_rotates_in_place_without_acceleration()
    {
        var session = CombatReplaySession.Open(Shared.Data,
            Align("setup.place('b',[0,1000,0],[0,0,0]);"));
        try
        {
            var frames = Advance(session, 20);
            Assert.All(frames, f => { Assert.All(Ship(f).Vel, v => Assert.Equal(0, v));
                Assert.All(Ship(f).Pos, v => Assert.Equal(0, v)); });
            Assert.InRange(Ship(frames[^1]).Heading[1], 0.999, 1);
            Assert.True(Ship(frames[1]).Heading[0] > 0); // normal agility, not an instant direction snap
            using var replay = new ReplayTestFile(); session.Export(replay.Path); replay.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Moving_align_tracks_transverse_target_and_preserves_speed()
    {
        var session = CombatReplaySession.Open(Shared.Data, Align(
            "setup.place('a',[0,0,0],[100,0,0]);setup.place('b',[10000,0,0],[0,200,0]);"));
        try
        {
            var frames = Advance(session, 20);
            ConstantSpeed(frames);
            var first = Ship(frames[0]); var target = Ship(frames[0], "b");
            var initialSlope = (target.Pos[1] - first.Pos[1]) / (target.Pos[0] - first.Pos[0]);
            var last = Ship(frames[^1]);
            Assert.True(Ship(frames[^1], "b").Pos[1] > target.Pos[1]);
            Assert.True(last.Heading[1] / last.Heading[0] > initialSlope * 2);
            using var replay = new ReplayTestFile(); session.Export(replay.Path); replay.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Align_turns_back_after_passing_without_braking()
    {
        var session = CombatReplaySession.Open(Shared.Data, Align(
            "setup.place('a',[0,0,0],[200,0,0]);setup.place('b',[500,0,0],[0,0,0]);"));
        try
        {
            var frames = Advance(session, 20);
            ConstantSpeed(frames);
            Assert.True(Ship(frames[0]).Vel[0] > 0);
            Assert.Contains(frames, f => Ship(f).Pos[0] > 500);
            Assert.Contains(frames, f => Ship(f).Vel[0] < 0);
            using var replay = new ReplayTestFile(); session.Export(replay.Path); replay.Verify();
        }
        finally { await session.CloseAsync(); }
    }
}
