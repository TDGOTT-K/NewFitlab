using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Host.CombatReplay;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;
public sealed class ReplayTimedLockTests
{
    [Fact]
    public async Task Timed_locks_preserve_order_capacity_identity_and_exported_replay()
    {
        var path = Path.Combine(ScenarioStdioClient.Root, "cases", "timed-lock-525.json");
        foreach (var test in JsonNode.Parse(File.ReadAllText(path))!.AsArray())
        {
            var input = test!["input"]!.Deserialize<ScenarioInput>(FitEvalContract.Json)!;
            var commands = test["commands"]!.Deserialize<ReplayCommand[]>(FitEvalContract.Json)!;
            var session = CombatReplaySession.Open(Shared.Data, input);
            try
            {
                session.Step("start", 0, 2);
                session.Apply("locks", session.Revision, "red", commands);
                var step = session.Step("execute", session.Revision, test["ticks"]!.GetValue<int>(), 30000);
                Assert.Equal(commands, step.Records[0].Commands.Select(c => c.Command));
                var events = step.Frames.SelectMany(f => f.Events).Select(e => new { e.TimeUs, e.Kind,
                    e.SourceId, e.TargetId, commandSeq = e.Details.TryGetValue("commandSeq", out var seq) ? seq : null,
                    reason = e.Details["reason"],
                    completeUs = e.Details.TryGetValue("completeUs", out var due) ? due : null });
                var locks = step.Frames[^1].Entities.Single(e => e.Id == "a").Locks
                    .Select(l => new { l.TargetId, l.State });
                Assert.Equal(System.Text.Encoding.UTF8.GetString(ReplayJson.Bytes(test["expected"])),
                    System.Text.Encoding.UTF8.GetString(ReplayJson.Bytes(new { events, locks })));
                using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
            }
            finally { await session.CloseAsync(); }
        }
    }
}
