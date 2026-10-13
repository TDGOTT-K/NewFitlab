using NEngine.Host.CombatReplay;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class ReplayCommandIdentityTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Timed_outcomes_keep_submission_identity_and_verify(bool module)
    {
        var input = ReplayVerifierTests.Guns() with { DurationSeconds = 1,
            Scripts = new Dictionary<string, IReadOnlyDictionary<string, string>>
                { ["red"] = new Dictionary<string, string> { ["main.js"] = "module.exports.loop=()=>{};" } },
            Commands = module ?
                [new(1, "red", new("a", "activate", "high:0", "c", 800000)),
                 new(1, "red", new("a", "activate", "high:0", "b", 400000)),
                 new(1, "red", new("a", "deactivate", "high:0", TimeUs: 600000)),
                 new(1, "red", new("a", "unlock", Target: "b", TimeUs: 200000))] :
                [new(1, "red", new("a", "approach", Target: "b", TimeUs: 800000)),
                 new(1, "red", new("a", "stop", TimeUs: 200000))] };
        if (!module) input = input with
        {
            Ships = input.Ships.Take(2).Select(s => s with
                { Fit = CombatReplaySessionTests.Fit("[Rifter, bare]\n") }).ToArray(),
            Setup = "setup.place('b',[5000,0,0],[0,0,0]);",
        };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            var step = session.Step("tick", 0);
            var frame = Assert.Single(step.Frames);
            var record = Assert.Single(step.Records);
            Assert.Equal(input.Commands!.Select(c => c.Command), record.Commands.Select(c => c.Command));
            Assert.Equal(Enumerable.Range(0, record.Commands.Count).Select(i => (long)i),
                record.Commands.Select(c => c.CommandSeq));
            Assert.All(record.Commands, c => Assert.Equal("input", c.Source));
            var outcomes = frame.Events.Where(e => e.Kind is "commandApplied" or "commandRejected").ToArray();
            Assert.Equal(record.Commands.Count, outcomes.Length);
            foreach (var c in record.Commands)
            {
                var e = Assert.Single(outcomes, e => (long)e.Details["commandSeq"]! == c.CommandSeq);
                Assert.Equal(c.Command.TimeUs, e.TimeUs);
                Assert.Equal(c.Command.Target, e.TargetId);
                Assert.Equal(c.Command.Ship, e.SourceId);
                Assert.Equal(c.Command.Module, e.Module);
                Assert.Equal(module && c.CommandSeq == 1 ? "commandRejected" : "commandApplied", e.Kind);
            }
            Assert.Equal(module ? new long[] { 3, 1, 2, 0 } : [1, 0],
                outcomes.Select(e => (long)e.Details["commandSeq"]!));
            if (!module) Assert.Equal("b", frame.Entities.Single(e => e.Id == "a").Nav!.TargetId);
            using var file = new ReplayTestFile(); session.Export(file.Path);
            Assert.True(ReplayVerifier.Verify(Shared.Data, file.Path).Valid);
        }
        finally { await session.CloseAsync(); }
    }
}
