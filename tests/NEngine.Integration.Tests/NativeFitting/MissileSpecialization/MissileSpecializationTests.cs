using NEngine.Admission.NativeFitting;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.Reference;
using Xunit;
using Xunit.Sdk;

namespace NEngine.Integration.Tests.NativeFitting.MissileSpecialization;

public sealed class MissileSpecializationTests
{
    [Theory]
    [InlineData(1)] [InlineData(0)] [InlineData(2)]
    public void Natural_public_single_no_target_and_two_targets_compare_whole_graph_and_all_roots(int targets)
    {
        using var fixture = new MissileSpecializationFixture("natural-" + targets, new StaticDataFixture(),
            MissileSpecializationFixture.Natural(targets));
        var expected = MissileSpecializationReference.Run(fixture);
        var plan = MissileSpecializationChecks.Complete(fixture, expected);
        MissileSpecializationChecks.Specialization(fixture, plan, expected, 20211, targets);
        Assert.Equal(targets == 0 ? "resolved_no_targets" : "applied_static",
            Assert.Single(expected.Analysis.Coverage, c => c.EffectId == 1851).Status);
        Assert.Empty(fixture.Plan.Diagnostics);
        fixture.Complete();
    }

    [Theory]
    [InlineData(1)] [InlineData(3)] [InlineData(5)]
    public void Later_declaration_changes293_without_reordering_or_double_scaling(int level)
    {
        var files = new StaticDataFixture();
        MissileSpecializationFixture.LaterSourceDeclaration(files);
        using var fixture = new MissileSpecializationFixture("later-" + level, files,
            MissileSpecializationFixture.Natural(level: level));
        var expected = MissileSpecializationReference.Run(fixture);
        var plan = MissileSpecializationChecks.Complete(fixture, expected);
        MissileSpecializationChecks.Specialization(fixture, plan, expected, 20211, 1);
        var effects = plan.Expansions.Where(e => e.SourceId == "skill.20211").Select(e => e.EffectId).ToArray();
        Assert.True(Array.IndexOf(effects, 1851) < Array.IndexOf(effects, 999999));
        var changedSource = expected.BaseTraces!["skill.20211/293"];
        Assert.Contains(changedSource.Steps, step => step.EffectId == 999999);
        var target = expected.BaseTraces["module.launcher1/51"];
        var specialization = Assert.Single(target.Steps, step => step.EffectId == 1851);
        StaticDataFixture.Bits(changedSource.Value, specialization.SourceValue);
        var query = MissileSpecializationChecks.Query(plan, [new("module.launcher1", 51), new("skill.20211", 293)]);
        ReferenceProjection.Roots(expected, query); MissileSpecializationChecks.Explain(query, expected);
        fixture.Complete();
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Owner_skill_scope_filters_categories_and_keeps_ordinal_and_offline_modules(bool offline)
    {
        var files = new StaticDataFixture();
        foreach (var type in new[] { 621, 209, 3325 })
            MissileSpecializationFixture.AddRequiredSkill(files, type, 20211);
        var request = MissileSpecializationFixture.Natural(2);
        request["skills"]!["3325"] = 5;
        request["items"]![0]!["id"] = "z2"; request["items"]![1]!["id"] = "z10";
        request["items"]![0]!["online"] = !offline;
        using var fixture = new MissileSpecializationFixture("selector-" + offline, files, request);
        var expected = MissileSpecializationReference.Run(fixture);
        var plan = MissileSpecializationChecks.Complete(fixture, expected);
        MissileSpecializationChecks.Specialization(fixture, plan, expected, 20211, 2);
        var specialization = plan.Expansions.Single(e => e.EffectId == 1851);
        Assert.Equal(new[] { "module.z10", "module.z2" }, specialization.Edges.Select(e => e.TargetId));
        Assert.Contains(fixture.Plan.Instances, i => i.CategoryId == 6 && i.RequiredSkills.ContainsKey(20211));
        Assert.Contains(fixture.Plan.Instances, i => i.CategoryId == 8 && i.RequiredSkills.ContainsKey(20211));
        Assert.Contains(fixture.Plan.Instances, i => i.CategoryId == 16 && i.RequiredSkills.ContainsKey(20211));
        Assert.All(fixture.Plan.Instances, i => Assert.Equal("pilot", i.OwnerId));
        Assert.Equal(!offline, fixture.Plan.Instances.Single(i => i.Id == "module.z2").Online);
        Assert.DoesNotContain(specialization.Edges, e => e.TargetId == "module.launcher3");
        fixture.Complete();
    }

    [Fact]
    public void Nonempty1851_declaration_retains_original_declarative_id_and_target_path()
    {
        var files = new StaticDataFixture();
        MissileSpecializationFixture.Mutate(files, "dogmaEffects", 1851, row => row["modifierInfo"] =
            new System.Text.Json.Nodes.JsonArray(EffectFixture.Modifier("itemID", "ItemModifier", 2, 280, 293)));
        using var fixture = new MissileSpecializationFixture("nonempty", files,
            MissileSpecializationFixture.Natural());
        var expected = MissileSpecializationReference.Run(fixture);
        var plan = MissileSpecializationChecks.Complete(fixture, expected);
        var expansion = plan.Expansions.Single(e => e.SourceId == "skill.20211" && e.EffectId == 1851);
        var edge = Assert.Single(expansion.Edges);
        Assert.Equal("skill.20211.1851.0.skill.20211", edge.Id);
        Assert.Equal("skill.20211", edge.TargetId); Assert.Equal(293, edge.TargetAttribute);
        Assert.Equal(280, edge.SourceAttribute); Assert.Equal(2, edge.Operation);
        var explicitExpansion = EveDeclarativeEffectExpansion.Compile(fixture.Plan, fixture.Data, "skill.20211", 1851);
        Assert.Equal(EveDeclarativeEffectState.ResolvedTargets, explicitExpansion.Expansion!.State);
        Assert.Equal(expansion.Edges, explicitExpansion.Expansion.Edges);
        fixture.Complete();
    }

    [Fact]
    public void Same_input_new_plan_cannot_borrow_trusted_expansions_and_identity_is_root_independent()
    {
        using var fixture = new MissileSpecializationFixture("identity", new StaticDataFixture(),
            MissileSpecializationFixture.Natural());
        var expected = MissileSpecializationReference.Run(fixture);
        var plan = MissileSpecializationChecks.Complete(fixture, expected);
        var query = MissileSpecializationChecks.Query(plan, [new("module.launcher1", 51)]);
        var otherRoots = MissileSpecializationChecks.Query(plan, [new("skill.20211", 293)]);
        Assert.Equal(query.GraphSha256, otherRoots.GraphSha256);
        Assert.Equal(query.SelectionSha256, otherRoots.SelectionSha256);
        var other = EveFitInstanceAdmission.Compile(fixture.Input, fixture.Data).Plan!;
        Assert.NotSame(fixture.Plan, other); Assert.Equal(fixture.Plan.InputSha256, other.InputSha256);
        var rejected = EveNativeGraphAdmission.CompileExpanded(other, fixture.Data, plan.Expansions,
            [new("module.launcher1", 51)]);
        Assert.Null(rejected.Query); Assert.Equal(EveNativeGraphFailure.DataBinding, rejected.Error!.Category);
        fixture.Complete();
    }

    [Fact]
    public void Independent_comparator_rejects_wrong_edge_metadata_order_null_formula_and_one_bit_value()
    {
        using var fixture = new MissileSpecializationFixture("comparator", new StaticDataFixture(),
            MissileSpecializationFixture.Natural(2));
        var expected = MissileSpecializationReference.Run(fixture);
        var plan = MissileSpecializationChecks.Complete(fixture, expected);
        var query = MissileSpecializationChecks.Query(plan, [new("module.launcher1", 51)]);
        var edges = expected.Snapshot!.Graph.Modifiers;
        var index = edges.FindIndex(e => e.EffectId == 1851);
        var original = edges[index];
        foreach (var corrupted in new[] { original with { SourceAttribute = 292 },
            original with { PenaltyEligible = true }, original with { PenaltyGroup = "wrong" },
            original with { Formula = new DogmaFormula
                { Operation = "reference", ItemId = "pilot", AttributeId = 212 } } })
        {
            edges[index] = corrupted;
            Assert.ThrowsAny<XunitException>(() => ReferenceProjection.Edges(expected.Snapshot, query));
        }
        edges[index] = edges[index + 1]; edges[index + 1] = original;
        Assert.ThrowsAny<XunitException>(() => ReferenceProjection.Edges(expected.Snapshot, query));
        edges[index + 1] = edges[index]; edges[index] = original;
        var traces = new Dictionary<string, DogmaTrace>(expected.BaseTraces!);
        var trace = traces["module.launcher1/51"];
        traces[trace.Key] = trace with { Value = BitConverter.Int64BitsToDouble(
            BitConverter.DoubleToInt64Bits(trace.Value) ^ 1L) };
        var wrong = expected with { BaseTraces = traces };
        Assert.ThrowsAny<XunitException>(() => ReferenceProjection.Roots(wrong, query));
        ReferenceProjection.Edges(expected.Snapshot, query); ReferenceProjection.Roots(expected, query);
        fixture.Complete();
    }
}

// A separate xUnit collection lets the same original bounded filter execute independent fixtures in parallel.
public sealed class MissileSpecializationTestsSkills
{
    public static IEnumerable<object[]> Skills => new[] { 20209, 20210, 20211, 20212, 20213, 25718 }
        .SelectMany(skill => new[] { 1, 3, 5 }.Select(level => new object[] { skill, level }));

    [Theory]
    [MemberData(nameof(Skills))]
    public void All_six_actual_specializations_read_graph_scaled293_at_levels1_3_5(int skill, int level)
    {
        var files = new StaticDataFixture();
        var request = MissileSpecializationFixture.ForSkill(files, skill, level);
        using var fixture = new MissileSpecializationFixture($"six-{skill}-{level}", files, request);
        var expected = MissileSpecializationReference.Run(fixture);
        var plan = MissileSpecializationChecks.Complete(fixture, expected);
        MissileSpecializationChecks.Specialization(fixture, plan, expected, skill, 1);
        Assert.Equal(level, fixture.Plan.Instances.Single(i => i.TypeId == skill).Attributes[280].Value);
        Assert.Contains(expected.BaseTraces!["skill." + skill + "/293"].Steps, step => step.EffectId == 163);
        fixture.Complete();
    }
}
