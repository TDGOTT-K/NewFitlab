using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Reference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.CloakingSkill;

public sealed class CloakingSkillTests
{
    [Fact]
    public void Qualified_complete_external_package_and_occurrences_remain_exact()
        => CloakingSkillIdentity.CompletePackage();

    [Theory]
    [InlineData("natural-no-target", 0, 183)]
    [InlineData("natural-single", 1, 197)]
    [InlineData("natural-two-targets", 2, 211)]
    public void Natural_public_full_fitting_matches_all_roots_edges_sources_and_explanation(
        string name, int targets, int roots)
    {
        var f = new CloakingSkillFixture(name); var (reference, plan, query) = CloakingSkillChecks.Compare(f);
        Assert.Equal(roots, query.Queries.Count); Assert.Empty(reference.Analysis.Errors);
        Assert.Empty(reference.Analysis.Warnings);
        CloakingSkillChecks.CloakEdges(CloakingSkillChecks.Cloak(plan),
            Enumerable.Range(1, targets).Select(i => "module.cloak" + i).ToArray());
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(CloakingSkillReference.Json(reference.Analysis)),
            CloakingSkillIdentity.Json("observations/" + name + "/analysis.json")));
        Assert.All(f.Plan.Instances.Where(i => i.Id.StartsWith("module.", StringComparison.Ordinal)),
            i => Assert.False(i.Online));
        Assert.Equal(105, query.InstancePlan.Definitions.Single(d => d.Record.Id == 619).UnitId);
        Assert.Equal(101, query.InstancePlan.Definitions.Single(d => d.Record.Id == 560).UnitId);
    }

    [Theory]
    [InlineData(1)] [InlineData(3)] [InlineData(5)]
    public void Final619_later850_scales_once_and_never_again_by_level(int level)
    {
        var f = new CloakingSkillFixture(); f.Request["skills"]!["11579"] = level;
        var (reference, _, _) = CloakingSkillChecks.Compare(f);
        StaticDataFixture.Bits(-10d * level, reference.Traces!["skill.11579/619"].Value);
        StaticDataFixture.Bits(30000d * (1d + (-10d * level) / 100d),
            reference.Traces["module.cloak1/560"].Value);
    }

    [Fact]
    public void Changed_final_source_and_later_declaration_keep_reference_order_and_bits()
    {
        var f = new CloakingSkillFixture();
        f.Edit("typeDogma", 11579, r => CloakingSkillFixture.Value(r, 619, -7.5));
        var (reference, plan, _) = CloakingSkillChecks.Compare(f);
        Assert.True(plan.Expansions.ToList().FindIndex(e => e.EffectId == 848)
            < plan.Expansions.ToList().FindIndex(e => e.EffectId == 850));
        StaticDataFixture.Bits(-22.5, reference.Traces!["skill.11579/619"].Value);
        StaticDataFixture.Bits(23250, reference.Traces["module.cloak1/560"].Value);
    }

    [Fact]
    public void Targets_are_ordinal_independent_of_request_order_and_activation()
    {
        var f = new CloakingSkillFixture("natural-two-targets");
        f.Request["items"]![0]!["id"] = "cloak2"; f.Request["items"]![1]!["id"] = "cloak10";
        var (_, plan, _) = CloakingSkillChecks.Compare(f);
        CloakingSkillChecks.CloakEdges(CloakingSkillChecks.Cloak(plan), "module.cloak10", "module.cloak2");
    }

    [Fact]
    public void Required_skill_removal_excludes_real_fitted_target_without_an_owner_filter()
    {
        var f = new CloakingSkillFixture();
        f.Edit("typeDogma", 11370, r =>
        {
            var attributes = r["dogmaAttributes"]!.AsArray();
            foreach (var a in attributes.Where(a => a!["attributeID"]!.GetValue<int>() is 182 or 277).ToArray())
                attributes.Remove(a);
        });
        var (_, plan, _) = CloakingSkillChecks.Compare(f);
        CloakingSkillChecks.CloakEdges(CloakingSkillChecks.Cloak(plan));
    }

    [Fact]
    public void Standalone_frozen_public_selector_includes_nonmodule_otherowner_offline_at_location()
    {
        // A selector unit observation; the ordinary fit cannot manufacture arbitrary category/owner objects.
        var source = new DogmaItem { Id = "skill", ShipId = "ship", OwnerId = "pilot" };
        DogmaItem Target(string id, string location, bool required, int category, string owner) => new()
        {
            Id = id, LocationId = location, ShipId = "ship", CategoryId = category, OwnerId = owner, Online = false,
            RequiredSkills = required ? new Dictionary<int, int> { [11579] = 1 } : new Dictionary<int, int>()
        };
        var selected = DogmaScope.Select(new[] { new DogmaItem { Id = "ship", ShipId = "ship", OwnerId = "pilot" },
            Target("z", "ship", true, 8, "other"),
            Target("a", "ship", true, 6, "pilot"), Target("remote", "elsewhere", true, 7, "pilot"),
            Target("missing", "ship", false, 7, "pilot") }, source, "shipID",
            "LocationRequiredSkillModifier", skillId: 11579);
        Assert.Equal(new[] { "a", "z" }, selected.Select(i => i.Id));
    }

    [Fact]
    public void Strict_root_and_edge_comparator_negatives_actually_fail()
    {
        var f = new CloakingSkillFixture(); var (reference, plan, query) = CloakingSkillChecks.Compare(f);
        var result = query.Evaluate(); var row = result.Results[0];
        var values = result.Results.ToArray(); values[0] = row with
            { Value = BitConverter.Int64BitsToDouble(row.ValueBits!.Value ^ 1) };
        Assert.ThrowsAny<Exception>(() => CloakingSkillChecks.Roots(reference, query,
            new(values, result.CompletedRootIndices, result.FirstFaultIndex, result.UnsupportedQueryIndex)));
        var bad = new CloakingSkillFixture();
        bad.Edit("typeDogma", 11579, r => CloakingSkillFixture.Value(r, 619, -9)); bad.Admit();
        var badPlan = EveOrdinaryEffectApplication.Compile(bad.Plan, bad.Data).Plan!;
        var missing = EveNativeGraphAdmission.CompileExpanded(f.Plan, f.Data,
            plan.Expansions.Where(e => e.EffectId != 848).ToArray(), query.Queries).Query!;
        Assert.ThrowsAny<Exception>(() => ReferenceProjection.Edges(reference.Snapshot!, missing));
        Assert.Null(EveNativeGraphAdmission.CompileExpanded(f.Plan, f.Data, badPlan.Expansions, query.Queries).Query);
    }
}
