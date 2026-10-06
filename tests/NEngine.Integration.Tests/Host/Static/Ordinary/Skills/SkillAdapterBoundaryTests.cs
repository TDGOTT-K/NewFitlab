using System.Text;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Host.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.Host.Static.Ordinary.Charge;
using NEngine.Integration.Tests.NativeFitting.ChargeValidation;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.SkillReference;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Skills;

public sealed class SkillAdapterBoundaryTests
{
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Supported_natural_specialization_has_no_targets_in_both_Host_modes(bool explain)
    {
        var data = new StaticDataFixture().Admit(); var service = new EveNativeStaticService(data);
        var host = ChargeHostAssertions.Run(service, Input(), explain, [new("ship", 37)]);
        var charge = ChargeHostAssertions.Owned(host, service);
        Assert.Equal(EveOrdinaryChargeStatus.LimitedComplete, charge.Status);
        Assert.Empty(charge.Plan.Diagnostics); Assert.Equal(EveNativeStaticState.Evaluated, host.State);
        var app = Assert.IsType<EveOrdinaryEffectResult>(host.Application);
        Assert.Null(app.Error); Assert.Empty(app.SkillDiagnostics);
        SkillHostTests.SpecializationNoTargets(charge.Plan, app);
        var expansion = Assert.Single(app.Plan!.Expansions,
            e => e.SourceId == "skill.25718" && e.EffectId == 1851);
        Assert.Equal(EveDeclarativeEffectState.ResolvedNoTargets, expansion.State); Assert.Empty(expansion.Edges);
        Assert.Same(charge.Plan, app.Plan.InstancePlan);
        Assert.Equal(charge.Plan.InputSha256, expansion.InputSha256); Assert.Equal(data.Binding, expansion.Binding);
        Assert.Equal(data.SubsetSha256, expansion.SubsetSha256);
        Assert.Equal(data.SourceManifestSha256, expansion.SourceManifestSha256);
        OrdinaryAssertions.Identity(host.Instances, app, host.Graph!.Query!);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Controlled_unknown_empty_effect_remains_an_adapter_refusal(bool explain)
    {
        const int unknown = 999998;
        var files = new StaticDataFixture(); var changes = new JsonArray();
        var path = StaticDataFixture.MainPath("dogmaEffects");
        files.Content[path] = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(files.Content[path])
            + EffectFixture.Effect(unknown, []).ToJsonString() + "\n");
        ChargeControls.Edit(files, changes, "typeDogma", 25718, row => row["dogmaEffects"]!.AsArray().Add(
            new JsonObject { ["effectID"] = unknown, ["isDefault"] = false }));
        Assert.NotEmpty(changes); files.Seal(); var data = files.Admit();
        var service = new EveNativeStaticService(data);
        var host = ChargeHostAssertions.Run(service, Input(), explain, [new("ship", 37)]);
        var charge = ChargeHostAssertions.Owned(host, service);
        Assert.Empty(charge.Plan.Diagnostics); Assert.Equal(EveOrdinaryChargeStatus.LimitedComplete, charge.Status);
        Assert.Equal(EveNativeStaticState.ApplicationRejected, host.State); SkillHostTests.Rejected(host);
        var app = host.Application!; Assert.Equal(EveOrdinaryEffectFailure.Capability, app.Error!.Category);
        Assert.Equal("IMPERATIVE_EFFECT_ADAPTER_MISSING", app.Error.Code);
        var row = Assert.Single(app.Coverage, r => r.SourceId == "skill.25718" && r.EffectId == unknown);
        Assert.Equal(EveOrdinaryEffectState.Unsupported, row.State); Assert.Null(row.TargetCount);
        Assert.Same(app.Error, row.Error); Assert.Equal(app.Coverage.ToList().IndexOf(row), app.Error.CoverageIndex);
        Assert.Same(data.Effects.Single(e => e.Record.Id == unknown).Record, row.EffectSource);
        SkillHostTests.SpecializationNoTargets(charge.Plan, app);
    }

    [Fact]
    public void Public_generic_empty_expansion_still_requires_an_adapter_for_supported_specialization()
    {
        var data = new StaticDataFixture().Admit(); var admitted = EveFitInstanceAdmission.Compile(Input(), data);
        Assert.Null(admitted.Error); var plan = Assert.IsType<EveFitInstancePlan>(admitted.Plan);
        Assert.Empty(plan.Diagnostics);
        var generic = EveDeclarativeEffectExpansion.Compile(plan, data, "skill.25718", 1851);
        Assert.Null(generic.Error); var expansion = Assert.IsType<EveDeclarativeEffectPlan>(generic.Expansion);
        Assert.Equal(EveDeclarativeEffectState.RequiresAdapter, expansion.State); Assert.Empty(expansion.Edges);
        Assert.Equal(plan.InputSha256, expansion.InputSha256); Assert.Equal(data.Binding, expansion.Binding);
        Assert.Equal(data.SubsetSha256, expansion.SubsetSha256);
        Assert.Equal(data.SourceManifestSha256, expansion.SourceManifestSha256);
        Assert.Same(data.Effects.Single(e => e.Record.Id == 1851).Record, expansion.EffectSource);
        var graph = EveNativeGraphAdmission.CompileExpanded(plan, data, [expansion], [new("ship", 37)]);
        Assert.Null(graph.Query); Assert.Equal(EveNativeGraphFailure.RequiresAdapter, graph.Error!.Category);
    }

    private static byte[] Input()
    {
        var request = SkillCases.Request("original"); request["skills"]!["25718"] = 0;
        return InstanceFixture.Bytes(request);
    }
}
