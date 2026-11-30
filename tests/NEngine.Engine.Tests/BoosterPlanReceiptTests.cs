using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Dogma.Fit;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class BoosterPlanReceiptTests
{
    private const string Roll = "plan.rollBoosters";
    private const string Verify = "plan.verifyBoosterReceipt";
    private const string Version = "booster-plan-roll-v1";

    [Fact]
    public void TypedPilotPlanReproducesFrozenSeed42Dose()
    {
        var plan = new PilotPlan(Shared.Data);
        var booster = new PilotPlanSlot(PilotPlanKind.Booster, 1, 9950);
        var implant = new PilotPlanSlot(PilotPlanKind.Implant, 8, 27147);
        var profile = new SkillProfile(new Dictionary<int, int> { [3405] = 1, [3411] = 2, [25530] = 5 }, 0);
        foreach (var target in new PilotPlanSlot?[] { null, booster })
        {
            var roll = plan.RollBoosters([implant, booster], profile, target, 42, out var reason);
            Assert.Null(reason);
            var dose = Assert.Single(Assert.IsType<PilotPlanBoosterRoll>(roll).Doses);
            Assert.Equal(booster, dose.Item);
            Assert.Equal(2268, dose.DurationSeconds);
            Assert.Equal(new[] { 2737, 2739, 2745, 2749 }, dose.Rolls.Select(r => r.EffectId));
            Assert.Equal(new[] { 0.1945430686774966, 0.8869745543654887, 0.03611989034689611, 0.5502225774897727 },
                dose.Rolls.Select(r => r.Sample));
            Assert.All(dose.Rolls, r => Assert.Equal(0.15000000000000002, r.Probability));
            Assert.Equal(new[] { false, false, true, false }, dose.Rolls.Select(r => r.Applied));
            Assert.Equal(new[] { 2745 }, dose.AppliedEffectIds);
        }
    }

    [Fact]
    public async Task FrozenReferenceRollAndReceiptReplayAreExactOverStdio()
    {
        await using var host = new ScenarioStdioClient();
        var request = Request();
        var rolled = Result(await host.Query(Roll, request));
        Assert.Equal("rolled", (string?)rolled["status"]);
        var receipt = rolled["receipt"]!;
        // Pre-refactor Host receipt for the pinned SDE and identical request.
        Assert.Equal("4b7d7616484820a848f7f65f4580fba07bd38d61e95199fc2d4f142ed5c4a190",
            (string?)receipt["receiptHash"]);
        var payload = receipt["payload"]!;
        var dose = Assert.Single(payload["doses"]!.AsArray())!;
        Assert.Equal(2268, (double)dose["durationSeconds"]!);
        // Frozen 53ac7539, SDE 3503375, seed 42 and the adapter's boosters-1 instance.
        Assert.Equal(new[] { 2737, 2739, 2745, 2749 }, dose["rolls"]!.AsArray().Select(r => (int)r!["effectId"]!));
        Assert.Equal(new[] { 0.1945430686774966, 0.8869745543654887, 0.03611989034689611, 0.5502225774897727 },
            dose["rolls"]!.AsArray().Select(r => (double)r!["sample"]!));
        Assert.All(dose["rolls"]!.AsArray(), r => Assert.Equal(0.15000000000000002, (double)r!["probability"]!));
        var current = rolled["resultPlan"]!;
        Assert.Equal(2745, (int)Assert.Single(current["items"]![1]!["enabledSideEffects"]!.AsArray())!);
        Assert.NotEqual((string?)payload["inputPlanHash"], (string?)payload["resultPlanHash"]);
        var analysis = Result(await host.Query("plan.analyze", current));
        Assert.Equal((string?)analysis["planHash"], (string?)payload["resultPlanHash"]);
        Assert.Equal((string?)analysis["pilot"]!["profileHash"], (string?)payload["profileHash"]);

        var verified = Result(await host.Query(Verify,
            new { schemaVersion = Version, receipt, currentPlan = current }));
        Assert.Equal("verified", (string?)verified["status"]);
        Assert.Equal("matches", (string?)verified["currentPlanMatch"]);
        Assert.Equal((string?)receipt["receiptHash"], (string?)verified["receiptHash"]);
        var historical = Result(await host.Query(Verify, new
        {
            schemaVersion = Version, receipt, currentPlan = request["plan"],
        }));
        Assert.Equal("verified", (string?)historical["status"]);
        Assert.Equal("differs", (string?)historical["currentPlanMatch"]);
        var revisedPilot = current.DeepClone();
        revisedPilot["profile"]!["levels"]!["3411"] = 3;
        var pilotMismatch = Result(await host.Query(Verify, new
        {
            schemaVersion = Version, receipt, currentPlan = revisedPilot,
        }));
        Assert.Equal("verified", (string?)pilotMismatch["status"]);
        Assert.Equal("differs", (string?)pilotMismatch["currentPlanMatch"]);

        var reordered = request["plan"]!["items"]!.AsArray();
        var first = reordered[0]!;
        reordered.RemoveAt(0);
        reordered.Add(first);
        var sameRoll = Result(await host.Query(Roll, request));
        Assert.Equal((string?)receipt["receiptHash"], (string?)sameRoll["receipt"]!["receiptHash"]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PlanFocusDoesNotChangeTargetedRollOrReceipt(bool hasFocus)
    {
        await using var host = new ScenarioStdioClient();
        var request = Request();
        request["target"] = JsonNode.Parse("""{"kind":"booster","slot":1,"typeId":9950}""");
        var baseline = Result(await host.Query(Roll, request));
        var selection = hasFocus ? JsonNode.Parse("""{"kind":"implant","slot":8,"typeId":27147}""") : null;
        request["plan"]!["selected"] = selection;
        var rolled = Result(await host.Query(Roll, request));
        Assert.True(JsonNode.DeepEquals(baseline, rolled));

        var current = rolled["resultPlan"]!;
        current["selected"] = selection?.DeepClone();
        var verified = Result(await host.Query(Verify,
            new { schemaVersion = Version, receipt = rolled["receipt"], currentPlan = current }));
        Assert.Equal("verified", (string?)verified["status"]);
        Assert.Equal("matches", (string?)verified["currentPlanMatch"]);
    }

    [Fact]
    public async Task SingleBoosterRollPreservesOtherChoicesAndRejectsStaleOrUnsupportedInput()
    {
        await using var host = new ScenarioStdioClient();
        var request = Request();
        request["plan"]!["items"]!.AsArray().Add(JsonNode.Parse("""
            {"kind":"booster","slot":2,"typeId":15466,"enabledSideEffects":[2736]}
            """));
        request["target"] = JsonNode.Parse("""{"kind":"booster","slot":1,"typeId":9950}""");
        var rolled = Result(await host.Query(Roll, request));
        Assert.Equal("rolled", (string?)rolled["status"]);
        var receipt = rolled["receipt"]!;
        Assert.Single(receipt["payload"]!["doses"]!.AsArray());
        var items = rolled["resultPlan"]!["items"]!.AsArray();
        Assert.Equal(2736, (int)Assert.Single(items[2]!["enabledSideEffects"]!.AsArray())!);

        var changed = receipt.DeepClone();
        changed["payload"]!["doses"]![0]!["rolls"]![0]!["applied"] = true;
        var invalid = Result(await host.Query(Verify, new { schemaVersion = Version, receipt = changed }));
        Assert.Equal("invalid", (string?)invalid["status"]);
        Assert.Equal("notChecked", (string?)invalid["currentPlanMatch"]);
        changed = receipt.DeepClone();
        changed["payload"]!["doses"]![0]!["rolls"]![0]!["sample"] = 0.9;
        var rehashed = changed["payload"]!.Deserialize<BoosterPlanReceiptPayload>(FitEvalContract.Json)!;
        changed["receiptHash"] = BoosterPlanReceipt.Hash(rehashed);
        var replayMismatch = Result(await host.Query(Verify, new { schemaVersion = Version, receipt = changed }));
        Assert.Equal("invalid", (string?)replayMismatch["status"]);

        changed = receipt.DeepClone();
        changed["payload"]!["data"]!["dataBuild"] = 1;
        var stale = Result(await host.Query(Verify, new { schemaVersion = Version, receipt = changed }));
        Assert.Equal("stale", (string?)stale["status"]);
        Assert.Equal("dataMismatch", (string?)stale["reason"]);

        request["expectedData"]!["dataBuild"] = 1;
        var staleRoll = Result(await host.Query(Roll, request));
        Assert.Equal("stale", (string?)staleRoll["status"]);
        request["expectedData"]!["dataBuild"] = Shared.Data.Build;
        request["target"]!["typeId"] = 15466;
        Assert.Equal(-32602, (int)(await host.Query(Roll, request))["error"]!["code"]!);

        request.AsObject().Remove("target");
        request["plan"]!["items"] = JsonNode.Parse("""[{"kind":"booster","slot":1,"typeId":2838}]""");
        var unsupported = Result(await host.Query(Roll, request));
        Assert.Equal("unsupported", (string?)unsupported["status"]);
        Assert.Equal("planNotAdmitted", (string?)unsupported["reason"]);
        Assert.Null(unsupported["receipt"]);
    }

    [Fact]
    public async Task HostGeneratedSeedReplaysAndSyntheticBoosterHasNoEffectDraws()
    {
        await using var host = new ScenarioStdioClient();
        var request = Request();
        request.AsObject().Remove("seed");
        request["plan"] = JsonNode.Parse("""
            {"schemaVersion":"pilot-plan-v2","pilotMode":"untrained","profile":{"defaultLevel":0,"levels":{}},
             "items":[{"kind":"booster","slot":1,"typeId":28670}]}
            """);
        var rolled = Result(await host.Query(Roll, request));
        Assert.Equal("rolled", (string?)rolled["status"]);
        var receipt = rolled["receipt"]!;
        Assert.InRange((long)receipt["payload"]!["seed"]!, 0, CharacterSkillContract.MaxSafeInteger);
        var dose = Assert.Single(receipt["payload"]!["doses"]!.AsArray())!;
        Assert.Equal(1800, (double)dose["durationSeconds"]!);
        Assert.Empty(dose["rolls"]!.AsArray());
        var verified = Result(await host.Query(Verify, new { schemaVersion = Version, receipt }));
        Assert.Equal("verified", (string?)verified["status"]);
        Assert.Equal("notProvided", (string?)verified["currentPlanMatch"]);
    }

    private static JsonNode Request()
    {
        var request = JsonNode.Parse("""
            {"schemaVersion":"booster-plan-roll-v1","seed":42,"plan":{"schemaVersion":"pilot-plan-v2",
             "items":[{"kind":"booster","slot":1,"typeId":9950,"enabledSideEffects":[2737]},
                      {"kind":"implant","slot":8,"typeId":27147}],
             "pilotMode":"profile","profile":{"defaultLevel":0,"levels":{"3405":1,"3411":2,"25530":5}}}}
            """)!;
        request["expectedData"] = new JsonObject
        {
            ["dataBuild"] = Shared.Data.Build, ["dataSourceSha256"] = Shared.Data.SourceSha256,
        };
        return request;
    }

    private static JsonNode Result(JsonNode response)
    {
        Assert.Null(response["error"]);
        return response["result"]!;
    }
}
