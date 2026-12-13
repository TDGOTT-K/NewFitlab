using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Check;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class SentryApplicationTests
{
    internal static JsonNode Read(string path)
        => JsonNode.Parse(File.ReadAllText(Path.Join(ScenarioStdioClient.Root, path)))!;
    internal static JsonNode Fixture => Read("tests/fixtures/sentry-application-v1/pyfa.json");
    internal static JsonNode Schema => Read("src/NEngine.Host/Fitting/sentry-application-v1.schema.json")["$defs"]!;
    internal static SentryApplicationRequest Request(JsonNode? sample = null)
        => (sample ?? Fixture["samples"]![0]!)["request"]!.Deserialize<SentryApplicationRequest>(FitEvalContract.Json)!;
    internal static SentryApplicationResponse Project(SentryApplicationRequest request)
        => new SentryApplication(new(Shared.Data)).Project(request);

    [Fact]
    public async Task RealHostAndTypedProducerMatchAllNewNativeFittedControlsAndFinalProvenance()
    {
        var fixture = Fixture;
        Assert.Equal(TurretApplication.ReferenceRevision, (string?)fixture["revision"]);
        Assert.Equal(Shared.Data.SourceSha256, (string?)fixture["dataSourceSha256"]);
        Assert.Equal(50, fixture["samples"]!.AsArray().Count);
        await using var host = new ScenarioStdioClient();
        foreach (var sample in fixture["samples"]!.AsArray())
        {
            var request = Request(sample);
            var reply = await host.Query("fit.sentryApplication", request);
            Assert.Null(reply["error"]);
            var actual = reply["result"]!.Deserialize<SentryApplicationResponse>(FitEvalContract.Json)!;
            Assert.Equal("available", actual.Status); Assert.Null(actual.UnavailableReason);
            Assert.Equal(Shared.Data.Build, actual.DataBuild);
            Assert.Equal(Shared.Data.SourceSha256, actual.DataSourceSha256);
            Assert.Equal(request.Target, actual.Target);
            Assert.Equal(request.Fit.Drones[0].TypeId, actual.Source!.DroneTypeId);
            Assert.Equal(request.Fit.Drones[0].Count, actual.Source.Count);
            Assert.Equal(request.Fit.Drones[0].Active, actual.Source.RequestedActiveCount);
            Assert.Equal((double)request.Fit.Drones[0].Active, actual.Source.EffectiveActiveCount);
            Assert.Equal(10, actual.Source.EffectId);
            Assert.Contains("lockAndDroneControlRangeAvailable", actual.Assumptions);
            foreach (var key in new[] { "attributes", "geometry", "rangeFactor", "trackingFactor",
                "hitProbability", "meanDamageMultiplier", "perUnit", "selectedStack" })
                Compare(sample![key]!, reply["result"]![key]!);
            var session = new FittingSession(Shared.Data);
            var compiled = FitCompiler.Compile(Shared.Data, new FitEvaluator(session).Admit(request.Fit));
            var evaluated = compiled.Evaluate();
            var direct = FitSentryApplication.Compute(compiled, evaluated, request.DronePath, request.Target);
            Assert.Equal(direct.PerUnit, actual.PerUnit); Assert.Equal(direct.SelectedStack, actual.SelectedStack);
            Assert.Equal(direct.HitProbability, actual.HitProbability);
            Assert.Equal(evaluated.Issues, actual.Issues);
            Assert.Equal(16, actual.Attributes!.Provenance.Count);
            foreach (var source in actual.Attributes.Provenance)
                Assert.Equal(evaluated.Items[source.Path][source.AttributeId], source.Value);
            Assert.All(actual.Attributes.Provenance, p => Assert.Equal("finalAttribute", p.Origin));
            Near(evaluated.Stats["dps.drone"], actual.SelectedStack!.UnconditionedHpPerSecond.Total);
            Near(evaluated.Stats["volley.total"], actual.SelectedStack.UnconditionedShot.Total);
            if (request.Target.TransverseSpeedMetersPerSecond == 0)
                Assert.True(actual.MeanDamageMultiplier > 1);
        }
    }

    [Theory]
    [InlineData(645, 5, 6, 5, "DRONE_ACTIVE_LIMIT")]
    [InlineData(626, 5, 5, 3, "DRONE_BANDWIDTH_OVERLOAD")]
    [InlineData(645, 2, 5, 2, "DRONE_ACTIVE_LIMIT")]
    public void PartialAllocationMatchesOrdinaryFinalCountAndBandwidth(int hull, int skill, int requested,
        int effective, string warning)
    {
        var baseline = Request();
        var fit = baseline.Fit with { HullTypeId = hull, Skills = new SkillProfile(new Dictionary<int, int>(), skill),
            Drones = [new(0, 23561, requested, requested)] };
        var actual = Project(baseline with { Fit = fit });
        Assert.Equal("available", actual.Status);
        Assert.Equal(requested, actual.Source!.RequestedActiveCount);
        Assert.Equal((double)effective, actual.Source.EffectiveActiveCount);
        Assert.Contains(actual.Issues, i => i.Code == warning);
        var legal = Project(baseline with { Fit = fit with { Drones = [new(0, 23561, effective, effective)] } });
        Assert.Equal(legal.SelectedStack, actual.SelectedStack);
        var capacity = new FitDroneCapacity(2.5, 75);
        Assert.Equal(2.5, capacity.Take(5, 25)); // Existing fractional final count, no extra integer rounding.
        Assert.Equal(0, capacity.Take(1, 5));
    }

    [Fact]
    public void InputOrderUtilityOccupancyFightersAndDuplicateIdentityPreserveOrdinaryAllocation()
    {
        var baseline = Request();
        Assert.True(Shared.Data.TryFindType("Hornet EC-300", out var utility));
        Assert.True(Shared.Data.TryFindType("Firbolg I", out var fighter));
        var selected = new FitDroneRequest(7, 23561, 5, 5);
        foreach (var first in new FitDroneRequest[] { new(3, utility, 5, 5), new(3, fighter, 1, 1) })
        {
            var fit = baseline.Fit with { Drones = [first, selected] };
            var actual = Project(baseline with { Fit = fit, DronePath = "drone:7" });
            Assert.Equal(first.TypeId == utility ? "capacityLimited" : "available", actual.Status);
            Assert.Equal(first.TypeId == utility ? 0.0 : 5.0, actual.Source!.EffectiveActiveCount);
            Assert.Equal(new FitEvaluator(new(Shared.Data)).Evaluate(fit).Issues, actual.Issues);
            var excluded = Project(baseline with { Fit = fit, DronePath = "drone:3" });
            Assert.Equal("unsupportedFamily", excluded.Status); Missing(excluded);
        }
        var reordered = Project(baseline with { Fit = baseline.Fit with
            { Drones = [selected, new(3, utility, 5, 5)] }, DronePath = "drone:7" });
        Assert.Equal("available", reordered.Status); Assert.Equal(5.0, reordered.Source!.EffectiveActiveCount);
        var duplicate = Project(baseline with { Fit = baseline.Fit with
            { Drones = [new(0, utility, 0, 0), new(0, 23561, 1, 1)] } });
        Assert.Equal("unsupportedFamily", duplicate.Status); Assert.Equal(utility, duplicate.Source!.DroneTypeId);
        Assert.Contains(duplicate.Issues, i => i.Code == "DRONE_GROUP_INDEX_OCCUPIED");
    }

    [Theory]
    [InlineData(23561, 0, 0, "inactive")]
    [InlineData(23561, 1, 0, "inactive")]
    [InlineData(23561, 1, 2, "notAdmitted")]
    [InlineData(2456, 1, 1, "unsupportedFamily")]
    [InlineData(31886, 1, 1, "unsupportedFamily")]
    [InlineData(23707, 1, 1, "unsupportedFamily")]
    public void InactiveInvalidAndNonConventionalSourcesHaveExplicitNullResults(int type, int count,
        int active, string status)
    {
        var baseline = Request();
        var actual = Project(baseline with { Fit = baseline.Fit with { Drones = [new(0, type, count, active)] } });
        Assert.Equal(status, actual.Status); Missing(actual);
    }

    [Fact]
    public void MutatedSourcesStayExcludedUsingExistingCompleteRollAdmission()
    {
        var data = CaseFiles.ReadCase(Path.Join(ScenarioStdioClient.Root, "cases/fits/mut-light-drone-max.json"));
        var fit = Eft.Parse(Shared.Data, data.Eft, SkillProfile.AllFive).Fit!;
        var drone = fit.Drones[0]; var mutation = drone.Mutation!;
        var baseline = Request();
        var actual = Project(baseline with { Fit = baseline.Fit with { Drones = [new(0, drone.TypeId, 1, 1,
            new(mutation.BaseTypeId, mutation.MutaplasmidTypeId,
                mutation.Values.Select(p => new FitMutationRollRequest(p.Key, p.Value)).ToArray()))] } });
        Assert.Equal("unsupportedFamily", actual.Status); Missing(actual);
    }

    [Fact]
    public void MiningAndZeroEffectiveCapacityAreExplicitlyNotAnAppliedZeroVolley()
    {
        var baseline = Request();
        Assert.True(Shared.Data.TryFindType("Mining Drone I", out var mining));
        var excluded = Project(baseline with { Fit = baseline.Fit with { Drones = [new(0, mining, 1, 1)] } });
        Assert.Equal("unsupportedFamily", excluded.Status); Missing(excluded);
        var zero = Project(baseline with { Fit = baseline.Fit with { Skills = new(new Dictionary<int, int>(), 0) } });
        Assert.Equal("capacityLimited", zero.Status); Assert.Equal(0.0, zero.Source!.EffectiveActiveCount);
        Assert.Equal(1, zero.Source.RequestedActiveCount); Missing(zero);
        Assert.Contains(zero.Issues, i => i.Code == "DRONE_ACTIVE_LIMIT");
    }

    [Theory]
    [InlineData("drone:0", 620)]
    [InlineData("drone:0", 118)]
    [InlineData("ship", 162)]
    [InlineData("ship", 1271)]
    [InlineData("char", 352)]
    public void SyntheticMissingDeclaredFinalSlotsNeverUseBaseValueFallback(string path, int id)
    {
        var request = Request();
        var compiled = FitCompiler.Compile(Shared.Data, new FitEvaluator(new(Shared.Data)).Admit(request.Fit));
        var evaluated = compiled.Evaluate(); evaluated.Items[path].Remove(id); // Memory only; never file teardown.
        var actual = FitSentryApplication.Compute(compiled, evaluated, request.DronePath, request.Target);
        Assert.Equal(SentryApplicationStatus.Unavailable, actual.Status); Assert.Null(actual.SelectedStack);
    }

    [Fact]
    public void FaultsInvalidFinalAttributesAndOverflowGeometryAreNotZeroOutput()
    {
        var request = Request();
        var compiled = FitCompiler.Compile(Shared.Data, new FitEvaluator(new(Shared.Data)).Admit(request.Fit));
        foreach (var id in new[] { 51, 160, 620, 64, 162, 37 })
        {
            var result = compiled.Evaluate(); result.Items["drone:0"][id] = id == 37 ? 2 : 0;
            var actual = FitSentryApplication.Compute(compiled, result, request.DronePath, request.Target);
            Assert.Equal(SentryApplicationStatus.Unavailable, actual.Status); Assert.Null(actual.SelectedStack);
        }
        var faulted = compiled.Evaluate();
        ((List<FitIssue>)faulted.Issues).Add(new(IssueSeverity.Warning, "ATTRIBUTE_FAULT", "ship", "synthetic fault"));
        var unavailable = FitSentryApplication.Compute(compiled, faulted, request.DronePath, request.Target);
        Assert.Equal("incompleteFitAttributes", unavailable.UnavailableReason);
        var nonfinite = compiled.Evaluate(); nonfinite.Items["drone:0"][64] = double.NaN;
        Assert.Null(FitSentryApplication.Compute(compiled, nonfinite, request.DronePath, request.Target).SelectedStack);
        var overflow = Project(request with { Target = new(40, double.MaxValue, 1, double.MaxValue) });
        Assert.Equal("nonFiniteGeometry", overflow.UnavailableReason); Missing(overflow);
        var far = Project(request with { Target = new(double.Epsilon, double.MaxValue, double.MaxValue, 0) });
        Assert.Equal("available", far.Status); Assert.Equal(0, far.SelectedStack!.ExpectedShot.Total);
    }

    [Theory]
    [InlineData("unpublished")]
    [InlineData("mobileGroup")]
    [InlineData("defaultEffect")]
    public void SyntheticDeclarationChangesCannotEnterTheBoundedFamily(string change)
    {
        var path = Environment.GetEnvironmentVariable(StaticData.PathVariable)
            ?? Path.Join(ScenarioStdioClient.Root, ".cache/static/current.bin");
        var tables = StaticFormat.Read(File.ReadAllBytes(path));
        var request = Request(); var id = request.Fit.Drones[0].TypeId;
        for (var i = 0; i < tables.Types.Length; i++)
        {
            var type = tables.Types[i];
            if (type.TypeId != id) continue;
            if (change == "unpublished") tables.Types[i] = type with { Published = false };
            if (change == "mobileGroup") tables.Types[i] = type with { GroupId = 101 };
            if (change == "defaultEffect")
                for (var e = type.EffectStart; e < type.EffectStart + type.EffectCount; e++)
                    tables.TypeEffects[e] = tables.TypeEffects[e] with { IsDefault = false };
        }
        var actual = new SentryApplication(new(StaticData.FromTables(tables))).Project(request);
        Assert.Equal("unsupportedFamily", actual.Status); Missing(actual);
    }

    internal static void Missing(SentryApplicationResponse actual)
    {
        Assert.NotEmpty(actual.UnavailableReason!); Assert.Null(actual.Attributes); Assert.Null(actual.Geometry);
        Assert.Null(actual.RangeFactor); Assert.Null(actual.TrackingFactor); Assert.Null(actual.HitProbability);
        Assert.Null(actual.MeanDamageMultiplier); Assert.Null(actual.PerUnit); Assert.Null(actual.SelectedStack);
    }
    internal static void Compare(JsonNode expected, JsonNode actual)
    {
        if (expected is JsonObject obj)
            foreach (var pair in obj) Compare(pair.Value!, actual[pair.Key]!);
        else Near((double)expected, (double)actual);
    }
    internal static void Near(double expected, double actual)
        => Assert.True(double.IsFinite(actual) && Math.Abs(expected - actual) <= 1e-9 * Math.Max(1, Math.Abs(expected)),
            $"Expected {expected:R}, actual {actual:R}");
}
