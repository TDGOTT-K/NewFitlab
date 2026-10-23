using System.Text;
using System.Text.Json;
using NEngine.Dogma.Fit;
using NEngine.Host.CombatReplay;
using Xunit;
using Xunit.Sdk;

namespace NEngine.Engine.Tests;

[Collection(typeof(ScriptTimingCollection))]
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

    [Theory, InlineData(0, 2), InlineData(5, 4), InlineData(5, 8)]
    public void Ship_and_skill_limits_reserve_pending_slots_and_reject_at_actual_limit(int skills, int limit)
    {
        var count = limit > 4 ? 9 : 5;
        var input = Fleet(count);
        input = input with { Commands = [new(1,"red",new("a","lock",Target:"t" + (count - 1)))],
            Ships = input.Ships.Select(s => s.Id == "a" ? s with
            { Fit = (limit > 4 ? CombatReplaySessionTests.Fit(
                "[Rifter, eight]\nSignal Amplifier II\nSignal Amplifier II\n") : s.Fit)
                with { Skills = new(new Dictionary<int, int>(), skills) } }
            : s.Id == "t0" ? s with { Fit = CombatReplaySessionTests.Fit("[Raven, large]\n") } : s).ToArray(),
            Scripts = CycleControlTests.Script("module.exports.loop=()=>{const s=Game.ships.A;"
                    + $"if(Game.time===1){{s.unlockTarget('t0');s.lockTarget('t{count - 1}');}}"
                    + $"Memory.limit=s.maxLockedTargets;Memory.results=[];for(let i=0;i<{count};i++)"
                    + "Memory.results.push(s.lockTarget('t'+i));};") };
        var session = CombatReplaySession.Open(Shared.Data, input);
        var step = session.Step("start", 0);
        var first = step.Frames.Single();
        AssertFirstStepCapacity(skills, limit, step, () => session.Observe("red"));
        using var observed = JsonDocument.Parse(ReplayJson.Bytes(session.Observe("red")));
        using var memory = JsonDocument.Parse(observed.RootElement.GetProperty("memory").GetString()!);
        var own = observed.RootElement.GetProperty("observation").GetProperty("ships").EnumerateArray()
            .Single(s => s.GetProperty("id").GetString() == "a");
        Assert.Equal(limit, own.GetProperty("maxLockedTargets").GetInt32());
        Assert.Equal(limit, own.GetProperty("lockSlotsUsed").GetInt32());
        using var pending = JsonDocument.Parse(ReplayJson.Bytes(first.Entities.Single(e => e.Id == "a").Locks
            .Where(l => l.State == "locking").Select(l => new { l.TargetId, l.StartUs, l.CompleteUs })));
        Assert.True(JsonElement.DeepEquals(pending.RootElement, own.GetProperty("locking")));
        Assert.Equal(-8, observed.RootElement.GetProperty("observation").GetProperty("events").EnumerateArray()
            .Single(e => e.GetProperty("kind").GetString() == "commandRejected").GetProperty("code").GetInt32());
        Assert.Equal(limit, memory.RootElement.GetProperty("limit").GetInt32());
        Assert.Equal(Enumerable.Repeat(0, limit).Concat(Enumerable.Repeat(-8, count - limit)),
            memory.RootElement.GetProperty("results").EnumerateArray().Select(r => r.GetInt32()));
        Assert.True(first.Entities.Single(e => e.Id == "a").Locks.Select(l => l.CompleteUs).Distinct().Count() > 1);
        var next = session.Step("reuse", 1).Frames.Single().Entities.Single(e => e.Id == "a").Locks;
        Assert.DoesNotContain(next, l => l.TargetId == "t0");
        foreach (var survivor in first.Entities.Single(e => e.Id == "a").Locks.Where(l => l.TargetId != "t0"))
            Assert.Contains(next, l => l.TargetId == survivor.TargetId && (survivor.CompleteUs <= 2000000
                ? l.State == "locked" : l.StartUs == survivor.StartUs && l.CompleteUs == survivor.CompleteUs));
        session.Step("finish", 2, 8, 30000);
        Assert.Equal(limit, session.Frames(10, 10).Frames.Single().Entities.Single(e => e.Id == "a").Locks.Count);
        Assert.Equal(limit + 3, session.Frames(1, 10).Records.SelectMany(r => r!.Commands).Count());
        using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
        var package = file.Read()[0]["ruleSet"]!;
        Assert.Equal("combat-rules-v2", (string?)package["formatVersion"]);
        var parameters = package["parameters"]!;
        Assert.Equal("fitted-concurrent-lock-acquisition-v2", (string?)parameters["targetingPolicy"]);
        Assert.Null(parameters["scripts"]!["pendingLocksPerShip"]);
        Assert.Equal(ReplayJson.Hash(new { acquisition = "independent-per-target-v1",
            capacity = "fitted-maxLockedTargets", occupancy = "pending-and-completed" }),
            ReplayJson.Hash(parameters["targeting"]));
    }

    private static void AssertFirstStepCapacity(int skills, int expected, StepResult step, Func<object> observe)
    {
        var actual = step.Frames.Single().Entities.Single(e => e.Id == "a").Locks.Count;
        try { Assert.Equal(expected, actual); }
        catch (EqualException failure)
        {
            throw new XunitException(failure.Message + "\nfirstStep=" + Encoding.UTF8.GetString(ReplayJson.Bytes(
                new { skills, expected, actual, step, observed = observe() })), failure);
        }
    }

    [Fact]
    public void First_step_capacity_failure_keeps_exact_equality_and_same_invocation_payload_only_on_failure()
    {
        var rejected = new ReplayEvent(2, 1000000, "commandRejected", "a", "t0", null)
            { Details = new Dictionary<string, object?> { ["reason"] = "LOCK_LIMIT" } };
        var first = new ReplayFrame(1, 1000000, "synthetic-frame-hash",
            [new("a", [], [], [], null, null, "active", null, [new("t8", "locking", 0, 9000000)], [],
                new(null, null, null), new Dictionary<string, double?>())], [],
            [new(1, 1000000, "commandApplied", "a", "t8", null), rejected]);
        var step = new StepResult("synthetic-first-step", 1, 1, true, [first],
            [new(1, [new(0, "red", "input", 0, new("a", "lock", Target: "t8"))],
                [new { owner = "red", fault = "TIMEOUT", logs = new[] { "synthetic-only" },
                    memory = new { op = "keep" } }], [])], 123, 536870912, null);
        var observed = new { owner = "red", tick = 1, revision = 1, memory = "{}",
            observation = new { ships = new[] { new { id = "a", owner = "red", maxLockedTargets = 8,
                lockSlotsUsed = 1,
                locking = new[] { new { targetId = "t8", startUs = 0, completeUs = 9000000 } } } } } };
        AssertFirstStepCapacity(5, 1, step, () => throw new InvalidOperationException("passing path must stay quiet"));
        var observedCalls = 0;
        var failure = Assert.Throws<XunitException>(() => AssertFirstStepCapacity(5, 8, step,
            () => { observedCalls++; return observed; }));
        var equality = Assert.Throws<EqualException>(() => Assert.Equal(8, 1));
        Assert.Equal(equality.Message, Assert.IsType<EqualException>(failure.InnerException).Message);
        Assert.StartsWith(equality.Message + "\nfirstStep=", failure.Message);
        using var actual = JsonDocument.Parse(failure.Message[(failure.Message.IndexOf("\nfirstStep=",
            StringComparison.Ordinal) + "\nfirstStep=".Length)..]);
        using var expected = JsonDocument.Parse(ReplayJson.Bytes(new { skills = 5, expected = 8, actual = 1,
            step, observed }));
        Assert.True(JsonElement.DeepEquals(expected.RootElement, actual.RootElement));
        Assert.Equal(1, observedCalls);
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
            Commands = [new(1, "red", new("killer", "activate", "high:0", "t0", TimeUs: 1000000))],
            Scripts = CycleControlTests.Script("module.exports.loop=()=>{const s=Game.ships.A;"
                    + "if(Game.time===0){s.lockTarget('t0');s.lockTarget('t1');}"
                    + "if(Game.time===1)s.lockTarget('t2');};") };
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
