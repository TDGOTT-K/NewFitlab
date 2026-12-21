using NEngine.Host.CombatReplay;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection(typeof(ScriptTimingCollection))]
public sealed class ReplayCommandCapacityTests
{
    [Theory, InlineData(false), InlineData(true)]
    public async Task Public_same_tick_module_burst_has_outcomes_instead_of_poisoning_the_session(bool manual)
    {
        var commands = Enumerable.Repeat(new ReplayCommand("a", "deactivate", "med:0"), 1000).ToArray();
        var session = CombatReplaySession.Open(Shared.Data, CombatReplaySessionTests.Webs() with {
            Commands = manual ? null : commands.Select(c => new ScenarioCommand(1, "red", c)).ToArray() });
        try
        {
            if (manual) Assert.True(session.Apply("burst", 0, "red", commands).Accepted);
            var frame = Assert.Single(session.Step("first", session.Revision).Frames);
            Assert.Equal(128, frame.Events.Count(e => e.Kind == "commandApplied"));
            Assert.Equal(872, frame.Events.Count(e => e.Kind == "commandRejected"
                && (string?)e.Details["reason"] == "COMMAND_LIMIT"));
            session.Apply("later", session.Revision, "red", [new("a", "activate", "med:0", "c")]);
            Assert.Contains(Assert.Single(session.Step("later-step", session.Revision).Frames).Events,
                e => e.Kind == "commandApplied");
            using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Expanded_weapon_batch_is_atomic_with_carried_timers_and_resets_at_later_boundaries()
    {
        var input = CombatReplaySessionTests.Webs();
        var gun = CombatReplaySessionTests.Fit("[Rifter, gun]\n\n\n125mm Gatling AutoCannon II, EMP S\n");
        var session = CombatReplaySession.Open(Shared.Data, input with { Ships =
            [input.Ships[0] with { Fit = gun }, input.Ships[^1]], DurationSeconds = 8,
            Setup = "setup.place('c',[5000,0,0],[0,0,0]);setup.lock('a','c');" });
        try
        {
            for (var tick = 1; tick <= 8; tick++)
            {
                var at = tick % 2 == 0 ? tick * 1000000L - 1 : (tick - 1) * 1000000L + 1;
                ReplayCommand weapon = new("a", "activate", "high:0", "c", at);
                var commands = Enumerable.Repeat(weapon, 63).Append(new("a", "stop", TimeUs: at))
                    .Append(weapon).Append(new("a", "stop", TimeUs: at)).ToArray();
                session.Apply("apply" + tick, session.Revision, "red", commands);
                var frame = Assert.Single(session.Step("step" + tick, session.Revision).Frames);
                var rejected = Assert.Single(frame.Events, e => e.Kind == "commandRejected");
                Assert.Equal("COMMAND_LIMIT", rejected.Details["reason"]);
                var record = Assert.Single(session.Frames(tick, tick).Records)!;
                Assert.Equal(record.Commands[64].CommandSeq, rejected.Details["commandSeq"]);
                Assert.Equal(65, frame.Events.Count(e => e.Kind == "commandApplied"));
            }
            using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Script_input_manual_share_one_ordered_envelope()
    {
        var session = CombatReplaySession.Open(Shared.Data, CombatReplaySessionTests.Webs() with {
            Scripts = new Dictionary<string, IReadOnlyDictionary<string, string>> { ["red"] =
                new Dictionary<string, string> { ["main.js"] =
                    "module.exports.loop=()=>{Game.ships.A.deactivate('M1');};" } },
            Commands = Enumerable.Repeat(new ScenarioCommand(1, "red", new("a", "deactivate", "med:0")),
                127).ToArray() });
        try
        {
            session.Apply("manual", 0, "red", [new("a", "stop")]);
            var step = session.Step("step", session.Revision);
            var records = Assert.Single(step.Records).Commands;
            var rejected = Assert.Single(Assert.Single(step.Frames).Events, e => e.Kind == "commandRejected");
            Assert.Equal(records[^1].CommandSeq, rejected.Details["commandSeq"]);
            Assert.Equal("COMMAND_LIMIT", rejected.Details["reason"]);
            using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
        }
        finally { await session.CloseAsync(); }
    }
}
