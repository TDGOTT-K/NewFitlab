using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using NEngine.Dogma.Fit;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class PilotPlanTests
{
    private const string Method = "plan.analyze";
    private static readonly PlanSlotRequest Implant = new("implant", 1, 2082);
    private static readonly PlanSlotRequest Booster = new("booster", 1, 9950);
    private static readonly PilotPlanRequest Mixed = new("pilot-plan-v1", [Booster, Implant], "untrained",
        new(new Dictionary<int, int>(), 0), Booster);

    [Fact]
    public async Task RealHostProjectsBothKindsAndBindsDraftSelectionAndPilotIndependently()
    {
        await using var host = new ScenarioStdioClient();
        var baseline = Result(await host.Query(Method, Mixed));
        Assert.Equal(Shared.Data.Build, (int)baseline["dataBuild"]!);
        Assert.Equal(Shared.Data.SourceSha256, (string?)baseline["dataSourceSha256"]);
        Assert.Equal("independentPilotPlanStatic", (string?)baseline["scope"]);
        Assert.Equal(Hash("""[["implant",1,2082],["booster",1,9950]]"""), (string?)baseline["planHash"]);
        Assert.Equal(Hash("""["untrained",0,[]]"""), (string?)baseline["pilot"]!["profileHash"]);
        Assert.Equal("untrained", (string?)baseline["pilot"]!["mode"]);
        Assert.Equal("unsatisfied", (string?)baseline["prerequisiteStatus"]);
        AssertCoverage(baseline, "complete", 2, 2, 2);
        AssertSelection(baseline, Booster);
        Assert.Equal(1_800_000, Reading(baseline, 330));
        Assert.Equal(0.2, Reading(baseline, 1089));

        var trained = Mixed with { PilotMode = "profile", Profile = Profile((3411, 2), (3405, 1)) };
        var revised = Result(await host.Query(Method, trained with { Items = [Implant, Booster] }));
        Assert.Equal((string?)baseline["planHash"], (string?)revised["planHash"]);
        Assert.Equal(Hash("""["profile",0,[[3405,1],[3411,2]]]"""), (string?)revised["pilot"]!["profileHash"]);
        Assert.Equal("satisfied", (string?)revised["prerequisiteStatus"]);
        Assert.Equal(2_160_000, Reading(revised, 330));
        Assert.Equal(2, revised["prerequisites"]!.AsArray().Count);
        Assert.All(revised["prerequisites"]!.AsArray(), r => Assert.True((bool)r!["met"]!));

        var implant = Result(await host.Query(Method, trained with { Selected = Implant }));
        Assert.Equal((string?)revised["planHash"], (string?)implant["planHash"]);
        Assert.True(JsonNode.DeepEquals(revised["pilot"], implant["pilot"]));
        AssertSelection(implant, Implant);
        Assert.Equal(0, Reading(implant, 175));

        // Train a charge skill, two module skills and a combat drone skill in the hull-free graph.
        var fittedSkills = trained with { Profile = Profile((3411, 2), (3405, 1),
            (3320, 5), (11579, 5), (20209, 5), (12484, 5)) };
        var fittedSkillBooster = Result(await host.Query(Method, fittedSkills));
        AssertCoverage(fittedSkillBooster, "complete", 2, 2, 2);
        Assert.Equal(2_160_000, Reading(fittedSkillBooster, 330));
        var fittedSkillImplant = Result(await host.Query(Method, fittedSkills with { Selected = Implant }));
        Assert.Equal(3, Reading(fittedSkillImplant, 178));

        var overrideLevel = trained with { Profile = new SkillProfile(new Dictionary<int, int>
            { [3405] = 0, [3411] = 2 }, 1) };
        var explicitZero = Result(await host.Query(Method, overrideLevel));
        Assert.Equal(Hash("""["profile",1,[[3405,0],[3411,2]]]"""), (string?)explicitZero["pilot"]!["profileHash"]);
        Assert.Equal("unsatisfied", (string?)explicitZero["prerequisiteStatus"]);
        Assert.Equal(1_800_000, Reading(explicitZero, 330));

        var durationImplant = new PlanSlotRequest("implant", 8, 27147);
        var withDurationImplant = Result(await host.Query(Method, Mixed with { Items = [Booster, durationImplant] }));
        Assert.Equal(1_890_000, Reading(withDurationImplant, 330));
    }

    [Fact]
    public async Task RealHostReportsWholeDraftWithoutSelectionAndMeasuresAdmittedSubset()
    {
        await using var host = new ScenarioStdioClient();
        var empty = Result(await host.Query(Method, Mixed with { Items = [], Selected = null }));
        AssertCoverage(empty, "complete", 0, 0, 0);
        Assert.Equal("satisfied", (string?)empty["prerequisiteStatus"]);
        Assert.Empty(empty["prerequisites"]!.AsArray());
        Assert.Null(empty["selected"]);

        var wrongSlot = Implant with { Slot = 2 };
        var partial = Mixed with { Items = [Booster, wrongSlot], PilotMode = "profile", Profile = Profile((3405, 1)) };
        var withSelection = Result(await host.Query(Method, partial));
        AssertCoverage(withSelection, "partial", 2, 1, 1);
        Assert.Equal("unknown", (string?)withSelection["prerequisiteStatus"]);
        Assert.Equal(2_160_000, Reading(withSelection, 330));
        Assert.Equal("PLAN_SLOT_MISMATCH", (string?)withSelection["issues"]![0]!["code"]);
        Assert.Equal(Hash("""[["implant",2,2082],["booster",1,9950]]"""), (string?)withSelection["planHash"]);

        var withoutSelection = Result(await host.Query(Method, partial with { Selected = null }));
        Assert.Null(withoutSelection["selected"]);
        foreach (var key in new[] { "coverage", "prerequisiteStatus", "prerequisites", "issues", "planHash", "pilot" })
            Assert.True(JsonNode.DeepEquals(withSelection[key], withoutSelection[key]));

        var rejected = Result(await host.Query(Method, partial with { Selected = wrongSlot }));
        AssertSelection(rejected, wrongSlot);
        Assert.Equal("slotNotAdmitted", (string?)rejected["selected"]!["unavailableReason"]);
        Assert.Empty(rejected["selected"]!["readings"]!.AsObject());
        var unknown = new PlanSlotRequest("booster", 1, int.MaxValue);
        var unavailable = Result(await host.Query(Method, partial with { Items = [unknown], Selected = unknown }));
        AssertCoverage(unavailable, "unavailable", 1, 0, 0);
        Assert.Equal("unknown", (string?)unavailable["prerequisiteStatus"]);
        Assert.Equal("PLAN_UNKNOWN_TYPE", (string?)unavailable["issues"]![0]!["code"]);
    }

    [Fact]
    public async Task RealHostRejectsMismatchedOrAmbiguousOwnershipAndStrictProfileViolations()
    {
        await using var host = new ScenarioStdioClient();
        foreach (var request in new[]
        {
            Mixed with { Selected = Booster with { TypeId = Implant.TypeId } },
            Mixed with { Selected = Booster with { Kind = "implant" } },
            Mixed with { Selected = Booster with { Slot = 2 } },
            Mixed with { Items = [Booster, Booster with { TypeId = 15463 }] },
            Mixed with { Items = [Booster, Booster with { Slot = 2 }] },
            Mixed with { Items = [Booster, null!] },
            Mixed with { Profile = Profile((3405, 1)) },
            Mixed with { PilotMode = "profile", Profile = Profile((3405, 6)) },
            Mixed with { PilotMode = "profile", Profile = Profile((9950, 1)) },
        })
            Assert.Equal(-32602, (int)(await host.Query(Method, request))["error"]!["code"]!);

        var alias = JsonNode.Parse("""
            {"schemaVersion":"pilot-plan-v1","items":[],"pilotMode":"profile",
             "profile":{"defaultLevel":0,"levels":{"03405":0}}}
            """)!;
        Assert.Equal(-32602, (int)(await host.Query(Method, alias))["error"]!["code"]!);
        alias["profile"] = null;
        Assert.Equal(-32602, (int)(await host.Query(Method, alias))["error"]!["code"]!);
    }

    private static SkillProfile Profile(params (int Id, int Level)[] levels)
        => new(levels.ToDictionary(level => level.Id, level => level.Level), 0);

    private static JsonNode Result(JsonNode response) => Assert.IsAssignableFrom<JsonNode>(response["result"]);

    private static void AssertCoverage(JsonNode result, string status, int requested, int admitted, int evaluated)
    {
        var coverage = result["coverage"]!;
        Assert.Equal(status, (string?)coverage["status"]);
        Assert.Equal(requested, (int)coverage["requestedSlots"]!);
        Assert.Equal(admitted, (int)coverage["admittedSlots"]!);
        Assert.Equal(evaluated, (int)coverage["evaluatedSlots"]!);
    }

    private static void AssertSelection(JsonNode result, PlanSlotRequest slot)
    {
        var echoed = result["selected"]!["item"]!;
        Assert.Equal(slot.Kind, (string?)echoed["kind"]);
        Assert.Equal(slot.Slot, (int)echoed["slot"]!);
        Assert.Equal(slot.TypeId, (int)echoed["typeId"]!);
    }

    private static double Reading(JsonNode result, int attribute)
    {
        var reading = result["selected"]!["readings"]![attribute.ToString()]!;
        Assert.Null(reading["unavailableReason"]);
        return (double)reading["value"]!;
    }

    private static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}
