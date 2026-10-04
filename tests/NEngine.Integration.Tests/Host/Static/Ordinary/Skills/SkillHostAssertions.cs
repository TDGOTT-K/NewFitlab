using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.SkillReference;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Skills;

internal static class SkillHostAssertions
{
    internal static JsonNode Issues(IEnumerable<EveOrdinarySkillDiagnostic> diagnostics)
        => SkillReferenceTests.Node(diagnostics.Select(d => new { d.Code, d.Message, d.InstanceId, d.Details }));

    internal static void Projection(EveFitInstancePlan plan, EveOrdinaryEffectResult application, JsonNode? errors)
    {
        var skills = application.SkillDiagnostics;
        Assert.Equal(plan.Diagnostics.Count, skills.Count);
        if (errors is not null)
            SkillJson.Equal(new JsonArray(errors.AsArray().Where(e => e!["Code"]!.GetValue<string>()
                == "SKILL_REQUIRED").Select(e => e!.DeepClone()).ToArray()), Issues(skills));
        for (var i = 0; i < skills.Count; i++)
        {
            var value = skills[i]; var diagnostic = plan.Diagnostics[i]; var origin = value.Origin;
            Assert.Same(diagnostic, value.Diagnostic);
            Assert.Equal("SKILL_REQUIRED", value.Code);
            Assert.Equal($"{diagnostic.InstanceId} requires {diagnostic.SkillTypeId} level "
                + $"{diagnostic.RequiredLevel}.", value.Message);
            Assert.Equal(diagnostic.InstanceId, value.InstanceId);
            Assert.Equal(EveFitInstanceDiagnosticKind.SkillRequired, diagnostic.Kind);
            Assert.Same(plan.Instances.Single(t => t.Id == diagnostic.InstanceId), origin.Target);
            Assert.Same(plan.Instances.Single(t => t.Id == "skill." + diagnostic.SkillTypeId), origin.Skill);
            Assert.Equal(16, origin.Skill.CategoryId);
            var pairs = new[] { (182, 277), (183, 278), (184, 279), (1285, 1286),
                (1289, 1287), (1290, 1288) };
            var pair = pairs.Single(p => origin.Target.Attributes.TryGetValue(p.Item1, out var v)
                && v.Value == diagnostic.SkillTypeId);
            Assert.Equal(pair, (origin.AttributeId, origin.LevelAttributeId));
            Assert.Same(origin.Target.Attributes[pair.Item1], origin.RequiredSkill);
            Assert.Same(origin.Target.Attributes[pair.Item2], origin.RequiredLevel);
            Assert.Same(origin.Skill.Attributes[280], origin.SkillLevel);
            Assert.Same(plan.Definitions.Single(d => d.Record.Id == pair.Item1), origin.SkillDefinition);
            Assert.Same(plan.Definitions.Single(d => d.Record.Id == pair.Item2), origin.LevelDefinition);
            Assert.Same(plan.Definitions.Single(d => d.Record.Id == 280), origin.SkillLevelDefinition);
            Assert.Same(origin.Target.Attributes[pair.Item1].Source, origin.RequiredSkill.Source);
            Assert.Same(origin.Target.Attributes[pair.Item2].Source, origin.RequiredLevel.Source);
            Assert.Same(origin.Skill.TypeSource, origin.SkillLevel.Source);
            Bits(diagnostic.SkillTypeId, origin.RequiredSkill.Value);
            Bits(diagnostic.RequiredLevel, origin.RequiredLevel.Value);
            Bits(diagnostic.ActualLevel, origin.SkillLevel.Value);
            var details = value.Details;
            Assert.Equal(diagnostic.Path, details.FieldPath); Assert.Equal(origin.Target.TypeId, details.TypeId);
            Assert.Equal(diagnostic.InstanceId, details.InstanceId); Assert.Equal("skill_level", details.ResourceId);
            Assert.Equal(diagnostic.SkillTypeId, details.SkillTypeId);
            Bits(diagnostic.ActualLevel, details.Used); Bits(diagnostic.RequiredLevel, details.Limit);
            Assert.Equal(new[] { origin.Target.Id, origin.Skill.Id }, details.Dependencies);
            Closed(details.Dependencies);
        }
        Closed(skills); OrdinaryAssertions.Coverage(plan, application); OrdinaryAssertions.Pending(plan);
    }

    internal static void Closed<T>(IReadOnlyList<T> values)
    {
        var list = Assert.IsAssignableFrom<IList<T>>(values);
        Assert.True(list.IsReadOnly); Assert.Throws<NotSupportedException>(() => list.Clear());
        if (values.Count != 0) Assert.Throws<NotSupportedException>(() => list[0] = values[0]);
    }

    private static void Bits(double expected, double actual)
        => Assert.Equal(BitConverter.DoubleToInt64Bits(expected), BitConverter.DoubleToInt64Bits(actual));
}
