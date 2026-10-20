using System.Text.Json;
using NEngine.Dogma.Fit;
using NEngine.Host.CombatReplay;
using NEngine.Host.Fitting;

namespace NEngine.Check;

/// <summary>Whole public-runtime comparison against retained native local-endpoint observations.</summary>
internal static class WarpCases
{
    internal const string Id = "combat-warp-native-local-endpoint";

    internal static IEnumerable<CombatVerdict> Run(string root, string? only, Comparer comparer)
    {
        if (only is not null && only != Id) yield break;
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root,
            "cases/ref/legacy/warp-travel/warp-audit-local-endpoint.json")));
        var native = doc.RootElement;
        var generator = native.GetProperty("generator");
        if (generator.GetProperty("version").GetString() != "53ac75391ce1673a2fb591e676a351d10ef51c26"
            || generator.GetProperty("data").GetString() != "3503375")
            throw new InvalidDataException("Invalid native warp reference provenance.");
        var config = native.GetProperty("config");
        var eft = config.GetProperty("pilots")[0].GetProperty("eft").GetString()!;
        var fit = Eft.Parse(comparer.Data, eft, SkillProfile.AllFive).Fit!;
        var request = new FitEvalRequest(FitEvalContract.Version, fit.HullTypeId, [], [], [], [], fit.Skills);
        var endpoint = config.GetProperty("warpEntry").GetProperty("localDestinations")[0].GetProperty("position");
        // Shift the native0s command to an explicit public1s boundary; all observations shift equally.
        // No expected values, fitted inputs or travel duration are recalculated in the reference.
        var input = new ScenarioInput(17, 41, [new("owner", "Owner", "#fff")],
            [new("alpha", "owner", "Alpha", request), new("beacon", "owner", "Beacon", request)],
            Commands: [new(1, "owner", new("alpha", "warpTo", Target: "beacon", TimeUs: 1_000_000))],
            Setup: "setup.place('beacon',[" + endpoint.GetProperty("x").GetRawText() + ","
                + endpoint.GetProperty("y").GetRawText() + "," + endpoint.GetProperty("z").GetRawText()
                + "],[0,0,0]);");
        var session = CombatReplaySession.Open(comparer.Data, input);
        Outcome outcome;
        try
        {
            while (session.Tick < 41) session.Step("step-" + session.Tick, session.Revision, budgetMs: 1);
            var actual = new Dictionary<string, double>(StringComparer.Ordinal);
            var expected = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var snapshot in native.GetProperty("snapshots").EnumerateArray())
            {
                var time = snapshot.GetProperty("timeUs").GetInt64();
                var ship = snapshot.GetProperty("ships")[0];
                var frame = session.Frames((int)(time / 1_000_000) + 1, (int)(time / 1_000_000) + 1).Frames.Single();
                var body = frame.Entities.Single(e => e.Id == "alpha");
                for (var axis = 0; axis < 3; axis++)
                {
                    var name = new[] { "x", "y", "z" }[axis];
                    expected[time + "/position/" + name] = ship.GetProperty("position").GetProperty(name).GetDouble();
                    actual[time + "/position/" + name] = body.Pos[axis];
                    expected[time + "/velocity/" + name] = ship.GetProperty("velocity").GetProperty(name).GetDouble();
                    actual[time + "/velocity/" + name] = body.Vel[axis];
                }
                expected[time + "/capacitor"] = ship.GetProperty("capacitor").GetDouble();
                actual[time + "/capacitor"] = body.Cap!.Value;
            }
            var events = session.Frames(1, 41).Frames.SelectMany(f => f.Events).ToArray();
            foreach (var pair in new[] { ("SpatialDeparture", "warpDeparted"), ("SpatialArrival", "warpArrived") })
            {
                expected["warp/" + pair.Item1] = native.GetProperty("events").EnumerateArray()
                    .Single(e => e.GetProperty("kind").GetString() == pair.Item1).GetProperty("timeUs").GetInt64();
                actual["warp/" + pair.Item1] = events.Single(e => e.Kind == pair.Item2).TimeUs - 1_000_000;
            }
            expected["warp/paidGJ"] = native.GetProperty("events").EnumerateArray()
                .Single(e => e.GetProperty("kind").GetString() == "WarpPaid")
                .GetProperty("payment").GetProperty("budget").GetProperty("requiredGJ").GetDouble();
            actual["warp/paidGJ"] = (double)events.Single(e => e.Kind == "warpPaid").Details["capacitorSpent"]!;
            outcome = comparer.JudgeStats(actual, [new("legacy", [], expected, [])]);
        }
        finally { session.CloseAsync().GetAwaiter().GetResult(); }
        yield return new(Id, "native warp travel", outcome.Mismatches.Count == 0 ? "pass" : "fail", outcome);
    }
}
