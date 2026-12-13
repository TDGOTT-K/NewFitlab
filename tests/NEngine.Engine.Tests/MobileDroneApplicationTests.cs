using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Check;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Host.Fitting;
using Xunit;
using static NEngine.Engine.Tests.SentryApplicationTests;

namespace NEngine.Engine.Tests;

public sealed class MobileDroneApplicationTests
{
    internal static JsonNode Controls => Read("tests/fixtures/mobile-drone-application-v1/pyfa.json");
    internal static JsonNode Contract
        => Read("src/NEngine.Host/Fitting/mobile-drone-application-v1.schema.json")["$defs"]!;
    internal static MobileDroneApplicationRequest Input(JsonNode? sample = null)
        => (sample ?? Controls["samples"]![0]!)["request"]!
            .Deserialize<MobileDroneApplicationRequest>(FitEvalContract.Json)!;
    internal static MobileDroneApplicationResponse Apply(MobileDroneApplicationRequest request)
        => new MobileDroneApplication(new(Shared.Data)).Project(request);

    [Fact]
    public async Task AllNewNativeFittedControlsMatchRealHostTypedProducerFinalAttributesAndBaseOutput()
    {
        var fixture = Controls;
        Assert.Equal(TurretApplication.ReferenceRevision, (string?)fixture["revision"]);
        Assert.Equal(Shared.Data.SourceSha256, (string?)fixture["dataSourceSha256"]);
        Assert.Equal(189, fixture["samples"]!.AsArray().Count);
        Assert.Equal(24, fixture["declarations"]!["types"]!.AsArray().Count);
        await using var host = new ScenarioStdioClient();
        foreach (var sample in fixture["samples"]!.AsArray())
        {
            var request = Input(sample);
            var reply = await host.Query("fit.mobileDroneApplication", request);
            Assert.Null(reply["error"]);
            var actual = reply["result"]!.Deserialize<MobileDroneApplicationResponse>(FitEvalContract.Json)!;
            Assert.Equal("available", actual.Status); Assert.Null(actual.UnavailableReason);
            Assert.Equal(Shared.Data.Build, actual.DataBuild);
            Assert.Equal(Shared.Data.SourceSha256, actual.DataSourceSha256);
            Assert.Equal(request.Target, actual.Target); Assert.Equal(request.Attacker, actual.Attacker);
            Assert.Equal(request.GraphMode, actual.GraphMode);
            Assert.Equal(request.Fit.Drones[0].TypeId, actual.Source!.DroneTypeId);
            Assert.Equal(request.Fit.Drones[0].Count, actual.Source.Count);
            Assert.Equal(request.Fit.Drones[0].Active, actual.Source.RequestedActiveCount);
            Assert.Equal((double)request.Fit.Drones[0].Active, actual.Source.EffectiveActiveCount);
            Assert.Equal(10, actual.Source.EffectId);
            Assert.Equal((string?)sample!["branch"], actual.Branch);
            Assert.Contains("explicitPyfaGraphModeNotDroneAi", actual.Assumptions);
            Assert.Contains("lockAndDroneControlRangeAvailable", actual.Assumptions);
            foreach (var key in new[] { "attributes", "geometry", "rangeFactor", "trackingFactor",
                "hitProbability", "meanDamageMultiplier", "perUnit", "selectedStack" })
                if (sample[key] is { } expected) Compare(expected, reply["result"]![key]!);
                else Assert.Null(reply["result"]![key]);
            var session = new FittingSession(Shared.Data);
            var compiled = FitCompiler.Compile(Shared.Data, new FitEvaluator(session).Admit(request.Fit));
            var evaluated = compiled.Evaluate();
            var mode = request.GraphMode switch { "auto" => MobileDroneGraphMode.Auto,
                "followTarget" => MobileDroneGraphMode.FollowTarget, _ => MobileDroneGraphMode.FollowAttacker };
            var direct = FitMobileDroneApplication.Compute(compiled, evaluated, request.DronePath,
                mode, request.Attacker, request.Target);
            Assert.Equal(direct.PerUnit, actual.PerUnit); Assert.Equal(direct.SelectedStack, actual.SelectedStack);
            Assert.Equal(direct.HitProbability, actual.HitProbability); Assert.Equal(evaluated.Issues, actual.Issues);
            Assert.Equal(16, actual.Attributes!.Provenance.Count);
            foreach (var source in actual.Attributes.Provenance)
                Assert.Equal(evaluated.Items[source.Path][source.AttributeId], source.Value);
            Near(evaluated.Stats["dps.drone"], actual.SelectedStack!.UnconditionedHpPerSecond.Total);
            Near(evaluated.Stats["volley.total"], actual.SelectedStack.UnconditionedShot.Total);
            if (actual.Branch == "catchUpAssumption")
            { Assert.Equal(1, actual.HitProbability); Assert.True(actual.MeanDamageMultiplier > 1); }
        }
    }

    [Fact]
    public void CatchUpDoesNotEvaluateGeometryAndTrackingUsesRelativeTransverseMotion()
    {
        var baseline = Input();
        var far = baseline with { Target = baseline.Target with
            { RangeMeters = double.MaxValue, RadiusMeters = double.MaxValue } };
        foreach (var mode in new[] { "auto", "followTarget" })
        {
            var assumed = Apply(far with { GraphMode = mode });
            Assert.Equal("available", assumed.Status); Assert.Equal("catchUpAssumption", assumed.Branch);
            Assert.Equal(1, assumed.HitProbability); Assert.Null(assumed.Geometry);
            Assert.Null(assumed.RangeFactor); Assert.Null(assumed.TrackingFactor);
        }
        var cancelled = Apply(Input(Controls["samples"]![4]));
        var opposed = Apply(Input(Controls["samples"]![2]));
        Assert.Equal("carrierCentreTracking", cancelled.Branch);
        Assert.Equal("carrierCentreTracking", opposed.Branch);
        Assert.Equal(0, cancelled.Geometry!.AngularSpeedRadPerSecond);
        Assert.Equal(1, cancelled.TrackingFactor); Assert.True(opposed.TrackingFactor < 1);
        var capped = Apply(Input(Controls["samples"]![4]) with { Attacker = new(double.MaxValue, 90) });
        Assert.Equal(cancelled.Geometry, capped.Geometry); Assert.Equal(cancelled.SelectedStack, capped.SelectedStack);
    }

    [Theory]
    [InlineData(645, 5, 6, 5, "DRONE_ACTIVE_LIMIT")]
    [InlineData(626, 5, 5, 3, "DRONE_BANDWIDTH_OVERLOAD")]
    [InlineData(645, 2, 5, 2, "DRONE_ACTIVE_LIMIT")]
    public void ExistingAllocationNotNativeFlightUsesFinalCountAndBandwidth(int hull, int skill, int requested,
        int effective, string warning)
    {
        var baseline = Input();
        var fit = baseline.Fit with { HullTypeId = hull, Skills = new(new Dictionary<int, int>(), skill),
            Drones = [new(0, 2446, requested, requested)] };
        var actual = Apply(baseline with { Fit = fit });
        Assert.Equal("available", actual.Status); Assert.Equal((double)effective, actual.Source!.EffectiveActiveCount);
        Assert.Contains(actual.Issues, i => i.Code == warning);
        var legal = Apply(baseline with { Fit = fit with { Drones = [new(0, 2446, effective, effective)] } });
        Assert.Equal(legal.SelectedStack, actual.SelectedStack);
    }

    [Fact]
    public void UtilityOccupancyFightersDuplicatesZeroAndFractionalFinalCapacityRetainExistingPolicy()
    {
        var baseline = Input();
        Assert.True(Shared.Data.TryFindType("Hornet EC-300", out var utility));
        Assert.True(Shared.Data.TryFindType("Firbolg I", out var fighter));
        var selected = new FitDroneRequest(7, 2446, 5, 5);
        foreach (var first in new FitDroneRequest[] { new(3, utility, 5, 5), new(3, fighter, 1, 1) })
        {
            var actual = Apply(baseline with { Fit = baseline.Fit with { Drones = [first, selected] },
                DronePath = "drone:7" });
            Assert.Equal(first.TypeId == utility ? "capacityLimited" : "available", actual.Status);
            Assert.Equal(first.TypeId == utility ? 0.0 : 5.0, actual.Source!.EffectiveActiveCount);
        }
        var reordered = Apply(baseline with { Fit = baseline.Fit with
            { Drones = [selected, new(3, utility, 5, 5)] }, DronePath = "drone:7" });
        Assert.Equal(5.0, reordered.Source!.EffectiveActiveCount);
        var duplicate = Apply(baseline with { Fit = baseline.Fit with
            { Drones = [new(0, utility, 0, 0), new(0, 2446, 1, 1)] } });
        Assert.Equal(utility, duplicate.Source!.DroneTypeId); Assert.Equal("unsupportedFamily", duplicate.Status);
        Assert.Contains(duplicate.Issues, i => i.Code == "DRONE_GROUP_INDEX_OCCUPIED");
        var count = new FitDroneCapacity(2.5, 125); Assert.Equal(2.5, count.Take(5, 25));
        var five = baseline with { Fit = baseline.Fit with { Drones = [new(0, 2446, 5, 5)] } };
        var compiled = Compile(five); var result = compiled.Evaluate(); result.Items["char"][352] = 2.5;
        Assert.Equal(2.5, Compute(compiled, result, five).Source!.EffectiveActiveCount);
        var zero = Apply(baseline with { Fit = baseline.Fit with { Skills = new(new Dictionary<int, int>(), 0) } });
        Assert.Equal("capacityLimited", zero.Status); Absent(zero);
    }

    [Theory]
    [InlineData(2454, 0, 0, "inactive")]
    [InlineData(2454, 1, 0, "inactive")]
    [InlineData(2454, 1, 2, "notAdmitted")]
    [InlineData(23561, 1, 1, "unsupportedFamily")]
    [InlineData(31886, 1, 1, "unsupportedFamily")]
    [InlineData(23707, 1, 1, "unsupportedFamily")]
    public void InactiveUnadmittedSentryFactionAndUtilityAreNotZeroExpectedVolleys(int type, int count,
        int active, string status)
    {
        var baseline = Input();
        var actual = Apply(baseline with { Fit = baseline.Fit with { Drones = [new(0, type, count, active)] } });
        Assert.Equal(status, actual.Status); Absent(actual);
    }

    [Fact]
    public void MiningAndMutationsStayOutsideIdentityBoundary()
    {
        var baseline = Input(); Assert.True(Shared.Data.TryFindType("Mining Drone I", out var mining));
        Assert.True(Shared.Data.TryFindType("Firbolg I", out var fighter));
        foreach (var type in new[] { mining, fighter })
        {
            var excluded = Apply(baseline with { Fit = baseline.Fit with { Drones = [new(0, type, 1, 1)] } });
            Assert.Equal("unsupportedFamily", excluded.Status); Absent(excluded);
        }
        var data = CaseFiles.ReadCase(Path.Join(ScenarioStdioClient.Root, "cases/fits/mut-light-drone-max.json"));
        var drone = Eft.Parse(Shared.Data, data.Eft, SkillProfile.AllFive).Fit!.Drones[0];
        var mutation = drone.Mutation!;
        var actual = Apply(baseline with { Fit = baseline.Fit with { Drones = [new(0, drone.TypeId, 1, 1,
            new(mutation.BaseTypeId, mutation.MutaplasmidTypeId,
                mutation.Values.Select(p => new FitMutationRollRequest(p.Key, p.Value)).ToArray()))] } });
        Assert.Equal("unsupportedFamily", actual.Status); Absent(actual);
    }

    [Theory]
    [InlineData("drone:0", 620)]
    [InlineData("drone:0", 117)]
    [InlineData("drone:0", 37)]
    [InlineData("ship", 162)]
    [InlineData("ship", 1271)]
    [InlineData("char", 352)]
    public void SyntheticMissingDeclaredFinalSlotsNeverFallBackToBaseValues(string path, int id)
    {
        var request = Input(); var compiled = Compile(request);
        var result = compiled.Evaluate(); result.Items[path].Remove(id); // In-memory missing-slot control only.
        var actual = Compute(compiled, result, request);
        Assert.Equal(SentryApplicationStatus.Unavailable, actual.Status); Assert.Null(actual.SelectedStack);
    }

    [Fact]
    public void FaultsInvalidAttributesAndOverflowAreUnavailableButMathematicalZeroRemainsAvailable()
    {
        var request = Input(); var compiled = Compile(request);
        foreach (var (id, value) in new[] { (51, 0.0), (160, 0.0), (620, 0.0), (37, 1.0), (64, double.NaN) })
        {
            var result = compiled.Evaluate(); result.Items["drone:0"][id] = value;
            Assert.Equal(SentryApplicationStatus.Unavailable, Compute(compiled, result, request).Status);
        }
        var faulted = compiled.Evaluate();
        ((List<FitIssue>)faulted.Issues).Add(new(IssueSeverity.Warning, "ATTRIBUTE_FAULT", "ship", "synthetic fault"));
        Assert.Equal("incompleteFitAttributes", Compute(compiled, faulted, request).UnavailableReason);
        var overflow = Apply(request with { GraphMode = "followAttacker",
            Target = request.Target with { RangeMeters = double.MaxValue, RadiusMeters = double.MaxValue } });
        Assert.Equal("nonFiniteGeometry", overflow.UnavailableReason); Absent(overflow);
        var far = Apply(request with { GraphMode = "followAttacker",
            Target = request.Target with { RangeMeters = double.MaxValue, SignatureRadiusMeters = double.Epsilon } });
        Assert.Equal("available", far.Status); Assert.Equal(0, far.SelectedStack!.ExpectedShot.Total);
    }

    [Theory]
    [InlineData("unpublished")]
    [InlineData("category")]
    [InlineData("group")]
    [InlineData("defaultEffect")]
    [InlineData("duplicateDefault")]
    [InlineData("wrongSizeSkill")]
    [InlineData("attackMetadata")]
    public void SyntheticDeclarationChangesCannotBroadenFamily(string change)
    {
        var path = Environment.GetEnvironmentVariable(StaticData.PathVariable)
            ?? Path.Join(ScenarioStdioClient.Root, ".cache/static/current.bin");
        var tables = StaticFormat.Read(File.ReadAllBytes(path)); var request = Input();
        for (var i = 0; i < tables.Types.Length; i++)
        {
            var type = tables.Types[i]; if (type.TypeId != request.Fit.Drones[0].TypeId) continue;
            if (change == "unpublished") tables.Types[i] = type with { Published = false };
            if (change == "category") tables.Types[i] = type with { CategoryId = 87 };
            if (change == "group") tables.Types[i] = type with { GroupId = 101 };
            if (change == "defaultEffect")
                for (var e = type.EffectStart; e < type.EffectStart + type.EffectCount; e++)
                    tables.TypeEffects[e] = tables.TypeEffects[e] with { IsDefault = false };
            if (change == "duplicateDefault")
            {
                tables.Types[i] = type with { EffectStart = tables.TypeEffects.Length, EffectCount = 2 };
                tables.TypeEffects = [.. tables.TypeEffects, new(10, true), new(10, true)];
            }
            if (change == "wrongSizeSkill")
                for (var s = type.SkillStart; s < type.SkillStart + type.SkillCount; s++)
                    if (tables.Skills[s].SkillTypeId == 3441)
                        tables.Skills[s] = tables.Skills[s] with { SkillTypeId = 24241 };
        }
        if (change == "attackMetadata")
            for (var i = 0; i < tables.Effects.Length; i++)
                if (tables.Effects[i].EffectId == 10)
                    tables.Effects[i] = tables.Effects[i] with { TrackingSpeedAttributeId = 0 };
        var actual = new MobileDroneApplication(new(StaticData.FromTables(tables))).Project(request);
        Assert.Equal("unsupportedFamily", actual.Status); Absent(actual);
    }

    private static CompiledFit Compile(MobileDroneApplicationRequest request)
        => FitCompiler.Compile(Shared.Data, new FitEvaluator(new(Shared.Data)).Admit(request.Fit));
    private static FitMobileDroneApplicationResult Compute(CompiledFit compiled, FitResult result,
        MobileDroneApplicationRequest request) => FitMobileDroneApplication.Compute(compiled, result,
            request.DronePath, MobileDroneGraphMode.Auto, request.Attacker, request.Target);
    internal static void Absent(MobileDroneApplicationResponse actual)
    {
        Assert.NotEmpty(actual.UnavailableReason!); Assert.Null(actual.Attributes); Assert.Null(actual.Branch);
        Assert.Null(actual.Geometry); Assert.Null(actual.RangeFactor); Assert.Null(actual.TrackingFactor);
        Assert.Null(actual.HitProbability); Assert.Null(actual.MeanDamageMultiplier);
        Assert.Null(actual.PerUnit); Assert.Null(actual.SelectedStack);
    }
}
