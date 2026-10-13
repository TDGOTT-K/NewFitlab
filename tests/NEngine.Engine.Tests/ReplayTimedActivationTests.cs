using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Host.CombatReplay;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class ReplayTimedActivationTests
{
    public static IEnumerable<object[]> Cases() => JsonNode.Parse(File.ReadAllText(Path.Combine(
        ScenarioStdioClient.Root, "cases", "timed-activation-532.json")))!.AsArray()
        .Select(c => new object[] { c!["id"]!.GetValue<string>(), c.ToJsonString() });

    [Theory, MemberData(nameof(Cases))]
    public async Task Timed_commands_check_authoritative_state_and_preserve_replay(string id, string json)
    {
        var test = JsonNode.Parse(json)!;
        var ships = test["ships"]!.AsArray().Select(s => new ScenarioShip(s!["id"]!.GetValue<string>(),
            s["team"]!.GetValue<string>(), s["id"]!.GetValue<string>(),
            CombatReplaySessionTests.Fit(s["eft"]!.GetValue<string>()))).ToArray();
        var input = new ScenarioInput(17, 15, [new("red", "Red", "#c44"), new("blue", "Blue", "#44c")],
            ships, Setup: test["setup"]!.GetValue<string>());
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            foreach (var step in test["steps"]!.AsArray())
            {
                var commands = step!["commands"]?.Deserialize<ReplayCommand[]>(FitEvalContract.Json) ?? [];
                if (commands.Length > 0) session.Apply(id + session.Revision, session.Revision,
                    step["owner"]?.GetValue<string>() ?? "red", commands);
                var result = session.Step(id + session.Revision, session.Revision, step["ticks"]!.GetValue<int>());
                Assert.Equal(commands, result.Records[0].Commands.Select(c => c.Command));
                var frame = result.Frames[^1];
                var events = result.Frames.SelectMany(f => f.Events).ToArray();
                var observed = JsonSerializer.SerializeToNode(new
                {
                    outcomes = events.Where(e => e.Kind is "commandApplied" or "commandRejected"),
                    activations = events.Where(e => e.Kind == "activated"),
                    deliveries = events.Where(e => e.Kind is "energy" or "repair" or "turretShot"),
                    frame.ActiveEffects, frame.Entities,
                }, FitEvalContract.Json)!;
                Subset(test["id"] + "/" + frame.Tick, step["expect"]!, observed);
            }
            using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
        }
        finally { await session.CloseAsync(); }
    }

    private static void Subset(string path, JsonNode? expected, JsonNode? actual)
    {
        if (expected is JsonObject obj)
            foreach (var (key, value) in obj) Subset(path + "/" + key, value, actual![key]);
        else if (expected is JsonArray array)
        {
            Assert.True(actual is JsonArray a && a.Count == array.Count, path + ": " + actual);
            for (var i = 0; i < array.Count; i++) Subset(path + "/" + i, array[i], actual![i]);
        }
        else Assert.True(JsonNode.DeepEquals(expected, actual), path + ": expected " + expected + ", got " + actual);
    }
}
