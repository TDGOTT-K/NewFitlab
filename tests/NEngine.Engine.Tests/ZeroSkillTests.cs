using NEngine.Check;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class ZeroSkillTests
{
    [Theory]
    [InlineData(0, 2)]
    [InlineData(5, 7)]
    public void StructureSkillsKeepOnlyNativeEffectsAndTheirScaling(int level, int maxTargets)
    {
        var skills = new SkillProfile(new Dictionary<int, int>(), level);
        var input = Eft.Parse(Shared.Data, "[Astrahus, structure skills]", skills).Fit!;
        var fit = FitCompiler.Compile(Shared.Data, input);
        var targetSkill = Assert.Single(fit.Items, i => i.Kind == ItemKind.Skill && i.TypeId == 3429);
        Assert.Contains(fit.Edges, e => e.EffectId == 213 && e.Source == new ItemAttribute(targetSkill.Index, 280)
            && e.Target == new ItemAttribute(targetSkill.Index, 311));
        Assert.All(fit.Edges.Where(e => fit.Items[e.SourceItem].Kind == ItemKind.Skill), e =>
            Assert.Contains(e.EffectId, new[] { 213, 214, 152, 225, 208, 6396, 6400, 6401, 6679 }));
        var result = fit.Evaluate();
        Assert.Empty(result.Issues);
        Assert.Equal(maxTargets, result.Stats["lock.max_targets"]);
        Assert.Equal(0, result.Items["char"][352]);
    }

    [Theory]
    [InlineData("ishkur", 3328)]
    [InlineData("rifter", 3329)]
    public void ZeroSkillRetainsTheSameScalingEdgesAndDirectWarnings(string hull, int skillId)
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var c = CaseFiles.ReadCase(Path.Combine(root, "cases/fits", $"skill-level-{hull}-0.json"));
        var input = Eft.Parse(Shared.Data, c.Eft, c.Skills).Fit!;
        var zero = FitCompiler.Compile(Shared.Data, input);
        var trained = FitCompiler.Compile(Shared.Data, input with { Skills = SkillProfile.AllFive });
        var skill = Assert.Single(zero.Items, i => i.Kind == ItemKind.Skill && i.TypeId == skillId);
        Assert.Equal(0, skill.SkillLevel);
        Assert.Contains(zero.Edges, e => e.Source == new ItemAttribute(skill.Index, 280)
            && zero.Items[e.Target.Item].Kind == ItemKind.Hull && e.Operation == ModifierOperation.PreMultiply);
        Assert.Equal(trained.Items.Select(i => (i.Index, i.Kind, i.TypeId)),
            zero.Items.Select(i => (i.Index, i.Kind, i.TypeId)));
        Assert.Equal(trained.Edges.Select(e => e with { Formula = null }),
            zero.Edges.Select(e => e with { Formula = null }));
        Assert.Equal(trained.Slots, zero.Slots);
        var warning = Assert.Single(zero.Issues, i => i.Code == "SKILL_REQUIREMENT");
        Assert.Equal((IssueSeverity.Warning, "ship"), (warning.Severity, warning.Path));
        Assert.Contains("actual level 0", warning.Message);
        Assert.Equal(zero.Issues, FitCompiler.Compile(Shared.Data, input).Issues);
    }
}
