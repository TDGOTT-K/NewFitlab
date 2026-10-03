using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.OnlineResources;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.ImperativeSkills;

public sealed class ImperativeMissileSkillTests
{
    [Theory]
    [InlineData(3320, 3, 11.5)] [InlineData(3321, 3, 11.5)] [InlineData(3322, 3, 11.5)]
    [InlineData(3324, 3, 11.5)] [InlineData(3325, 3, 11.5)] [InlineData(3326, 3, 11.5)]
    [InlineData(25719, 3, 11.5)] [InlineData(3321, 0, 10)]
    public void FrozenSkillConditionsMapAllChannelsAcrossDirectOwnerScope(int skill, int level, double damage)
    {
        using var fixture = new EffectFixture(ImperativeSkillFixture.Files(skill),
            ImperativeSkillFixture.Request(skill, level));
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.Null(result.Error);
        var plan = Assert.IsType<EveOrdinaryEffectPlan>(result.Plan);
        Assert.Same(fixture.Plan, plan.InstancePlan);
        var expansions = plan.Expansions.Where(e => e.SourceId == "skill." + skill).ToArray();
        Assert.Equal(new[] { 660, 9000, 668, 661, 662 }, expansions.Select(e => e.EffectId));
        var targets = new[] { "charge.gun10", "charge.gun2", "module.gun10", "module.gun2", "ship", "skill.2001" };
        foreach (var (effect, attribute) in new[] { (660, 114), (661, 116), (662, 118), (668, 117) })
        {
            var expansion = expansions.Single(e => e.EffectId == effect);
            Assert.Equal(EveDeclarativeEffectState.ResolvedTargets, expansion.State);
            Assert.Equal(targets, expansion.Edges.Select(e => e.TargetId));
            Assert.Empty(expansion.SemanticBindings);
            Assert.Same(fixture.Data.Effects.Single(e => e.Record.Id == effect).Record, expansion.EffectSource);
            Assert.Equal(fixture.Data.Binding, expansion.Binding);
            Assert.Equal(fixture.Data.SubsetSha256, expansion.SubsetSha256);
            Assert.Equal(fixture.Data.SourceManifestSha256, expansion.SourceManifestSha256);
            Assert.Equal(fixture.Plan.InputSha256, expansion.InputSha256);
            foreach (var edge in expansion.Edges)
            {
                Assert.Equal($"skill.{skill}.{effect}.{edge.TargetId}", edge.Id);
                Assert.Equal("skill." + skill, edge.SourceId); Assert.Equal(292, edge.SourceAttribute);
                Assert.Equal(attribute, edge.TargetAttribute); Assert.Equal(6, edge.Operation);
                Assert.False(edge.PenaltyEligible); Assert.Equal("default", edge.PenaltyGroup);
                Assert.Equal(effect, edge.EffectId); Assert.Null(edge.Formula);
                var target = fixture.Plan.Instances.Single(i => i.Id == edge.TargetId);
                Assert.Equal("pilot", target.OwnerId); Assert.Contains(skill, target.RequiredSkills.Keys);
            }
            var row = result.Coverage.Single(c => c.SourceId == expansion.SourceId && c.EffectId == effect);
            Assert.Equal(EveOrdinaryEffectState.AppliedStatic, row.State);
            Assert.Equal(targets.Length, row.TargetCount); Assert.Null(row.Error);
            Assert.Throws<NotSupportedException>(() => ((IList<EveDeclarativeEdge>)expansion.Edges).Clear());
        }
        Assert.All(fixture.Plan.Instances, i => Assert.Equal("pilot", i.OwnerId));
        var query = OnlineResourceEdgeTests.Query(plan, [new("ship", 114), new("skill." + skill, 292)]);
        var values = query.Evaluate();
        StaticDataFixture.Bits(damage, values.Results[0].Value);
        StaticDataFixture.Bits(5 * level, values.Results[1].Value);
        OnlineResourceEdgeTests.Explain(query);
        var other = EveFitInstanceAdmission.Compile(InstanceFixture.Bytes(ImperativeSkillFixture.Request(skill)),
            fixture.Data).Plan!;
        var rejected = EveNativeGraphAdmission.CompileExpanded(other, fixture.Data, plan.Expansions,
            [new("ship", 114)]);
        Assert.Null(rejected.Query); Assert.Equal(EveNativeGraphFailure.DataBinding, rejected.Error!.Category);
        var explicitResult = EveDeclarativeEffectExpansion.Compile(fixture.Plan, fixture.Data,
            "skill." + skill, 660);
        Assert.Equal(EveDeclarativeEffectState.RequiresAdapter, explicitResult.Expansion!.State);
    }

    [Fact]
    public void NoRequiredSkillTargetsRetainsEmptyTrustedExpansion()
    {
        var files = ImperativeSkillFixture.Files(targets: false);
        var dogma = ApplicationFixture.Rows(files, "typeDogma");
        dogma.RemoveAll(r => r["_key"]!.GetValue<int>() == 30);
        dogma.Add(InstanceFixture.Dogma(30, (182, 2000), (277, 1)));
        InstanceFixture.Rows(files, "typeDogma", dogma.ToArray());
        using var fixture = new EffectFixture(files, ImperativeSkillFixture.Request());
        Assert.Contains(2000, fixture.Plan.Instances.Single(i => i.Id == "charge.gun2").RequiredSkills.Keys);
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.Null(result.Error); Assert.NotNull(result.Plan);
        var rows = result.Coverage.Where(c => c.EffectId is 660 or 661 or 662 or 668).ToArray();
        Assert.Equal(4, rows.Length);
        Assert.All(rows, r => { Assert.Equal(EveOrdinaryEffectState.ResolvedNoTargets, r.State);
            Assert.Equal(0, r.TargetCount); });
        foreach (var row in rows)
        {
            var expansion = result.Plan.Expansions.Single(e =>
                e.SourceId == row.SourceId && e.EffectId == row.EffectId);
            Assert.Equal(EveDeclarativeEffectState.ResolvedNoTargets, expansion.State); Assert.Empty(expansion.Edges);
        }
    }

    [Theory]
    [InlineData(3319, 660)] [InlineData(2000, 660)] [InlineData(3321, 1851)] [InlineData(3321, 1730)]
    public void OtherSkillsAndAdaptersStillRejectWithoutPartialPlan(int skill, int effect)
    {
        var files = ImperativeSkillFixture.Files(skill);
        if (effect != 660) ApplicationFixture.AddEffect(files, effect);
        ApplicationFixture.SetEffects(files, skill, (9000, false), (effect, false), (668, false));
        using var fixture = new EffectFixture(files, ImperativeSkillFixture.Request(skill));
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.Null(result.Plan); Assert.Equal("IMPERATIVE_EFFECT_ADAPTER_MISSING", result.Error!.Code);
        Assert.Equal(effect, result.Coverage[result.Error.CoverageIndex!.Value].EffectId);
        Assert.Equal(668, result.Coverage.Last().EffectId);
        Assert.Same(result.Error, result.Coverage.First(c => c.Error is not null).Error);
    }

    [Fact]
    public void NonSkillSourceCannotUseSkillAdapter()
    {
        var files = ImperativeSkillFixture.Files();
        ApplicationFixture.SetEffects(files, 20, (660, false));
        using var fixture = new EffectFixture(files, ImperativeSkillFixture.Request());
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.Null(result.Plan); Assert.Equal("IMPERATIVE_EFFECT_ADAPTER_MISSING", result.Error!.Code);
        Assert.Equal("module.gun2", result.Coverage[result.Error.CoverageIndex!.Value].SourceId);
    }

    [Theory]
    [InlineData(0, EveOrdinaryEffectState.AppliedStatic)]
    [InlineData(4, EveOrdinaryEffectState.AppliedStatic)]
    [InlineData(1, EveOrdinaryEffectState.InactiveState)]
    [InlineData(2, EveOrdinaryEffectState.InactiveState)]
    [InlineData(5, EveOrdinaryEffectState.InactiveState)]
    [InlineData(3, EveOrdinaryEffectState.Unsupported)]
    public void OrdinaryCategoryAndStateGatesStillPrecedeSkillAdapter(int category, EveOrdinaryEffectState state)
    {
        var files = ImperativeSkillFixture.Files();
        var effects = ApplicationFixture.Rows(files, "dogmaEffects");
        var row = effects.Single(e => e["_key"]!.GetValue<int>() == 660);
        row["effectCategoryID"] = category; row["name"] = "not-a-sample-signature";
        InstanceFixture.Rows(files, "dogmaEffects", effects.ToArray());
        using var fixture = new EffectFixture(files, ImperativeSkillFixture.Request());
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.Equal(state, result.Coverage.Single(c => c.EffectId == 660).State);
        if (state == EveOrdinaryEffectState.Unsupported)
        { Assert.Null(result.Plan); Assert.Equal("EFFECT_CATEGORY", result.Error!.Code); }
        else { Assert.Null(result.Error); Assert.NotNull(result.Plan); }
    }

    [Fact]
    public void NonemptyDeclarationUsesOriginalDeclarationPath()
    {
        var files = ImperativeSkillFixture.Files();
        var effects = ApplicationFixture.Rows(files, "dogmaEffects");
        var index = effects.FindIndex(e => e["_key"]!.GetValue<int>() == 660);
        effects[index] = EffectFixture.Effect(660, [EffectFixture.Modifier("itemID", "ItemModifier", 2, 280, 292)]);
        InstanceFixture.Rows(files, "dogmaEffects", effects.ToArray());
        using var fixture = new EffectFixture(files, ImperativeSkillFixture.Request());
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.Null(result.Error);
        var expansion = result.Plan!.Expansions.Single(e => e.EffectId == 660);
        var edge = Assert.Single(expansion.Edges);
        Assert.Equal("skill.3321.660.0.skill.3321", edge.Id); Assert.Equal(292, edge.TargetAttribute);
        MechanismApplicationTests.Compare(fixture, expansion);
    }
}
