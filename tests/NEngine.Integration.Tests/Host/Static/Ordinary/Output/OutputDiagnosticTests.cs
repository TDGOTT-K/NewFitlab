using NEngine.Admission.NativeFitting;
using NEngine.Host.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.Host.Static.Ordinary.Skills;
using NEngine.Integration.Tests.NativeFitting.HullHostReference;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.SkillHostReference;
using NEngine.Integration.Tests.NativeFitting.SkillReference;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Output;

public sealed class OutputDiagnosticTests
{
    public static IEnumerable<object[]> Skills => SkillHostCases.All.Select(c => new object[] { c.Id });
    public static IEnumerable<object[]> Hulls => HullCases.All.Select(c => new object[] { c.Id });

    [Theory]
    [MemberData(nameof(Skills))]
    public void All_skill_state_installation_declaration_adapter_and_charge_diagnostics_are_retained(string id)
    {
        var c = SkillHostCases.All.Single(c => c.Id == id); var files = SkillHostCases.Files(c, []);
        var request = SkillHostCases.Request(c);
        var run = OutputPipeline.Run(files.Admit(), InstanceFixture.Bytes(request));
        OutputModelAssertions.Check(run);
        if (c.Independent) Assert.Equal(EveNativeStaticState.InstanceRejected, run.Value.State);
        else if (id is "skill-bad-pair" or "skill-unsupported-pair")
        {
            Assert.Equal(EveNativeStaticState.ChargeRejected, run.Value.State); Assert.Null(run.Value.Application);
            var pair = run.Value.ChargeValidation!.Failure!.Pair;
            Assert.Same(run.Value.InstanceAdmission.Plan!.Instances[pair.ModuleInstanceIndex], pair.Module);
            Assert.Same(run.Value.InstanceAdmission.Plan.Instances[pair.ChargeInstanceIndex], pair.Charge);
        }
        else
        {
            Assert.Equal(EveNativeStaticState.ApplicationRejected, run.Value.State);
            var app = run.Value.Application!; Assert.NotEmpty(app.SkillDiagnostics); Assert.Null(app.Plan);
            Assert.Null(run.Value.GraphAdmission); Assert.NotEmpty(app.Coverage);
            Assert.Same(run.Value.InstanceAdmission.Plan!.Diagnostics[0], app.SkillDiagnostics[0].Diagnostic);
            if (id.StartsWith("skill-state-", StringComparison.Ordinal)) Assert.Equal(2, app.StateDiagnostics.Count);
            if (id is "skill-occupied" or "skill-offline-rig")
                Assert.NotEmpty(app.InstallationValidation!.Diagnostics);
            if (id == "skill-declaration")
                Assert.Contains(app.Coverage, r => r.Error is not null);
            if (id == "skill-adapter")
            {
                SkillHostTests.SpecializationNoTargets(run.Value.InstanceAdmission.Plan!, app);
                Assert.All(app.Coverage, r => Assert.Null(r.Error));
                Assert.Equal("SKILL_REQUIRED", app.Error!.Code);
                Assert.Equal(EveOrdinaryEffectFailure.Skill, app.Error.Category);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Hulls))]
    public void All_hull_rules_source_faults_partial_modules_and_nulls_are_retained(string id)
    {
        var c = HullCases.All.Single(c => c.Id == id); var files = HullCases.Files(c, []); files.Seal();
        var run = OutputPipeline.Run(files.Admit(), InstanceFixture.Bytes(HullCases.Request(c)));
        OutputModelAssertions.Check(run);
        var app = run.Value.Application!; var hull = app.HullValidation!;
        Assert.NotNull(hull); Assert.NotEmpty(hull.CheckedModules);
        if (hull.Status == EveOrdinaryHullStatus.SourceFault)
        {
            Assert.Null(app.InstallationValidation); Assert.Empty(app.StateDiagnostics);
            Assert.Empty(app.Coverage); Assert.Empty(app.SkillDiagnostics);
            Assert.NotNull(hull.SourceFault); Assert.Equal(EveNativeStaticState.ApplicationRejected, run.Value.State);
        }
        else if (hull.Status == EveOrdinaryHullStatus.Rejected)
        {
            Assert.NotEmpty(hull.Diagnostics); Assert.NotEmpty(app.Coverage);
            Assert.NotNull(app.InstallationValidation);
            Assert.Equal(EveNativeStaticState.ApplicationRejected, run.Value.State);
        }
        else Assert.True(app.Succeeded);
    }

    [Theory]
    [InlineData("hull-state")] [InlineData("hull-skill")] [InlineData("hull-installation")]
    [InlineData("source-diagnostics")]
    public void Main_error_does_not_reorder_or_drop_other_actual_diagnostic_layers(string id)
    {
        var c = HullHostCases.All.Single(c => c.Id == id); var files = HullHostCases.Files(c, []);
        var run = OutputPipeline.Run(files.Admit(), InstanceFixture.Bytes(HullHostCases.Request(c)));
        Assert.Equal(EveNativeStaticState.ApplicationRejected, run.Value.State); OutputModelAssertions.Check(run);
        var app = run.Value.Application!;
        if (id == "source-diagnostics")
        {
            Assert.NotEmpty(run.Value.InstanceAdmission.Plan!.Diagnostics);
            Assert.NotNull(app.HullValidation!.SourceFault);
            Assert.Empty(app.SkillDiagnostics); Assert.Empty(app.Coverage); Assert.Null(app.InstallationValidation);
        }
        else
        {
            Assert.Equal(EveOrdinaryEffectFailure.Hull, app.Error!.Category);
            Assert.NotEmpty(app.HullValidation!.Diagnostics);
            if (id == "hull-state") Assert.Equal(2, app.StateDiagnostics.Count);
            if (id == "hull-skill") Assert.NotEmpty(app.SkillDiagnostics);
            if (id == "hull-installation") Assert.Equal(2, app.InstallationValidation!.Diagnostics.Count);
        }
    }
}
