using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Host.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Reference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.CombatDroneSkillNoTargets;

public sealed class CombatDroneFamilyTests
{
    public static TheoryData<int, int> NaturalLevels => new()
    {
        { 24241, 1 }, { 24241, 3 }, { 24241, 5 }, { 33699, 1 }, { 33699, 3 }, { 33699, 5 },
        { 3441, 1 }, { 3441, 3 }, { 3441, 5 }, { 23594, 1 }, { 23594, 3 }, { 23594, 5 },
        { 12484, 1 }, { 12484, 3 }, { 12484, 5 }, { 12485, 1 }, { 12485, 3 }, { 12485, 5 },
        { 12486, 1 }, { 12486, 3 }, { 12486, 5 }, { 12487, 1 }, { 12487, 3 }, { 12487, 5 },
        { 60515, 1 }, { 60515, 3 }, { 60515, 5 }
    };

    [Theory]
    [MemberData(nameof(NaturalLevels))]
    public void Nine_natural_skills_preserve_full_public_graph_roots_bits_and_no_targets(int type, int level)
        => new CombatDroneNoTargetFixture(level, type).Check(f =>
        {
            var (reference, plan, _) = CombatDroneNoTargetComparisons.Compare(f);
            Assert.Empty(reference.Analysis.Errors); Assert.Empty(reference.Analysis.Warnings);
            Assert.True(reference.Analysis.StaticCoverageComplete);
            var selected = f.Plan.Instances.Single(i => i.TypeId == type);
            Assert.Equal(16, selected.CategoryId);
            foreach (var item in f.Plan.Instances)
                foreach (var (required, minimum) in item.RequiredSkills)
                    Assert.True(f.Request["skills"]![required.ToString()]!.GetValue<int>() >= minimum);
            foreach (var row in plan.Coverage.Where(c => c.EffectId == 1730))
                CombatDroneNoTargetComparisons.Empty(plan, row.SourceId);
            Assert.DoesNotContain(reference.Snapshot!.Graph.Items, i => i.CategoryId == 18);
            Assert.DoesNotContain(reference.Snapshot.Graph.Modifiers, e => e.EffectId == 1730);
            Assert.Equal(1, reference.Snapshot.Graph.Modifiers.Count(e => e.SourceId == selected.Id
                && e.EffectId == 146 && e.SourceAttribute == 280 && e.TargetAttribute == 292));
            if (type == 60515)
            {
                Assert.Contains(plan.Expansions, e => e.SourceId == selected.Id && e.EffectId == 12801);
                Assert.Contains(plan.Expansions, e => e.SourceId == selected.Id && e.EffectId == 12802);
            }
        });

    [Theory]
    [InlineData(24241)] [InlineData(33699)] [InlineData(3441)] [InlineData(23594)]
    [InlineData(12484)] [InlineData(12485)] [InlineData(12486)] [InlineData(12487)] [InlineData(60515)]
    public void Each_natural_prerequisite_failure_keeps_ordered_public_diagnostics_and_no_plan(int type)
        => new CombatDroneNoTargetFixture(5, type).Check(f =>
        {
            f.Admit(); var selected = f.Plan.Instances.Single(i => i.TypeId == type);
            var required = selected.RequiredSkills.OrderBy(p => p.Key).First().Key;
            f.Request["skills"]!.AsObject().Remove(required.ToString()); f.Admit(); var reference = f.Observe();
            Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
            var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
            Assert.Null(actual.Plan); Assert.Equal("SKILL_REQUIRED", actual.Error!.Code);
            CombatDroneNoTargetComparisons.Coverage(reference.Analysis, actual);
            Assert.Contains(actual.SkillDiagnostics, d => d.Details.SkillTypeId == required);
        });

    public static TheoryData<int, bool> HostModes => new()
    {
        { 24241, false }, { 24241, true }, { 33699, false }, { 33699, true },
        { 3441, false }, { 3441, true }, { 23594, false }, { 23594, true },
        { 12484, false }, { 12484, true }, { 12485, false }, { 12485, true },
        { 12486, false }, { 12486, true }, { 12487, false }, { 12487, true },
        { 60515, false }, { 60515, true }
    };

    [Theory]
    [MemberData(nameof(HostModes))]
    public void Default_scope6_both_modes_preserve_each_skill_closure_and_all_roots(int type, bool explain)
        => new CombatDroneNoTargetFixture(5, type).Check(f =>
        {
            f.Admit(); var reference = f.Observe(); Assert.Null(reference.Failure);
            var service = new EveNativeStaticService(f.Data); var complete = new List<string>();
            foreach (var batch in reference.Snapshot!.EvaluationKeys.Select(FrozenFitReference.Root).Chunk(256))
            {
                EveOrdinaryQualificationResult qualification; AdmittedEveNativeQuery query;
                EveNativeQueryEvaluation evaluation;
                if (explain)
                {
                    var result = service.ExplainOrdinaryInitialEvaluation(f.Input, batch);
                    Assert.Equal(EveNativeStaticState.Evaluated, result.State); f.Actual = result.Application;
                    query = result.GraphAdmission!.Query!; evaluation = result.Explanation!.Evaluation;
                    qualification = result.Qualification!; Assert.Same(query, result.Explanation.Query);
                }
                else
                {
                    var result = service.EvaluateOrdinary(f.Input, batch);
                    Assert.Equal(EveNativeStaticState.Evaluated, result.State); f.Actual = result.Application;
                    query = result.GraphAdmission!.Query!; evaluation = result.Evaluation!;
                    qualification = result.Qualification!;
                }
                CombatDroneNoTargetComparisons.Coverage(reference.Analysis, f.Actual!);
                CombatDroneNoTargetComparisons.Empty(f.Actual!.Plan!, "skill." + type);
                ReferenceProjection.Edges(reference.Snapshot, query);
                CombatDroneNoTargetComparisons.Roots(reference, query, evaluation);
                CombatDroneNoTargetComparisons.Evaluation(reference, query, evaluation);
                Assert.Equal(StaticDataFixture.Hash(f.Input), query.InputSha256);
                Assert.Equal(f.Data.Binding, query.Binding); Assert.Equal(f.Data.SubsetSha256, query.SubsetSha256);
                Assert.Equal(f.Data.SourceManifestSha256, query.SourceManifestSha256);
                Assert.Equal(6, (int)qualification.Scope); Assert.True(qualification.PermitsUserReads);
                Assert.Null(qualification.Failure); Assert.Empty(qualification.Diagnostics);
                Assert.Empty(qualification.Warnings); Assert.IsType<EveOrdinaryEmptyDroneBay>(qualification.DroneBay);
                complete.AddRange(query.Queries.Select(q => q.ItemId + "/" + q.AttributeId));
            }
            Assert.Equal(reference.Snapshot.EvaluationKeys, complete);
        });

    [Fact]
    public void Unrecognized_skill_cannot_gain_the_trusted_empty1730_adapter()
        => new CombatDroneNoTargetFixture().Check(f =>
        {
            f.Edit("typeDogma", 3436, r => r["dogmaEffects"]!.AsArray().Add(new JsonObject
                { ["effectID"] = 1730, ["isDefault"] = false }));
            f.Admit(); var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data);
            f.Actual = actual; Assert.Null(actual.Plan);
            var row = Assert.Single(actual.Coverage, c => c.SourceId == "skill.3436" && c.EffectId == 1730);
            Assert.Equal(EveOrdinaryEffectState.Unsupported, row.State);
            Assert.Equal("IMPERATIVE_EFFECT_ADAPTER_MISSING", row.Error!.Code);
            var generic = EveDeclarativeEffectExpansion.Compile(f.Plan, f.Data, "skill.3436", 1730);
            Assert.Null(generic.Error);
            Assert.Equal(EveDeclarativeEffectState.RequiresAdapter, generic.Expansion!.State);
        });
}
