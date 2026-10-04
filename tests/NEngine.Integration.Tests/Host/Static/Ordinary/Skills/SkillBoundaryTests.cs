using System.Reflection;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Host.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.Host.Static.Ordinary.Charge;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.SkillHostReference;
using NEngine.Integration.Tests.NativeFitting.SkillReference;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Skills;

public sealed class SkillBoundaryTests
{
    [Fact]
    public void Data_binding_stops_before_any_projection_and_original_compile_still_expands_zero_skills()
    {
        var input = new InstanceFixture();
        foreach (var id in SkillCases.All)
        {
            var plan = input.Plan(InstanceFixture.Bytes(SkillCases.Request(id)));
            var application = EveOrdinaryEffectApplication.Compile(plan, input.Data);
            Assert.True(application.Succeeded); Assert.Empty(application.SkillDiagnostics);
            Assert.Null(application.InstallationValidation); Assert.Null(application.Error);
            Assert.Same(plan, application.Plan!.InstancePlan); OrdinaryAssertions.Coverage(plan, application);
        }
        var omitted = input.Plan(InstanceFixture.Bytes(SkillCases.Request("omitted")));
        var other = SkillHostCases.Files(new("skill-declaration"), []);
        var mismatch = EveOrdinaryEffectApplication.CompileWithInstallation(omitted, other.Admit());
        Assert.Equal(EveOrdinaryEffectFailure.DataBinding, mismatch.Error!.Category);
        Assert.Null(mismatch.Plan); Assert.Empty(mismatch.SkillDiagnostics); Assert.Empty(mismatch.StateDiagnostics);
        Assert.Null(mismatch.InstallationValidation); Assert.Empty(mismatch.Coverage);
        Assert.Empty(mismatch.SemanticBindings);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void State_skill_installation_and_semantic_failures_are_all_retained(bool invalidState)
    {
        var files = ApplicationFixture.Files(modifiers:
            [EffectFixture.Modifier(function: "LocationRequiredSkillModifier", skill: 3319)]);
        var request = ApplicationFixture.Request(active: invalidState, hot: invalidState);
        request["items"]![0]!.AsObject().Remove("chargeTypeId");
        var second = request["items"]![0]!.DeepClone(); second["id"] = "b";
        request["items"]!.AsArray().Add(second);
        using var fixture = new EffectFixture(files, request);
        var expected = new EveFitting(fixture.Store, useAnalysisCache: false)
            .Analyze(Wire.Parse<EveFitRequest>(request.ToJsonString()));
        var errors = SkillReferenceTests.Node(expected.Errors);
        var service = new EveNativeStaticService(fixture.Data);
        foreach (var explain in new[] { true, false })
        {
            var host = ChargeHostAssertions.Run(service, InstanceFixture.Bytes(request), explain, null!);
            Assert.Equal(EveNativeStaticState.ApplicationRejected, host.State); SkillHostTests.Rejected(host);
            var app = host.Application!;
            SkillHostAssertions.Projection(host.Instances.Plan!, app, errors);
            Assert.Equal(6, app.SkillDiagnostics.Count);
            Assert.Equal(invalidState ? EveOrdinaryEffectFailure.State : EveOrdinaryEffectFailure.Skill,
                app.Error!.Category);
            Assert.Equal(invalidState ? 4 : 0, app.StateDiagnostics.Count);
            Assert.Null(app.Error.CoverageIndex);
            Assert.Single(app.InstallationValidation!.Diagnostics);
            Assert.Equal(2, app.InstallationValidation.Slots.Count);
            Assert.Equal("SLOT_OCCUPIED", app.InstallationValidation.Diagnostics[0].Code);
            Assert.Equal(4, app.Coverage.Count); Assert.Equal(2, app.Coverage.Count(c => c.Error is not null));
            Assert.All(app.Coverage.Where(c => c.Error is not null),
                c => Assert.Equal("DOGMA_PAYLOAD_SIGNATURE_UNVERIFIED", c.Error!.Code));
            Assert.Equal(2, app.SemanticBindings.Count);
            Assert.All(app.SemanticBindings,
                b => Assert.Equal(EveSemanticBindingState.UnverifiedSignature, b.BindingState));
        }
    }

    [Fact]
    public void Every_required_pair_preserves_actual_values_definitions_and_sources()
    {
        var files = InstanceFixture.Control(6); var request = InstanceFixture.BasicRequest();
        request["skills"] = new JsonObject();
        InstanceFixture.Rows(files, "typeDogma", InstanceFixture.Dogma(1373,
            (192, 2), (1267, 10), (1277, 0.5), (458, 20000)), InstanceFixture.Dogma(10),
            InstanceFixture.Dogma(20, (182, 2000), (277, 1), (183, 2001), (278, 2),
                (184, 2002), (279, 3), (1285, 2003), (1286, 4), (1289, 2004), (1287, 5),
                (1290, 2005), (1288, 1)), InstanceFixture.Dogma(30));
        files.Seal(); var data = files.Admit();
        var plan = EveFitInstanceAdmission.Compile(InstanceFixture.Bytes(request), data).Plan!;
        var app = EveOrdinaryEffectApplication.CompileWithInstallation(plan, data);
        SkillHostTests.SkillError(plan, app); SkillHostAssertions.Projection(plan, app, null);
        Assert.Equal(new[] { 182, 183, 184, 1285, 1289, 1290 }, app.SkillDiagnostics.Select(d => d.Origin.AttributeId));
        Assert.Equal(new[] { 277, 278, 279, 1286, 1287, 1288 },
            app.SkillDiagnostics.Select(d => d.Origin.LevelAttributeId));
        SkillSourceAssertions.Verify(plan, files, request); SkillHostSources.Verify(plan, files);
    }

    [Fact]
    public void Seven_argument_constructor_keeps_original_list_and_real_signatures_without_optional_parameters()
    {
        var input = new InstanceFixture(); var plan = input.Plan(InstanceFixture.Bytes(SkillCases.Request("omitted")));
        var app = EveOrdinaryEffectApplication.CompileWithInstallation(plan, input.Data);
        var made = (EveOrdinaryEffectResult)Activator.CreateInstance(typeof(EveOrdinaryEffectResult),
            BindingFlags.Instance | BindingFlags.NonPublic, null,
            new object?[] { null, app.Error, new List<EveOrdinaryEffectCoverage>(),
                new List<EveDeclarativeSemanticBinding>(), app.StateDiagnostics, app.InstallationValidation,
                app.SkillDiagnostics }, null)!;
        Assert.Same(app.Error, made.Error); Assert.Same(app.StateDiagnostics, made.StateDiagnostics);
        Assert.Same(app.InstallationValidation, made.InstallationValidation);
        Assert.Same(app.SkillDiagnostics, made.SkillDiagnostics);
        Assert.All(typeof(EveOrdinaryEffectResult).GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic),
            c => Assert.All(c.GetParameters(), p => Assert.False(p.IsOptional)));
        Assert.Empty(typeof(EveOrdinaryEffectResult).GetConstructors());
        SkillHostAssertions.Closed(made.SkillDiagnostics);
    }

    [Fact]
    public void Interleaved_inputs_and_collection_mutation_preserve_old_results_and_direct_explanation()
    {
        var input = new InstanceFixture(); var service = new EveNativeStaticService(input.Data);
        var request = SkillCases.Request("zero-low"); var bytes = InstanceFixture.Bytes(request);
        var first = service.ExplainOrdinaryInitialEvaluation(bytes, null!);
        var app = first.Application!; var skills = app.SkillDiagnostics;
        var original = skills.ToArray(); var projected = SkillHostAssertions.Issues(skills);
        Array.Fill(bytes, (byte)0); request["skills"]!["3300"] = 5;
        var legal = service.ExplainOrdinaryInitialEvaluation(InstanceFixture.Bytes(SkillCases.Request("original")),
            [new("ship", 37)]);
        var repeat = service.EvaluateOrdinary(InstanceFixture.Bytes(SkillCases.Request("zero-low")), null!);
        Assert.Equal(EveNativeStaticState.Evaluated, legal.State); Assert.Empty(legal.Application!.SkillDiagnostics);
        OrdinaryAssertions.Identity(legal.InstanceAdmission, legal.Application, legal.GraphAdmission!.Query!);
        OrdinaryAssertions.Explanation(legal.Explanation!);
        Assert.Equal(EveNativeStaticState.ApplicationRejected, first.State); Assert.Equal(first.State, repeat.State);
        Assert.Null(first.GraphAdmission); Assert.Null(first.Explanation);
        Assert.Same(skills, app.SkillDiagnostics); Assert.NotSame(skills, repeat.Application!.SkillDiagnostics);
        for (var i = 0; i < original.Length; i++) Assert.Same(original[i], skills[i]);
        SkillJson.Equal(projected, SkillHostAssertions.Issues(skills));
        SkillJson.Equal(projected, SkillHostAssertions.Issues(repeat.Application.SkillDiagnostics));
        SkillHostAssertions.Projection(first.InstanceAdmission.Plan!, app, null);
    }
}
