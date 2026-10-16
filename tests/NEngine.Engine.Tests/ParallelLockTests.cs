using System.Text.Json;
using NEngine.Dogma.Fit;
using NEngine.Host.CombatReplay;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class ParallelLockTests
{
    [Fact]
    public void Parallel_acquisition_limits_cancellation_and_completion_match_unchanged_reference()
    {
        var root = ScenarioStdioClient.Root;
        using var evidence = JsonDocument.Parse(File.ReadAllText(Path.Combine(root,
            "cases/ref/legacy/combat-raw/combat-parallel-locks.json")));
        var config = evidence.RootElement.GetProperty("config");
        using var source = JsonDocument.Parse(File.ReadAllText(Path.Combine(root,
            "cases/combat/commands/combat-parallel-locks.json")));
        Assert.True(JsonElement.DeepEquals(source.RootElement, config));
        var pilots = config.GetProperty("pilots").EnumerateArray().ToArray();
        var commands = config.GetProperty("commands").EnumerateArray().Select(c =>
            new ScenarioCommand((int)(c.GetProperty("timeUs").GetInt64() / 1000000), "alpha",
                new("alpha", c.GetProperty("kind").GetString() == "LockTarget" ? "lock" : "unlock",
                    Target: c.GetProperty("target").GetString(), TimeUs: c.GetProperty("timeUs").GetInt64())))
            .ToArray();
        var input = new ScenarioInput(17, 10, pilots.Select(p =>
            new ScenarioTeam(p.GetProperty("id").GetString()!, "team", "#fff")).ToArray(),
            pilots.Select(p => { var id = p.GetProperty("id").GetString()!;
                return new ScenarioShip(id, id, id,
                    CombatReplaySessionTests.Fit(p.GetProperty("eft").GetString()!)); }).ToArray(), commands,
            Setup: string.Concat(pilots.Select(p => "setup.place('" + p.GetProperty("id").GetString()
                + "',[" + (p.TryGetProperty("x", out var x) ? x.GetInt32() : 0) + ",0,0],[0,0,0]);")));
        var session = CombatReplaySession.Open(Shared.Data, input);
        session.Step("all", 0, 10, 30000);
        foreach (var observation in evidence.RootElement.GetProperty("capture").GetProperty("observations")
            .EnumerateArray())
        {
            var tick = (int)(observation.GetProperty("timeUs").GetInt64() / 1000000);
            var actual = session.Frames(tick, tick).Frames.Single().Entities.Single(e => e.Id == "alpha");
            var expected = observation.GetProperty("ships").EnumerateArray()
                .Single(s => s.GetProperty("id").GetString() == "alpha");
            Assert.Equal(8, expected.GetProperty("limit").GetInt32());
            Assert.Equal(expected.GetProperty("locks").EnumerateArray().Select(t => t.GetString()).Order(),
                actual.Locks.Where(l => l.State == "locked").Select(l => l.TargetId).Order());
            var pending = expected.GetProperty("pending").EnumerateArray().ToArray();
            Assert.Equal(pending.Length, actual.Locks.Count(l => l.State == "locking"));
            foreach (var target in pending)
            {
                var row = Assert.Single(actual.Locks, l => l.TargetId == target.GetProperty("target").GetString());
                Assert.Equal(target.GetProperty("startUs").GetInt64(), row.StartUs);
                Assert.Equal(target.GetProperty("completeUs").GetInt64(), row.CompleteUs);
            }
        }
        var first = session.Frames(1, 1).Frames.Single();
        Assert.Equal(8, first.Entities.Single(e => e.Id == "alpha").Locks.Count);
        Assert.Contains(first.Events, e => e.Kind == "commandRejected" && Equals(e.Details["reason"], "LOCK_LIMIT"));
        Assert.DoesNotContain(session.Frames(0, 10).Frames.SelectMany(f => f.Events),
            e => e.Details.TryGetValue("reason", out var reason) && Equals(reason, "LOCK_BUSY"));
        using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
    }

    [Theory, InlineData(0, 2), InlineData(5, 4)]
    public void Ship_and_skill_limits_reserve_pending_slots_and_reject_at_actual_limit(int skills, int limit)
    {
        var input = Fleet(5);
        input = input with { Ships = input.Ships.Select(s => s.Id == "a" ? s with
            { Fit = s.Fit with { Skills = new(new Dictionary<int, int>(), skills) } } : s).ToArray(),
            Commands = Enumerable.Range(0, 5).Select(t =>
                new ScenarioCommand(1, "red", new("a", "lock", Target: "t" + t, TimeUs: 1))).ToArray() };
        var session = CombatReplaySession.Open(Shared.Data, input);
        var first = session.Step("start", 0).Frames.Single();
        Assert.Equal(limit, first.Entities.Single(e => e.Id == "a").Locks.Count);
        Assert.Equal(5 - limit, first.Events.Count(e => e.Kind == "commandRejected"));
        session.Step("finish", 1, 9, 30000);
        Assert.Equal(limit, session.Frames(10, 10).Frames.Single().Entities.Single(e => e.Id == "a").Locks.Count);
    }

    [Fact]
    public void Initial_completed_locks_above_four_are_kept_and_over_limit_initial_state_is_rejected()
    {
        var input = Fleet(9);
        input = input with { Ships = input.Ships.Select(s => s.Id == "a" ? s with
            { Fit = CombatReplaySessionTests.Fit("[Rifter, eight]\nSignal Amplifier II\nSignal Amplifier II\n") }
            : s).ToArray(), Setup = input.Setup + string.Concat(Enumerable.Range(0, 8)
                .Select(t => "setup.lock('a','t" + t + "');")) };
        var session = CombatReplaySession.Open(Shared.Data, input);
        Assert.Equal(8, session.InitialFrame.Entities.Single(e => e.Id == "a").Locks.Count);
        Assert.Throws<ScenarioFault>(() => CombatReplaySession.Open(Shared.Data,
            input with { Setup = input.Setup + "setup.lock('a','t8');" }));
    }

    [Fact]
    public void Destroying_one_pending_target_preserves_the_other_acquisition_and_releases_its_slot()
    {
        var input = Fleet(3);
        input = input with { DurationSeconds = 30, Ships = input.Ships.Select(s => s.Id == "a" ? s with
            { Fit = CombatReplaySessionTests.Fit("[Raven, slow scanner]\n") } : s).Append(
                new("killer", "red", "Killer", CombatReplaySessionTests.Fit(
                    "[Rifter, killer]\n\n\n125mm Gatling AutoCannon II, EMP S\n"))).ToArray(),
            Setup = input.Setup + "setup.place('killer',[1100,0,0],[0,0,0]);"
                + "setup.setFractions('t0',{shield:0,armor:0,hull:0.000001});setup.lock('killer','t0');",
            Commands = [new(1, "red", new("a", "lock", Target: "t0", TimeUs: 1)),
                new(1, "red", new("a", "lock", Target: "t1", TimeUs: 1)),
                new(1, "red", new("killer", "activate", "high:0", "t0", TimeUs: 1000000)),
                new(2, "red", new("a", "lock", Target: "t2", TimeUs: 1000001))] };
        var session = CombatReplaySession.Open(Shared.Data, input);
        var first = session.Step("kill", 0).Frames.Single();
        Assert.Equal("destroyed", first.Entities.Single(e => e.Id == "t0").State);
        var survivor = Assert.Single(first.Entities.Single(e => e.Id == "a").Locks);
        Assert.Equal("t1", survivor.TargetId);
        Assert.Equal("locking", survivor.State);
        Assert.Contains(first.Events, e => e.Kind == "lockLost" && e.SourceId == "a" && e.TargetId == "t0");
        var second = session.Step("reuse", 1).Frames.Single().Entities.Single(e => e.Id == "a");
        Assert.Equal(survivor, Assert.Single(second.Locks, l => l.TargetId == "t1"));
        Assert.Equal(2, second.Locks.Count);
        session.Step("finish", 2, 28, 30000);
        var completed = session.Frames(30, 30).Frames.Single().Entities.Single(e => e.Id == "a").Locks;
        Assert.Equal(new[] { "t1", "t2" }, completed.Select(l => l.TargetId));
        Assert.All(completed, l => Assert.Equal("locked", l.State));
        using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
    }

    internal static ScenarioInput Fleet(int count) => new(17, 10,
        [new("red", "Red", "#f00"), new("blue", "Blue", "#00f")],
        new[] { new ScenarioShip("a", "red", "A", CombatReplaySessionTests.Fit("[Rifter, locks]\n")) }
            .Concat(Enumerable.Range(0, count).Select(i => new ScenarioShip("t" + i, "blue", "T" + i,
                CombatReplaySessionTests.Fit("[Rifter, target]\n")))).ToArray(),
        Setup: string.Concat(Enumerable.Range(0, count)
            .Select(i => "setup.place('t" + i + "',[" + (1000 + i * 100) + ",0,0],[0,0,0]);")));
}
