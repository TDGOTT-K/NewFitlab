using System.Reflection;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Host.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.InstallationValidation;
using NEngine.Integration.Tests.NativeFitting.StateValidation;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Installation;

public sealed class InstallationBoundaryTests
{
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void MissingDogmaStaysTypedAndPreservesLaterSlots(bool offline)
    {
        var request = InstallationFixture.Request(); request["items"]![0]!["online"] = !offline;
        foreach (var item in request["items"]!.AsArray())
            if (item!["typeId"]!.GetValue<int>() == 484) item.AsObject().Remove("chargeTypeId");
        InstallationFixture.Rig(request, 31680, false);
        using var fixture = new EffectFixture(InstallationFixture.ChangeDogma(484, null), request);
        var service = new EveNativeStaticService(fixture.Data);
        var bytes = InstanceFixture.Bytes(request);
        var explained = service.ExplainOrdinaryInitialEvaluation(bytes, null!);
        var actual = service.EvaluateOrdinary(bytes, null!);
        Assert.Equal(EveNativeStaticState.ApplicationRejected, explained.State);
        Assert.Equal(explained.State, actual.State);
        Assert.Null(explained.GraphAdmission); Assert.Null(explained.Explanation);
        Assert.Null(actual.GraphAdmission); Assert.Null(actual.Evaluation);
        foreach (var app in new[] { explained.Application!, actual.Application! })
        {
            Assert.Null(app.Plan); Assert.Empty(app.StateDiagnostics);
            Assert.Equal(EveOrdinaryEffectFailure.Installation, app.Error!.Category);
            Assert.Equal("SDE_RECORD_MISSING", app.Error.Code); Assert.Null(app.Error.CoverageIndex);
            var check = app.InstallationValidation!;
            Assert.Equal(4, check.Diagnostics.Count); Assert.Equal(2, check.Slots.Count);
            Assert.Equal($"instances[{check.Diagnostics[0].Origin.InstanceIndex}]/installation", app.Error.Path);
            Assert.All(check.Diagnostics.Take(3), d =>
            {
                Assert.Equal(EveInstallationDiagnosticKind.DataMissing, d.Kind);
                Assert.Equal("SDE_RECORD_MISSING", d.Code); Assert.Equal("typeDogma:484", d.Message);
                Assert.Null(d.Details); Assert.Null(d.Origin.TypeDogma);
            });
            Assert.Equal("RIG_OFFLINE", check.Diagnostics[3].Code);
            InstallationHostAssertions.Origins(check); OrdinaryAssertions.Coverage(check.Instances, app);
            OrdinaryAssertions.Pending(check.Instances);
        }
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void StateThenInstallationPrecedesEffectsWithoutDroppingAnyDiagnostic(bool invalidState)
    {
        var files = ApplicationFixture.Files(modifiers:
            [EffectFixture.Modifier(function: "LocationRequiredSkillModifier", skill: 3319)]);
        var request = ApplicationFixture.Request(active: invalidState, hot: invalidState);
        request["skills"] = new JsonObject { ["3319"] = 1, ["3320"] = 1, ["3321"] = 1 };
        request["items"]![0]!.AsObject().Remove("chargeTypeId");
        var second = request["items"]![0]!.DeepClone(); second["id"] = "b";
        request["items"]!.AsArray().Add(second);
        using var fixture = new EffectFixture(files, request);
        var expected = new EveFitting(fixture.Store, useAnalysisCache: false)
            .Analyze(Wire.Parse<EveFitRequest>(request.ToJsonString()));
        var service = new EveNativeStaticService(fixture.Data);
        var bytes = InstanceFixture.Bytes(request);
        var explanation = service.ExplainOrdinaryInitialEvaluation(bytes, null!);
        var evaluation = service.EvaluateOrdinary(bytes, null!);
        Assert.Equal(EveNativeStaticState.ApplicationRejected, explanation.State);
        Assert.Equal(explanation.State, evaluation.State);
        Assert.Null(explanation.GraphAdmission); Assert.Null(explanation.Explanation);
        Assert.Null(evaluation.GraphAdmission); Assert.Null(evaluation.Evaluation);
        foreach (var app in new[] { explanation.Application!, evaluation.Application! })
        {
            Assert.Null(app.Plan); Assert.Null(app.Error!.CoverageIndex);
            Assert.Equal(invalidState ? EveOrdinaryEffectFailure.State : EveOrdinaryEffectFailure.Installation,
                app.Error.Category);
            Assert.Equal(invalidState ? "instances[2]/state" : "instances[3]/installation", app.Error.Path);
            Assert.Equal(invalidState ? app.StateDiagnostics[0].Code : "SLOT_OCCUPIED", app.Error.Code);
            Assert.Equal(invalidState ? 4 : 0, app.StateDiagnostics.Count);
            StateAssertions.Issues(expected.Errors.Where(e => e.Code.StartsWith("MODULE_", StringComparison.Ordinal)),
                app.StateDiagnostics);
            var check = app.InstallationValidation!;
            StateAssertions.Origins(check.Instances, app.StateDiagnostics);
            InstallationHostAssertions.Issues(expected.Errors.Where(e => e.Code == "SLOT_OCCUPIED").ToArray(),
                check.Diagnostics);
            Assert.Single(check.Diagnostics); Assert.Equal(2, check.Slots.Count);
            InstallationHostAssertions.Origins(check); OrdinaryAssertions.Coverage(check.Instances, app);
            Assert.Equal(4, app.Coverage.Count);
            Assert.Equal(2, app.Coverage.Count(c => c.State == EveOrdinaryEffectState.Unsupported));
            Assert.All(app.Coverage.Where(c => c.Error is not null),
                c => Assert.Equal("DOGMA_PAYLOAD_SIGNATURE_UNVERIFIED", c.Error!.Code));
            Assert.Equal(2, app.SemanticBindings.Count);
            Assert.All(app.SemanticBindings,
                b => Assert.Equal(EveSemanticBindingState.UnverifiedSignature, b.BindingState));
        }
        var other = ApplicationFixture.Files(modifiers: []); other.Seal();
        var bindingFailure = EveOrdinaryEffectApplication.CompileWithInstallation(fixture.Plan, other.Admit());
        Assert.Equal(EveOrdinaryEffectFailure.DataBinding, bindingFailure.Error!.Category);
        Assert.Null(bindingFailure.Plan); Assert.Null(bindingFailure.InstallationValidation);
        Assert.Empty(bindingFailure.StateDiagnostics); Assert.Empty(bindingFailure.Coverage);
        Assert.Empty(bindingFailure.SemanticBindings);
    }

    [Fact]
    public void RealFourFiveAndSixArgumentConstructorsKeepOriginalObjects()
    {
        using var fixture = new EffectFixture(new StaticDataFixture(), InstallationFixture.Request());
        var check = EveOrdinaryInstallationValidation.Validate(fixture.Plan);
        var states = EveOrdinaryStateValidation.Validate(fixture.Plan);
        var coverage = new List<EveOrdinaryEffectCoverage>();
        var bindings = new List<EveDeclarativeSemanticBinding>();
        var four = Construct([null, null, coverage, bindings]);
        var five = Construct([null, null, coverage, bindings, states]);
        var six = Construct([null, null, coverage, bindings, states, check]);
        Assert.Empty(four.StateDiagnostics); Assert.Null(four.InstallationValidation);
        Assert.Same(states, five.StateDiagnostics); Assert.Null(five.InstallationValidation);
        Assert.Same(states, six.StateDiagnostics); Assert.Same(check, six.InstallationValidation);
        Assert.Same(check.Slots, six.InstallationValidation!.Slots);
        Assert.Same(check.Diagnostics, six.InstallationValidation.Diagnostics);
        Assert.Empty(four.SkillDiagnostics); Assert.Empty(five.SkillDiagnostics); Assert.Empty(six.SkillDiagnostics);
        Assert.Null(four.HullValidation); Assert.Null(five.HullValidation); Assert.Null(six.HullValidation);
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5, 6 }, Enum.GetValues<EveOrdinaryEffectFailure>().Select(e => (int)e));
        Assert.Equal(new[] { 4, 5, 6, 7, 8 }, typeof(EveOrdinaryEffectResult)
            .GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic)
            .Select(c => c.GetParameters().Length).Order());
    }

    [Fact]
    public void InterleavingRetainsOriginalRejectedAndSuccessfulResults()
    {
        using var fixture = new EffectFixture(new StaticDataFixture(), InstallationFixture.Request());
        var service = new EveNativeStaticService(fixture.Data);
        var request = InstallationFixture.Request(); request["items"]![1]!["slotIndex"] = 0;
        var bytes = InstanceFixture.Bytes(request);
        var first = service.ExplainOrdinaryInitialEvaluation(bytes, null!);
        var check = first.Application!.InstallationValidation!;
        var diagnostic = Assert.Single(check.Diagnostics);
        Array.Fill(bytes, (byte)0);
        var legal = service.EvaluateOrdinary(InstanceFixture.Bytes(InstallationFixture.Request()), [new("ship", 37)]);
        var repeated = service.EvaluateOrdinary(InstanceFixture.Bytes(request), null!);
        Assert.Equal(EveNativeStaticState.Evaluated, legal.State);
        Assert.Equal(EveNativeStaticState.ApplicationRejected, first.State); Assert.Equal(first.State, repeated.State);
        Assert.Same(diagnostic, Assert.Single(check.Diagnostics));
        Assert.NotSame(check, repeated.Application!.InstallationValidation);
        Assert.NotSame(check, legal.Application!.InstallationValidation);
        Assert.Same(first.InstanceAdmission.Plan, check.Instances);
        Assert.Null(first.Explanation); Assert.Null(first.GraphAdmission);
        Assert.Equal("gun2", diagnostic.InstanceId); Assert.Equal("/items/1/slotIndex", diagnostic.Details!.FieldPath);
        InstallationHostAssertions.Origins(check);
        Assert.True(legal.Application.InstallationValidation!.Succeeded);
    }

    private static EveOrdinaryEffectResult Construct(object?[] arguments)
        => (EveOrdinaryEffectResult)Activator.CreateInstance(typeof(EveOrdinaryEffectResult),
            BindingFlags.Instance | BindingFlags.NonPublic, null, arguments, null)!;
}
