using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.CloakingSkill;

public sealed class CloakingSkillBoundaryTests
{
    [Theory]
    [InlineData("name", "EVE_CLOAK_SKILL_METADATA")]
    [InlineData("category4", "EVE_CLOAK_SKILL_METADATA")]
    [InlineData("category3", "EFFECT_CATEGORY")]
    [InlineData("category1", null)] [InlineData("category5", null)]
    public void Recognized_metadata_refuses_after_original_state_and_category_gates(string mode, string? error)
    {
        var f = new CloakingSkillFixture();
        f.Edit("dogmaEffects", 848, r =>
        {
            if (mode == "name") r["name"] = "wrong-cloaking-name";
            else r["effectCategoryID"] = int.Parse(mode["category".Length..],
                System.Globalization.CultureInfo.InvariantCulture);
        });
        f.Admit(); var observed = new CloakingSkillReference(f).Observe();
        var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data);
        CloakingSkillReference.Save(f.Output, "native-failure-or-inactive.json", actual, f.Data);
        CloakingSkillChecks.Coverage(observed.Analysis, actual);
        var row = Assert.Single(actual.Coverage, c => c.EffectId == 848);
        if (error is null)
        {
            Assert.Null(actual.Error); Assert.NotNull(actual.Plan); Assert.Null(observed.Rejection);
            Assert.Equal(EveOrdinaryEffectState.InactiveState, row.State); Assert.Null(row.TargetCount);
            Assert.DoesNotContain(actual.Plan!.Expansions, e => e.EffectId == 848);
        }
        else
        {
            Assert.Null(actual.Plan); Assert.Equal(error, actual.Error!.Code);
            Assert.Equal("EVE_COMPILE_COVERAGE", observed.Rejection);
            Assert.Equal(error, row.Error!.Code);
            Assert.Equal(actual.Coverage.ToList().IndexOf(row), row.Error.CoverageIndex);
            Assert.Equal(EveOrdinaryEffectState.Unsupported, row.State);
            var frozen = Assert.Single(observed.Analysis.Coverage, c => c.EffectId == 848);
            Assert.Equal(error, frozen.Reason);
            var failure = JsonNode.Parse(File.ReadAllBytes(Path.Combine(f.Output, "public-compile-failure.json")))!;
            Assert.Equal("Only admitted, resource-valid fixed fitting graphs can be compiled.",
                failure["Message"]!.GetValue<string>());
            Assert.Null(failure["Details"]); Assert.Null(failure["Issues"]);
            Assert.Equal(actual.Coverage[^1].EffectId, observed.Analysis.Coverage[^1].EffectId);
            Assert.True(actual.Coverage.Count > actual.Error.CoverageIndex);
        }
    }

    [Fact]
    public void Nonempty_declared_chain_retains_original_ordinal_edge_and_overrides_empty_metadata_recognition()
    {
        var f = new CloakingSkillFixture();
        f.Edit("dogmaEffects", 848, r =>
        {
            r["name"] = "declared-control";
            r["modifierInfo"] = new JsonArray(EffectFixture.Modifier(function: "LocationRequiredSkillModifier",
                from: 619, target: 560, skill: 11579));
        });
        var (_, plan, _) = CloakingSkillChecks.Compare(f);
        var edge = Assert.Single(CloakingSkillChecks.Cloak(plan).Edges);
        Assert.Equal("skill.11579.848.0.module.cloak1", edge.Id); Assert.Null(edge.Formula);
    }

    [Fact]
    public void Unknown_empty_source_refuses_with_complete_ordered_coverage_and_no_plan()
    {
        var f = new CloakingSkillFixture();
        f.Edit("typeDogma", 11579, r => r["dogmaEffects"]!.AsArray()
            .Single(e => e!["effectID"]!.GetValue<int>() == 848)!["effectID"] = 854);
        f.Edit("dogmaEffects", 854, r => r["modifierInfo"] = new JsonArray());
        f.Admit(); var observed = new CloakingSkillReference(f).Observe();
        var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data);
        CloakingSkillReference.Save(f.Output, "native-unknown.json", actual, f.Data);
        Assert.Null(actual.Plan); Assert.Equal("IMPERATIVE_EFFECT_ADAPTER_MISSING", actual.Error!.Code);
        Assert.Equal("EVE_COMPILE_COVERAGE", observed.Rejection);
        CloakingSkillChecks.Coverage(observed.Analysis, actual);
        Assert.NotEmpty(actual.Coverage); Assert.Contains(actual.Coverage, c => c.EffectId == 850);
        Assert.All(actual.Coverage.Where(c => c.Error is not null), c =>
            Assert.Equal("IMPERATIVE_EFFECT_ADAPTER_MISSING", c.Error!.Code));
    }

    [Fact]
    public void Generic_public_empty_cannot_supply_trusted_edges_or_execute_the_adapter()
    {
        var f = new CloakingSkillFixture(); f.Admit();
        var empty = EveDeclarativeEffectExpansion.Compile(f.Plan, f.Data, "skill.11579", 848);
        Assert.Null(empty.Error); Assert.Equal(EveDeclarativeEffectState.RequiresAdapter, empty.Expansion!.State);
        Assert.Empty(empty.Expansion.Edges);
        var rejected = EveNativeGraphAdmission.CompileExpanded(f.Plan, f.Data, [empty.Expansion],
            [new("module.cloak1", 560, true)]);
        Assert.Null(rejected.Query); Assert.Equal(EveNativeGraphFailure.RequiresAdapter, rejected.Error!.Category);
        var trusted = EveOrdinaryEffectApplication.Compile(f.Plan, f.Data).Plan!;
        CloakingSkillChecks.CloakEdges(CloakingSkillChecks.Cloak(trusted), "module.cloak1");
        Assert.NotNull(EveNativeGraphAdmission.CompileExpanded(f.Plan, f.Data, trusted.Expansions,
            [new("module.cloak1", 560, true)]).Query);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Expansion_requires_exact_instanceplan_even_for_equal_input_and_rejects_changed_input(bool change)
    {
        var f = new CloakingSkillFixture(); f.Admit();
        var result = EveOrdinaryEffectApplication.Compile(f.Plan, f.Data); var plan = result.Plan!;
        var request = f.Request.DeepClone().AsObject(); if (change) request["skills"]!["11579"] = 5;
        var second = EveFitInstanceAdmission.Compile(
            NEngine.Integration.Tests.NativeFitting.Input.InstanceFixture.Bytes(request), f.Data).Plan!;
        Assert.NotSame(f.Plan, second);
        var actual = EveNativeGraphAdmission.CompileExpanded(second, f.Data, plan.Expansions, []);
        Assert.Null(actual.Query); Assert.Equal(EveNativeGraphFailure.DataBinding, actual.Error!.Category);
        Assert.Equal("expansions[0]", actual.Error.Path);
    }

    [Fact]
    public void Changed_static_source_identity_refuses_before_any_coverage()
    {
        var f = new CloakingSkillFixture(); f.Admit(); var changed = new CloakingSkillFixture();
        changed.Edit("typeDogma", 11579, r => CloakingSkillFixture.Value(r, 619, -11)); changed.Admit();
        var actual = EveOrdinaryEffectApplication.Compile(f.Plan, changed.Data);
        Assert.Null(actual.Plan); Assert.Equal("DATA_BINDING", actual.Error!.Code);
        Assert.Empty(actual.Coverage); Assert.Empty(actual.SemanticBindings);
    }

    [Fact]
    public void Prerequisite_closure_diagnostics_keep_original_messages_details_and_order_after_effect_failure()
    {
        var f = new CloakingSkillFixture(); f.Request["skills"]!.AsObject().Remove("3426");
        f.Edit("dogmaEffects", 848, r => r["name"] = "metadata-failure"); f.Admit();
        var observed = new CloakingSkillReference(f).Observe();
        var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data);
        CloakingSkillReference.Save(f.Output, "native-prerequisite.json", actual, f.Data);
        Assert.Null(actual.Plan); Assert.Equal("SKILL_REQUIRED", actual.Error!.Code);
        Assert.Contains(actual.Coverage, c => c.Error?.Code == "EVE_CLOAK_SKILL_METADATA");
        var native = Assert.Single(actual.SkillDiagnostics);
        var old = Assert.Single(observed.Analysis.Errors);
        Assert.Equal("SKILL_REQUIRED", old.Code); Assert.Equal(3426, old.Details!.SkillTypeId);
        Assert.Equal(old.Message, native.Message); Assert.Equal(old.InstanceId, native.InstanceId);
        Assert.Equal(old.Details!.FieldPath, native.Details.FieldPath);
        Assert.Equal(old.Details.Used, native.Details.Used); Assert.Equal(old.Details.Limit, native.Details.Limit);
        Assert.Equal(old.Details.Dependencies, native.Details.Dependencies);
        Assert.Same(f.Plan.Instances.Single(i => i.Id == "skill.3426"), native.Origin.Skill);
        Assert.NotEmpty(native.Origin.RequiredSkill.Source.Sources);
        Assert.Equal("EVE_COMPILE_COVERAGE", observed.Rejection);
        CloakingSkillChecks.Coverage(observed.Analysis, actual);
    }
}
