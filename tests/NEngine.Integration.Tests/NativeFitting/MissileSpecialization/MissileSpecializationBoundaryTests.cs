using System.Text;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.MissileSpecialization;

public sealed class MissileSpecializationBoundaryTests
{
    [Theory]
    [InlineData("selfrof", 0, "IMPERATIVE_EFFECT_ADAPTER_MISSING")]
    [InlineData("selfRof ", 0, "IMPERATIVE_EFFECT_ADAPTER_MISSING")]
    [InlineData("selfRof", 4, "IMPERATIVE_EFFECT_ADAPTER_MISSING")]
    [InlineData("selfRof", 3, "EFFECT_CATEGORY")]
    [InlineData("selfRof", 1, null)]
    [InlineData("selfRof", 2, null)]
    [InlineData("selfRof", 5, null)]
    public void Wrong_metadata_falls_through_original_category_state_or_missing_adapter(string name,
        int category, string? rejection)
    {
        var files = new StaticDataFixture();
        MissileSpecializationFixture.Mutate(files, "dogmaEffects", 1851, row =>
        { row["name"] = name; row["effectCategoryID"] = category; });
        var fixture = new MissileSpecializationFixture("metadata-" + category, files,
            MissileSpecializationFixture.Natural());
        var expected = MissileSpecializationReference.Run(fixture);
        var native = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        MissileSpecializationChecks.Coverage(fixture, expected.Analysis, native);
        var coverage = Assert.Single(native.Coverage, c => c.SourceId == "skill.20211" && c.EffectId == 1851);
        if (rejection is null)
        {
            Assert.Null(expected.Rejection); Assert.Null(native.Error); Assert.NotNull(native.Plan);
            Assert.Equal(EveOrdinaryEffectState.InactiveState, coverage.State);
            Assert.DoesNotContain(native.Plan.Expansions, e => e.EffectId == 1851);
            MissileSpecializationChecks.Complete(fixture, expected);
        }
        else
        {
            Assert.Equal("EVE_COMPILE_COVERAGE", expected.Rejection); Assert.Null(expected.Snapshot);
            Assert.Null(native.Plan); Assert.False(native.Succeeded);
            Assert.Equal(rejection, native.Error!.Code); Assert.Same(native.Error, coverage.Error);
            Assert.Equal(EveOrdinaryEffectFailure.Capability, native.Error.Category);
            Assert.Equal(native.Coverage.ToList().IndexOf(coverage), native.Error.CoverageIndex);
            Assert.Equal($"instances[{coverage.InstanceOrdinal}]/effects[{coverage.EffectOrdinal}]", native.Error.Path);
        }
        Assert.Null(coverage.TargetCount);
        MissileSpecializationReference.Write(fixture.DirectoryPath, "native-boundary.json", native);
    }

    [Theory]
    [InlineData(3324, "skill.3324")]
    [InlineData(2410, "module.launcher1")]
    public void Wrong_source_type_or_non_skill_source_cannot_select_specialization(int type, string source)
    {
        var files = new StaticDataFixture();
        MissileSpecializationFixture.Mutate(files, "typeDogma", type, row => row["dogmaEffects"]!.AsArray().Add(
            new JsonObject { ["effectID"] = 1851, ["isDefault"] = false }));
        var fixture = new MissileSpecializationFixture("wrong-source-" + type, files,
            MissileSpecializationFixture.Natural());
        var expected = MissileSpecializationReference.Run(fixture);
        Assert.Equal("EVE_COMPILE_COVERAGE", expected.Rejection); Assert.Null(expected.Snapshot);
        var native = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        MissileSpecializationChecks.Coverage(fixture, expected.Analysis, native);
        Assert.Null(native.Plan); Assert.Equal("IMPERATIVE_EFFECT_ADAPTER_MISSING", native.Error!.Code);
        var row = native.Coverage[native.Error.CoverageIndex!.Value];
        Assert.Equal(source, row.SourceId); Assert.Equal(1851, row.EffectId);
        Assert.Same(native.Error, row.Error);
        MissileSpecializationReference.Write(fixture.DirectoryPath, "native-boundary.json", native);
    }

    [Fact]
    public void Later_unsupported_adapter_retains_full_coverage_and_first_error_without_partial_plan()
    {
        var files = new StaticDataFixture();
        foreach (var effect in new[] { 1730, 999998 })
        {
            if (!MissileSpecializationFixture.Rows(files, "dogmaEffects")
                .Any(r => r["_key"]!.GetValue<int>() == effect))
            {
                var path = StaticDataFixture.MainPath("dogmaEffects");
                files.Content[path] = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(files.Content[path])
                    + EffectFixture.Effect(effect, []).ToJsonString() + "\n");
            }
            MissileSpecializationFixture.Mutate(files, "typeDogma", 20211, row =>
                row["dogmaEffects"]!.AsArray().Add(new JsonObject
                { ["effectID"] = effect, ["isDefault"] = false }));
        }
        var fixture = new MissileSpecializationFixture("later-rejection", files,
            MissileSpecializationFixture.Natural());
        var expected = MissileSpecializationReference.Run(fixture);
        Assert.Equal("EVE_COMPILE_COVERAGE", expected.Rejection);
        var native = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        MissileSpecializationChecks.Coverage(fixture, expected.Analysis, native);
        Assert.Null(native.Plan); Assert.Equal("IMPERATIVE_EFFECT_ADAPTER_MISSING", native.Error!.Code);
        var skillRows = native.Coverage.Where(c => c.SourceId == "skill.20211").ToArray();
        Assert.Equal(new[] { 1851, 1730, 999998 }, skillRows.Where(c => c.EffectId is 1851 or 1730 or 999998)
            .Select(c => c.EffectId));
        Assert.Equal(EveOrdinaryEffectState.AppliedStatic, skillRows.Single(c => c.EffectId == 1851).State);
        Assert.Equal(1, skillRows.Single(c => c.EffectId == 1851).TargetCount);
        Assert.Equal(1730, native.Coverage[native.Error.CoverageIndex!.Value].EffectId);
        Assert.NotNull(skillRows.Single(c => c.EffectId == 999998).Error);
        MissileSpecializationReference.Write(fixture.DirectoryPath, "native-boundary.json", native);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Pilot_skill_and_state_diagnostics_precede_missing_adapter_and_keep_actual_origins(bool stateFailure)
    {
        var files = new StaticDataFixture();
        MissileSpecializationFixture.Mutate(files, "dogmaEffects", 1851, row => row["name"] = "badSelfRof");
        var request = MissileSpecializationFixture.Natural(level: 0);
        if (stateFailure)
        {
            request["items"]![0]!["active"] = true;
            request["items"]![0]!["overheated"] = true;
            var overloads = MissileSpecializationFixture.Rows(files, "dogmaEffects")
                .Where(row => row["effectCategoryID"]!.GetValue<int>() == 5)
                .Select(row => row["_key"]!.GetValue<int>()).ToHashSet();
            MissileSpecializationFixture.Mutate(files, "typeDogma", 2410, row =>
            {
                var effects = row["dogmaEffects"]!.AsArray();
                for (var index = effects.Count - 1; index >= 0; index--)
                    if (overloads.Contains(effects[index]!["effectID"]!.GetValue<int>())) effects.RemoveAt(index);
            });
        }
        var fixture = new MissileSpecializationFixture("precedence-" + stateFailure, files, request);
        var expected = MissileSpecializationReference.Run(fixture);
        Assert.Equal("EVE_COMPILE_COVERAGE", expected.Rejection);
        var native = EveOrdinaryEffectApplication.CompileWithInstallation(fixture.Plan, fixture.Data);
        Assert.Null(native.Plan); Assert.NotEmpty(native.SkillDiagnostics);
        Assert.Equal(stateFailure ? EveOrdinaryEffectFailure.State : EveOrdinaryEffectFailure.Skill,
            native.Error!.Category);
        Assert.Equal(expected.Analysis.Errors[0].Code, native.Error.Code);
        if (stateFailure)
        {
            var state = Assert.Single(native.StateDiagnostics);
            Assert.Equal(expected.Analysis.Errors[0].Message, state.Message);
            Assert.Equal(expected.Analysis.Errors[0].InstanceId, state.InstanceId);
            Assert.Equal(EveOrdinaryStateDiagnosticKind.OverheatNotApplicable, state.Kind);
            Assert.Same(fixture.Plan.Instances.Single(i => i.Id == "module.launcher1"), state.Module);
            MissileSpecializationChecks.Sources(fixture, state.DogmaSource!);
        }
        var publicSkills = expected.Analysis.Errors.Where(e => e.Code == "SKILL_REQUIRED").ToArray();
        Assert.Equal(publicSkills.Length, native.SkillDiagnostics.Count);
        for (var i = 0; i < publicSkills.Length; i++)
        {
            var expectedIssue = publicSkills[i]; var actual = native.SkillDiagnostics[i];
            Assert.Equal(expectedIssue.Code, actual.Code); Assert.Equal(expectedIssue.Message, actual.Message);
            Assert.Equal(expectedIssue.InstanceId, actual.InstanceId);
            var details = expectedIssue.Details!;
            Assert.Equal(details.FieldPath, actual.Details.FieldPath);
            Assert.Equal(details.TypeId, actual.Details.TypeId);
            Assert.Equal(details.InstanceId, actual.Details.InstanceId);
            Assert.Equal(details.SkillTypeId, actual.Details.SkillTypeId);
            Assert.Equal(details.ResourceId, actual.Details.ResourceId);
            StaticDataFixture.Bits(details.Used, actual.Details.Used);
            StaticDataFixture.Bits(details.Limit, actual.Details.Limit);
            Assert.Equal(details.Dependencies, actual.Details.Dependencies);
            Assert.Same(fixture.Plan.Instances.Single(item => item.Id == actual.InstanceId), actual.Origin.Target);
            Assert.Same(fixture.Plan.Instances.Single(item => item.Id == "skill." + actual.Details.SkillTypeId),
                actual.Origin.Skill);
            Assert.Same(actual.Origin.Target.Attributes[actual.Origin.AttributeId], actual.Origin.RequiredSkill);
            MissileSpecializationChecks.Sources(fixture, actual.Origin.RequiredSkill.Source);
        }
        var capability = Assert.Single(native.Coverage, c => c.EffectId == 1851);
        Assert.Equal("IMPERATIVE_EFFECT_ADAPTER_MISSING", capability.Error!.Code);
        Assert.NotSame(native.Error, capability.Error);
        MissileSpecializationReference.Write(fixture.DirectoryPath, "native-boundary.json", native);
    }
}
