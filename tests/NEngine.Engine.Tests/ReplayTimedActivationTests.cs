using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Host.CombatReplay;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection(typeof(ScriptTimingCollection))]
public sealed class ReplayTimedActivationTests
{
    public static IEnumerable<object[]> Cases() =>
        new[] { "timed-activation-532.json", "undock-navigation-651.json", "targeting-reasons-655.json",
            "destruction-position-687.json" }
        .SelectMany(n => JsonNode.Parse(File.ReadAllText(Path.Join(ScenarioStdioClient.Root, "cases", n)))!.AsArray())
        .Select(c => new object[] { c!["id"]!.GetValue<string>(), c.ToJsonString() });

    [Theory, MemberData(nameof(Cases))]
    public async Task Timed_commands_check_authoritative_state_and_preserve_replay(string id, string json)
    {
        var test = JsonNode.Parse(json)!;
        var ships = test["ships"]!.AsArray().Select(s => new ScenarioShip(s!["id"]!.GetValue<string>(),
            s["team"]!.GetValue<string>(), s["id"]!.GetValue<string>(),
            CombatReplaySessionTests.Fit(s["eft"]!.GetValue<string>()))).ToArray();
        var input = test.Deserialize<ScenarioInput>(JsonSerializerOptions.Web)! with
        { Seed = 17, DurationSeconds = test["duration"]?.GetValue<int>() ?? 15,
            Teams = [new("red", "Red", "#c44"), new("blue", "Blue", "#44c")], Ships = ships };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            foreach (var step in test["steps"]!.AsArray())
            {
                var retained = session.Tick;
                var snapshot = ReplayJson.Bytes(session.Frames(0, retained));
                var commands = step!["commands"]?.Deserialize<ReplayCommand[]>(FitEvalContract.Json) ?? [];
                if (commands.Length > 0) session.Apply(id + session.Revision, session.Revision,
                    step["owner"]?.GetValue<string>() ?? "red", commands);
                var first = session.Tick + 1;
                for (var tick = first; tick < first + step["ticks"]!.GetValue<int>(); tick++)
                    Assert.Equal(tick, Assert.Single(session.Step("tick-" + tick, session.Revision).Frames).Tick);
                var result = session.Frames(first, session.Tick);
                Assert.Equal(snapshot, ReplayJson.Bytes(session.Frames(0, retained)));
                Assert.Equal(commands,
                    result.Records[0]!.Commands.Where(c => c.Source == "manual").Select(c => c.Command));
                var frame = result.Frames[^1];
                var events = result.Frames.SelectMany(f => f.Events).ToArray();
                var observed = JsonSerializer.SerializeToNode(new
                {
                    outcomes = events.Where(e => e.Kind is "commandApplied" or "commandRejected"),
                    activations = events.Where(e => e.Kind == "activated"),
                    deliveries = events.Where(e => e.Kind is "energy" or "repair" or "turretShot"),
                    destructions = events.Where(e => e.Kind == "destroyed"),
                    displaced = frame.Entities[0].Pos.Any(p => p != 0), moving = frame.Entities[0].Vel.Any(v => v != 0),
                    frame.ActiveEffects, frame.Entities, locks = events.Where(e => e.Kind == "lockStarted"),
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
