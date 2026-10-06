using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.CombatDroneSkillNoTargets;

public sealed class CombatDroneNoTargetBoundaryTests
{
    [Theory]
    [InlineData(1, null)] [InlineData(2, null)] [InlineData(5, null)]
    [InlineData(3, "EFFECT_CATEGORY")] [InlineData(4, null)]
    public void Original_state_then_category_gate_precedes_empty_adapter(int category, string? code)
        => new CombatDroneNoTargetFixture().Check(f =>
        {
            f.Edit("dogmaEffects", 1730, r => r["effectCategoryID"] = category);
            f.Admit(); var reference = f.Observe();
            var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
            CombatDroneNoTargetComparisons.Coverage(reference.Analysis, actual);
            var row = Assert.Single(actual.Coverage, c => c.EffectId == 1730);
            if (code is not null)
            {
                Assert.Null(actual.Plan); Assert.Equal(code, actual.Error!.Code);
                Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
                Assert.Equal(code, row.Error!.Code); Assert.Equal(EveOrdinaryEffectState.Unsupported, row.State);
                Assert.Equal(actual.Coverage.ToList().IndexOf(row), actual.Error.CoverageIndex);
            }
            else
            {
                Assert.Null(reference.Failure); Assert.Null(actual.Error); Assert.NotNull(actual.Plan);
                if (category == 4) CombatDroneNoTargetComparisons.Empty(actual.Plan!);
                else
                {
                    Assert.Equal(EveOrdinaryEffectState.InactiveState, row.State); Assert.Null(row.TargetCount);
                    Assert.DoesNotContain(actual.Plan!.Expansions, e => e.EffectId == 1730);
                }
            }
        });

    [Fact]
    public void Frozen_branch_does_not_add_an_exact_name_guard()
        => new CombatDroneNoTargetFixture().Check(f =>
        {
            f.Edit("dogmaEffects", 1730, r => r["name"] = "controlled-1730-name");
            var (_, plan, _) = CombatDroneNoTargetComparisons.Compare(f);
            CombatDroneNoTargetComparisons.Empty(plan);
        });

    [Fact]
    public void Missing_prerequisite_keeps_complete_ordered_error_and_no_plan()
        => new CombatDroneNoTargetFixture().Check(f =>
        {
            f.Request["skills"]!.AsObject().Remove("3436"); f.Admit(); var reference = f.Observe();
            var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
            Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
            Assert.Null(actual.Plan); Assert.Equal("SKILL_REQUIRED", actual.Error!.Code);
            CombatDroneNoTargetComparisons.Coverage(reference.Analysis, actual);
            var diagnostic = Assert.Single(actual.SkillDiagnostics);
            Assert.Equal(3436, diagnostic.Details.SkillTypeId);
            Assert.Same(f.Plan.Instances.Single(i => i.Id == "skill.3436"), diagnostic.Origin.Skill);
            Assert.NotEmpty(diagnostic.Origin.RequiredSkill.Source.Sources);
            Assert.Equal(EveOrdinaryEffectState.ResolvedNoTargets,
                Assert.Single(actual.Coverage, c => c.EffectId == 1730).State);
        });

    [Fact]
    public void Skill_error_keeps_priority_over_later_effect_category_failure()
        => new CombatDroneNoTargetFixture().Check(f =>
        {
            f.Request["skills"]!.AsObject().Remove("3436");
            f.Edit("dogmaEffects", 1730, r => r["effectCategoryID"] = 3);
            f.Admit(); var reference = f.Observe();
            var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
            Assert.Null(actual.Plan); Assert.Equal("SKILL_REQUIRED", actual.Error!.Code);
            Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
            CombatDroneNoTargetComparisons.Coverage(reference.Analysis, actual);
            Assert.Equal("EFFECT_CATEGORY", Assert.Single(actual.Coverage, c => c.EffectId == 1730).Error!.Code);
        });

    [Fact]
    public void Invalid_nonempty_declaration_is_not_trusted_as_empty_success()
        => new CombatDroneNoTargetFixture().Check(f =>
        {
            f.Edit("dogmaEffects", 1730, r => r["modifierInfo"] = new JsonArray(
                EffectFixture.Modifier(function: "UnsupportedDroneFunction", from: 292, target: 64)));
            f.Admit(); var reference = f.Observe();
            var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
            Assert.Null(actual.Plan); Assert.Equal("DOGMA_FUNCTION", actual.Error!.Code);
            Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
            CombatDroneNoTargetComparisons.Coverage(reference.Analysis, actual);
            Assert.Equal(EveOrdinaryEffectFailure.Declaration, actual.Error.Category);
        });

    [Fact]
    public void Other_natural_1730_skill_stays_outside_this_native_capability()
        => new CombatDroneNoTargetFixture().Check(f =>
        {
            f.Request["skills"]!.AsObject().Remove("24241");
            f.Request["skills"]!["33699"] = 1; f.Request["skills"]!["3436"] = 3;
            f.Admit(); var reference = f.Observe();
            Assert.Null(reference.Failure); Assert.Empty(reference.Analysis.Errors);
            var frozen = Assert.Single(reference.Analysis.Coverage, c => c.EffectId == 1730);
            Assert.Equal("resolved_no_targets", frozen.Status); Assert.Equal(0, frozen.MatchedTargets);
            var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
            Assert.Null(actual.Plan); Assert.Equal("IMPERATIVE_EFFECT_ADAPTER_MISSING", actual.Error!.Code);
            var row = Assert.Single(actual.Coverage, c => c.EffectId == 1730);
            Assert.Equal("skill.33699", row.SourceId); Assert.Equal(EveOrdinaryEffectState.Unsupported, row.State);
            Assert.Equal(actual.Coverage.ToList().IndexOf(row), actual.Error.CoverageIndex);
            // Native scope is deliberately narrower than the frozen engine; do not manufacture positive targets.
            Assert.Equal(reference.Analysis.Coverage.Select(c => (c.SourceId, c.EffectId, c.Name)),
                actual.Coverage.Select(c => (c.SourceId, c.EffectId, c.Name)));
        });

    [Fact]
    public void Generic_empty_requires_adapter_and_cannot_replace_trusted_expansion()
        => new CombatDroneNoTargetFixture().Check(f =>
        {
            f.Admit(); var generic = EveDeclarativeEffectExpansion.Compile(f.Plan, f.Data, "skill.24241", 1730);
            Assert.Null(generic.Error);
            Assert.Equal(EveDeclarativeEffectState.RequiresAdapter, generic.Expansion!.State);
            Assert.Empty(generic.Expansion.Edges);
            var rejected = EveNativeGraphAdmission.CompileExpanded(f.Plan, f.Data, [generic.Expansion],
                [new("skill.24241", 292, true)]);
            Assert.Null(rejected.Query); Assert.Equal(EveNativeGraphFailure.RequiresAdapter, rejected.Error!.Category);
            var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
            Assert.Null(actual.Error); CombatDroneNoTargetComparisons.Empty(actual.Plan!);
        });

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Trusted_expansion_rejects_other_instanceplan_even_for_equal_input(bool change)
        => new CombatDroneNoTargetFixture().Check(f =>
        {
            f.Admit(); var application = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data);
            f.Actual = application; Assert.Null(application.Error);
            var input = f.Request.DeepClone(); if (change) input["skills"]!["24241"] = 5;
            var second = EveFitInstanceAdmission.Compile(InstanceFixture.Bytes(input), f.Data);
            Assert.Null(second.Error); Assert.NotSame(f.Plan, second.Plan);
            var rejected = EveNativeGraphAdmission.CompileExpanded(second.Plan!, f.Data,
                [CombatDroneNoTargetComparisons.Empty(application.Plan!)], []);
            Assert.Null(rejected.Query); Assert.Equal(EveNativeGraphFailure.DataBinding, rejected.Error!.Category);
        });

    [Fact]
    public void Changed_source_binding_rejects_before_any_effect_coverage()
        => new CombatDroneNoTargetFixture().Check(f =>
        {
            f.Admit(); var changed = new CombatDroneNoTargetFixture();
            changed.Edit("typeDogma", 24241, r => r["dogmaAttributes"]!.AsArray()
                .Single(a => a!["attributeID"]!.GetValue<int>() == 292)!["value"] = 6d);
            changed.Admit();
            var actual = EveOrdinaryEffectApplication.Compile(f.Plan, changed.Data); f.Actual = actual;
            Assert.Null(actual.Plan); Assert.Equal("DATA_BINDING", actual.Error!.Code);
            Assert.Empty(actual.Coverage); Assert.Empty(actual.SemanticBindings);
        });
}
