using System.Text;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Host.Static;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Graph;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.StateValidation;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary;

public sealed class OrdinaryBoundaryTests
{
    [Theory]
    [InlineData("json", EveFitInstanceFailure.Json)]
    [InlineData("state", EveFitInstanceFailure.State)]
    [InlineData("identity", EveFitInstanceFailure.Identity)]
    public void InstanceFailurePrecedesApplicationAndQueries(string failure, EveFitInstanceFailure category)
    {
        var files = ApplicationFixture.Files(modifiers: []); files.Seal();
        var request = ApplicationFixture.Request();
        if (failure == "state") { request["items"]![0]!["online"] = false; request["items"]![0]!["active"] = true; }
        if (failure == "identity") request["buildNumber"] = 1;
        var bytes = failure == "json" ? Encoding.UTF8.GetBytes("{") : InstanceFixture.Bytes(request);
        var service = new EveNativeStaticService(files.Admit());
        var actual = service.EvaluateOrdinary(bytes, null!);
        var explained = service.ExplainOrdinaryInitialEvaluation(bytes, null!);
        Assert.Equal(EveNativeStaticState.InstanceRejected, actual.State); Assert.Equal(actual.State, explained.State);
        Assert.Equal(category, actual.InstanceAdmission.Error!.Category);
        Assert.Equal(actual.InstanceAdmission.Error, explained.InstanceAdmission.Error);
        Assert.Null(actual.Application); Assert.Null(explained.Application);
        Assert.Null(actual.GraphAdmission); Assert.Null(explained.GraphAdmission);
        Assert.Null(actual.Evaluation); Assert.Null(explained.Explanation);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void StateErrorsPrecedeEffectErrorsButKeepEveryCoverageAndSemanticDiagnostic(bool reverse)
    {
        var files = ApplicationFixture.Files(modifiers:
            [EffectFixture.Modifier(function: "LocationRequiredSkillModifier", skill: 3319)]);
        var request = ApplicationFixture.Request(active: true, hot: true);
        // This control compares state diagnostics, not an unsupported synthetic weapon/ammunition pairing.
        request["items"]![0]!.AsObject().Remove("chargeTypeId");
        var second = request["items"]![0]!.DeepClone(); second["id"] = "b";
        request["items"]!.AsArray().Add(second);
        if (reverse)
            request["items"] = new JsonArray(request["items"]!.AsArray().Reverse()
                .Select(n => n!.DeepClone()).ToArray());
        using var fixture = new EffectFixture(files, request);
        var bytes = InstanceFixture.Bytes(request);
        var service = new EveNativeStaticService(fixture.Data);
        var actual = service.EvaluateOrdinary(bytes, null!);
        Assert.Equal(EveNativeStaticState.ApplicationRejected, actual.State);
        Assert.Null(actual.GraphAdmission); Assert.Null(actual.Evaluation);
        var application = actual.Application!;
        Assert.Null(application.Plan); Assert.Equal(EveOrdinaryEffectFailure.State, application.Error!.Category);
        Assert.Null(application.Error.CoverageIndex);
        Assert.Equal("instances[2]/state", application.Error.Path);
        Assert.Equal(4, application.StateDiagnostics.Count);
        var expected = new EveFitting(fixture.Store, useAnalysisCache: false)
            .Analyze(Wire.Parse<EveFitRequest>(request.ToJsonString()));
        StateAssertions.Issues(expected.Errors.Where(e => e.Code.StartsWith("MODULE_", StringComparison.Ordinal)),
            application.StateDiagnostics);
        StateAssertions.Origins(actual.InstanceAdmission.Plan!, application.StateDiagnostics);
        OrdinaryAssertions.Coverage(actual.InstanceAdmission.Plan!, application);
        Assert.Equal(4, application.Coverage.Count);
        Assert.Equal(2, application.Coverage.Count(c => c.State == EveOrdinaryEffectState.Unsupported));
        Assert.All(application.Coverage.Where(c => c.Error is not null),
            c => Assert.Equal("DOGMA_PAYLOAD_SIGNATURE_UNVERIFIED", c.Error!.Code));
        Assert.Equal(2, application.SemanticBindings.Count);
        Assert.All(application.SemanticBindings,
            b => Assert.Equal(EveSemanticBindingState.UnverifiedSignature, b.BindingState));
        var explained = service.ExplainOrdinaryInitialEvaluation(bytes, null!);
        Assert.Equal(actual.State, explained.State); Assert.Null(explained.Explanation);
        Assert.Null(explained.GraphAdmission); Assert.Null(explained.Application!.Plan);
        ServiceAssertions.Bindings(application.SemanticBindings, explained.Application.SemanticBindings);
        Assert.Equal(application.StateDiagnostics.Select(d => (d.Code, d.InstanceId, d.InstanceIndex)),
            explained.Application.StateDiagnostics.Select(d => (d.Code, d.InstanceId, d.InstanceIndex)));
        // Binding failure has precedence and performs no state discovery or effect collection.
        var different = ApplicationFixture.Files(); different.Seal();
        var mismatch = EveOrdinaryEffectApplication.Compile(actual.InstanceAdmission.Plan!, different.Admit());
        Assert.Equal(EveOrdinaryEffectFailure.DataBinding, mismatch.Error!.Category);
        Assert.Null(mismatch.Plan); Assert.Empty(mismatch.StateDiagnostics);
        Assert.Empty(mismatch.Coverage); Assert.Empty(mismatch.SemanticBindings);
    }

    [Fact]
    public void UnsupportedAdapterKeepsItsOriginalCategoryAndPosition()
    {
        var files = ApplicationFixture.Files(modifiers: []); files.Seal();
        var service = new EveNativeStaticService(files.Admit());
        var request = ApplicationFixture.Request();
        request["skills"] = new JsonObject { ["3319"] = 1, ["3320"] = 1, ["3321"] = 1 };
        request["items"]![0]!.AsObject().Remove("chargeTypeId");
        var bytes = InstanceFixture.Bytes(request);
        var actual = service.EvaluateOrdinary(bytes, null!);
        var explained = service.ExplainOrdinaryInitialEvaluation(bytes, null!);
        Assert.Equal(EveNativeStaticState.ApplicationRejected, actual.State);
        Assert.Equal(actual.State, explained.State);
        var error = actual.Application!.Error!;
        Assert.Equal(EveOrdinaryEffectFailure.Capability, error.Category);
        Assert.Equal("IMPERATIVE_EFFECT_ADAPTER_MISSING", error.Code);
        Assert.Equal(0, error.CoverageIndex); Assert.Equal("instances[2]/effects[0]", error.Path);
        Assert.Same(error, actual.Application.Coverage[0].Error);
        Assert.Equal(error, explained.Application!.Error); Assert.Empty(actual.Application.StateDiagnostics);
        Assert.Null(actual.Application.Plan); Assert.Null(explained.Application.Plan);
        Assert.Null(actual.GraphAdmission); Assert.Null(explained.GraphAdmission);
        Assert.Null(actual.Evaluation); Assert.Null(explained.Explanation);
    }

    [Theory]
    [InlineData("null", EveNativeGraphFailure.Queries, "queries")]
    [InlineData("empty", EveNativeGraphFailure.Budget, "queries")]
    [InlineData("duplicate", EveNativeGraphFailure.Queries, "queries[1]")]
    [InlineData("budget", EveNativeGraphFailure.Budget, "queries")]
    public void GraphRejectionRetainsSuccessfulApplication(string problem, EveNativeGraphFailure failure, string path)
    {
        var files = Numeric.NumericFixture.Complete(ApplicationFixture.Files()); files.Seal();
        var service = new EveNativeStaticService(files.Admit());
        StaticAttributeQuery[]? roots = problem switch
        {
            "null" => null, "empty" => [], "duplicate" => [new("ship", 37), new("ship", 37, true)],
            _ => Enumerable.Range(1, 257).Select(i => new StaticAttributeQuery("ship", i)).ToArray(),
        };
        var request = ApplicationFixture.Request();
        request["skills"] = new JsonObject { ["3319"] = 1, ["3320"] = 1, ["3321"] = 1 };
        request["items"]![0]!.AsObject().Remove("chargeTypeId");
        var bytes = InstanceFixture.Bytes(request);
        var actual = service.EvaluateOrdinary(bytes, roots!);
        var explained = service.ExplainOrdinaryInitialEvaluation(bytes, roots!);
        Assert.Equal(EveNativeStaticState.GraphRejected, actual.State); Assert.Equal(actual.State, explained.State);
        Assert.True(actual.Application!.Succeeded); Assert.True(explained.Application!.Succeeded);
        Assert.Same(actual.InstanceAdmission.Plan, actual.Application.Plan!.InstancePlan);
        Assert.Same(explained.InstanceAdmission.Plan, explained.Application.Plan!.InstancePlan);
        Assert.Equal(failure, actual.GraphAdmission!.Error!.Category);
        Assert.Equal(path, actual.GraphAdmission.Error.Path);
        Assert.Equal(actual.GraphAdmission.Error, explained.GraphAdmission!.Error);
        Assert.Null(actual.GraphAdmission.Query); Assert.Null(explained.GraphAdmission.Query);
        Assert.Null(actual.Evaluation); Assert.Null(explained.Explanation);
    }

    [Fact]
    public void FullGraphFaultCannotBeHiddenByUnknownRoot()
    {
        var files = ApplicationFixture.Files(modifiers:
            [EffectFixture.Modifier(function: "LocationModifier", operation: 2, from: 114)]);
        Numeric.NumericFixture.Complete(files);
        var request = ApplicationFixture.Request();
        request["skills"] = new JsonObject { ["3319"] = 1, ["3320"] = 1, ["3321"] = 1 };
        request["items"] = new JsonArray(new[] { "a", "a.9000.0.module.b", "b.9000.0.module.c", "c" }
            .Select((id, index) => (JsonNode?)new JsonObject
                { ["id"] = id, ["typeId"] = 20, ["slotIndex"] = index }).ToArray());
        using var fixture = new EffectFixture(files, request);
        var service = new EveNativeStaticService(fixture.Data);
        var actual = service.EvaluateOrdinary(InstanceFixture.Bytes(request), [new("unknown", 99999)]);
        var explained = service.ExplainOrdinaryInitialEvaluation(InstanceFixture.Bytes(request),
            [new("unknown", 99999)]);
        Assert.True(actual.Application!.Succeeded); Assert.Equal(EveNativeStaticState.GraphRejected, actual.State);
        Assert.Equal(EveNativeGraphFailure.Graph, actual.GraphAdmission!.Error!.Category);
        Assert.NotEqual(NEngine.Dogma.GraphError.None, actual.GraphAdmission.Error.GraphError);
        Assert.Equal(actual.State, explained.State);
        Assert.Equal(actual.GraphAdmission.Error, explained.GraphAdmission!.Error);
        Assert.Null(actual.Evaluation); Assert.Null(explained.Explanation);
    }

    [Fact]
    public void RequestedStateWithMissingDogmaIsDataMissingRatherThanNoEffects()
    {
        var files = ApplicationFixture.Files();
        InstanceFixture.Rows(files, "typeDogma", ApplicationFixture.Rows(files, "typeDogma")
            .Where(r => r["_key"]!.GetValue<int>() != 20).ToArray());
        files.Seal();
        var service = new EveNativeStaticService(files.Admit());
        var request = ApplicationFixture.Request(active: true, hot: true);
        request["items"]![0]!.AsObject().Remove("chargeTypeId");
        var bytes = InstanceFixture.Bytes(request);
        var actual = service.EvaluateOrdinary(bytes, [new("ship", 37)]);
        var explained = service.ExplainOrdinaryInitialEvaluation(bytes, [new("ship", 37)]);
        Assert.Equal(EveNativeStaticState.ApplicationRejected, actual.State);
        Assert.Equal(actual.State, explained.State);
        var diagnostic = Assert.Single(actual.Application!.StateDiagnostics);
        Assert.Equal(EveOrdinaryStateDiagnosticKind.DataMissing, diagnostic.Kind);
        Assert.Equal("SDE_RECORD_MISSING", diagnostic.Code); Assert.Equal("typeDogma:20", diagnostic.Message);
        Assert.Equal("a", diagnostic.InstanceId); Assert.Null(diagnostic.Details); Assert.Null(diagnostic.DogmaSource);
        Assert.Equal(diagnostic.Code, actual.Application.Error!.Code);
        Assert.Equal(EveOrdinaryEffectFailure.State, actual.Application.Error.Category);
        Assert.Null(actual.Application.Plan); Assert.Null(explained.Application!.Plan);
        Assert.Null(actual.GraphAdmission); Assert.Null(explained.GraphAdmission);
        Assert.Null(actual.Evaluation); Assert.Null(explained.Explanation);
        StateAssertions.Origins(actual.InstanceAdmission.Plan!, actual.Application.StateDiagnostics);
    }

    [Fact]
    public void ExplicitEntryKeepsItsEnumValuesAndDoesNotRunOrdinaryApplication()
    {
        Assert.Equal(0, (int)EveNativeStaticState.InstanceRejected);
        Assert.Equal(1, (int)EveNativeStaticState.GraphRejected); Assert.Equal(2, (int)EveNativeStaticState.Evaluated);
        Assert.Equal(3, (int)EveNativeStaticState.ApplicationRejected);
        Assert.Equal(0, (int)EveOrdinaryEffectFailure.DataBinding);
        Assert.Equal(1, (int)EveOrdinaryEffectFailure.Capability);
        Assert.Equal(2, (int)EveOrdinaryEffectFailure.Declaration);
        Assert.Equal(3, (int)EveOrdinaryEffectFailure.State);
        var files = ApplicationFixture.Files(modifiers: []); files.Seal();
        var service = new EveNativeStaticService(files.Admit());
        var bytes = InstanceFixture.Bytes(ApplicationFixture.Request(active: true));
        var explicitResult = service.Evaluate(bytes, [], [new("ship", 37)]);
        var explained = EveNativeStaticExplanation.ExplainInitialEvaluation(service, bytes, [], [new("ship", 37)]);
        Assert.Equal(EveNativeStaticState.Evaluated, explicitResult.State);
        Assert.Equal(explicitResult.State, explained.State);
        Assert.Null(explicitResult.Application); Assert.Null(explained.Application);
        var ordinaryRequest = ApplicationFixture.Request(active: true);
        ordinaryRequest["items"]![0]!.AsObject().Remove("chargeTypeId");
        Assert.Equal(EveNativeStaticState.ApplicationRejected,
            service.EvaluateOrdinary(InstanceFixture.Bytes(ordinaryRequest), [new("ship", 37)]).State);
    }
}
