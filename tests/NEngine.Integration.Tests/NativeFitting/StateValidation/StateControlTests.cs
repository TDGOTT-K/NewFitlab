using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.StateValidation;

public sealed class StateControlTests
{
    [Theory]
    [InlineData("empty", true, true)]
    [InlineData("16-only", true, true)]
    [InlineData("passive-defaults", true, true)]
    [InlineData("ambiguous", true, true)]
    [InlineData("nondefault", true, true)]
    [InlineData("unknown", true, true)]
    [InlineData("unknown", false, false)]
    [InlineData("unknown-and-default", true, true)]
    [InlineData("unknown-and-ambiguous", true, true)]
    [InlineData("unknown-and-nondefault", true, true)]
    [InlineData("default-category2", true, false)]
    [InlineData("default16-and-activation", true, false)]
    [InlineData("passive-default-and-activation", true, false)]
    [InlineData("hot", false, true)]
    [InlineData("hot", true, true)]
    [InlineData("empty", false, true)]
    [InlineData("ambiguous-and-hot", true, true)]
    public void AdmittedControlsComparePublicDiscoveryAndAnalyze(string shape, bool active, bool hot)
    {
        var files = Control(shape);
        var request = ApplicationFixture.Request(active: active, hot: hot);
        request["items"]![0]!.AsObject().Remove("chargeTypeId");
        using var fixture = new EffectFixture(files, request);
        Compare(fixture, request, active, hot);
    }

    internal static StaticDataFixture Control(string shape)
    {
        var files = EffectFixture.Control(9000, []);
        ApplicationFixture.AddEffect(files, 16, 1);
        ApplicationFixture.AddEffect(files, 9001, 0);
        ApplicationFixture.AddEffect(files, 9002, 1);
        ApplicationFixture.AddEffect(files, 9003, 2);
        ApplicationFixture.AddEffect(files, 9004, 5);
        ApplicationFixture.AddEffect(files, 9005, 999);
        (int, bool)[] references = shape switch
        {
            "empty" => [], "16-only" => [(16, true)],
            "passive-defaults" => [(9000, true), (9001, true)],
            "ambiguous" => [(9000, true), (9002, true)],
            "nondefault" => [(9002, false)], "unknown" => [(9005, false)],
            "unknown-and-default" => [(9005, false), (9002, true)],
            "unknown-and-ambiguous" => [(9005, false), (9000, true), (9002, true)],
            "unknown-and-nondefault" => [(9005, false), (9002, false)],
            "default-category2" => [(9003, true)],
            "default16-and-activation" => [(16, true), (9002, false)],
            "passive-default-and-activation" => [(9000, true), (9002, false)],
            "hot" => [(9004, false)],
            "ambiguous-and-hot" => [(9000, true), (9002, true), (9004, false)],
            _ => throw new ArgumentOutOfRangeException(nameof(shape)),
        };
        SetExactEffects(files, 20, references);
        // Explicit unsupported ship effect keeps these discovery controls outside full-graph qualification.
        ApplicationFixture.AddEffect(files, 9099);
        SetExactEffects(files, 10, (9099, false));
        return files;
    }

    private static void SetExactEffects(StaticDataFixture files, int type, params (int Id, bool Default)[] effects)
    {
        var rows = ApplicationFixture.Rows(files, "typeDogma");
        rows.Single(r => r["_key"]!.GetValue<int>() == type)["dogmaEffects"] =
            new JsonArray(effects.Select(e => (JsonNode?)new JsonObject
                { ["effectID"] = e.Id, ["isDefault"] = e.Default }).ToArray());
        InstanceFixture.Rows(files, "typeDogma", rows.ToArray());
    }

    internal static void Compare(EffectFixture fixture, JsonObject request, bool active, bool hot)
    {
        var module = fixture.Plan.Instances.Single(i => i.CategoryId == 7);
        var expected = EveModuleConfigurations.Describe(fixture.Store, module.TypeId, module.GroupId);
        var actual = EveOrdinaryStateValidation.Validate(fixture.Plan);
        StateAssertions.Discovery(expected, active, hot, actual);
        var analysis = new EveFitting(fixture.Store, useAnalysisCache: false)
            .Analyze(Wire.Parse<EveFitRequest>(request.ToJsonString()));
        Assert.False(analysis.StaticCoverageComplete);
        StateAssertions.Issues(analysis.Errors.Where(e => e.Code.StartsWith("MODULE_", StringComparison.Ordinal)),
            actual);
        StateAssertions.Origins(fixture.Plan, actual);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void ReorderedModulesKeepAllErrorsAndExactInputIdentity(bool reverse)
    {
        var request = ApplicationFixture.Request(active: true, hot: true);
        var items = request["items"]!.AsArray();
        items[0]!.AsObject().Remove("chargeTypeId");
        items[0]!["id"] = "module.a";
        var second = items[0]!.DeepClone(); second["id"] = "b";
        second.AsObject().Remove("chargeTypeId"); items.Add(second);
        if (reverse) { var first = items[0]!; items.RemoveAt(0); items.Add(first); }
        using var fixture = new EffectFixture(Control("empty"), request);
        var actual = EveOrdinaryStateValidation.Validate(fixture.Plan);
        Assert.Equal(4, actual.Count);
        Assert.Equal(reverse ? new[] { "b", "b", "module.a", "module.a" }
            : new[] { "module.a", "module.a", "b", "b" }, actual.Select(d => d.InstanceId));
        Assert.Equal(new[] { 0, 0, 1, 1 }, actual.Select(d => d.ModuleIndex));
        Assert.Equal(new[] { 2, 2, 3, 3 }, actual.Select(d => d.InstanceIndex));
        var analysis = new EveFitting(fixture.Store, useAnalysisCache: false)
            .Analyze(Wire.Parse<EveFitRequest>(request.ToJsonString()));
        StateAssertions.Issues(analysis.Errors.Where(e => e.Code.StartsWith("MODULE_", StringComparison.Ordinal)),
            actual);
        StateAssertions.Origins(fixture.Plan, actual);
    }

    [Theory]
    [InlineData(false, false)] [InlineData(true, false)] [InlineData(false, true)] [InlineData(true, true)]
    public void MissingDogmaIsADataRejectionOnlyWhenStateRequested(bool active, bool hot)
    {
        var files = Control("empty");
        InstanceFixture.Rows(files, "typeDogma", ApplicationFixture.Rows(files, "typeDogma")
            .Where(d => d["_key"]!.GetValue<int>() != 20).ToArray());
        using var fixture = new EffectFixture(files, ApplicationFixture.Request(active: active, hot: hot));
        var expected = Assert.Throws<EngineException>(() => EveModuleConfigurations.Describe(fixture.Store, 20, 20));
        Assert.Equal("SDE_RECORD_MISSING", expected.Code);
        var actual = EveOrdinaryStateValidation.Validate(fixture.Plan);
        if (!active && !hot) Assert.Empty(actual);
        else
        {
            var diagnostic = Assert.Single(actual);
            Assert.Equal(expected.Code, diagnostic.Code); Assert.Equal(expected.Message, diagnostic.Message);
            Assert.Equal(EveOrdinaryStateDiagnosticKind.DataMissing, diagnostic.Kind);
            Assert.Equal(EveOrdinaryStateReason.MissingTypeDogma, diagnostic.Reason);
            Assert.Null(diagnostic.DogmaSource);
        }
        StateAssertions.Origins(fixture.Plan, actual);
    }

    [Theory]
    [InlineData(false, true)] [InlineData(true, false)]
    public void InvalidOfflineRequestsFailBeforeMissingDogmaDiscovery(bool active, bool hot)
    {
        var files = Control("empty");
        InstanceFixture.Rows(files, "typeDogma", ApplicationFixture.Rows(files, "typeDogma")
            .Where(d => d["_key"]!.GetValue<int>() != 20).ToArray());
        files.Seal();
        var result = EveFitInstanceAdmission.Compile(
            InstanceFixture.Bytes(ApplicationFixture.Request(false, active, hot)), files.Admit());
        Assert.Null(result.Plan); Assert.Equal(EveFitInstanceFailure.State, result.Error!.Category);
        Assert.Equal(active ? "/items/0/active" : "/items/0/overheated", result.Error.Path);
    }
}
