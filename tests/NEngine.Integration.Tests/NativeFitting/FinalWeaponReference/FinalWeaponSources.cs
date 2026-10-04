using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.FinalWeaponReference;

internal static class FinalWeaponSources
{
    // Source inventory and selector binding, not a claim that a rejected evaluator reached every value.
    internal static object Read(WeaponFixture fixture)
    {
        var inputs = fixture.Plan.Instances.Where(i => i.OtherId is not null).Select(node => new
        {
            node.Id, node.TypeId, node.RequiredSkills,
            Attributes = new[] { 51, 64, 114, 116, 117, 118, 54, 160, 620, 158, 654, 653, 1353 }
                .Where(node.Attributes.ContainsKey).Select(attribute => Value(node, attribute)).ToArray(),
        }).ToArray();
        var skill = fixture.Plan.Instances.SingleOrDefault(i => i.TypeId == 3324);
        object? skillBinding = null;
        if (skill is not null)
        {
            var dogma = fixture.Data.TypeDogma.Single(d => d.Record.Id == 3324);
            var effect = Assert.Single(dogma.Effects, e => e.EffectId == 668);
            Assert.False(effect.IsDefault);
            skillBinding = new
            {
                Skill = skill, DamageInput = Value(skill, 292), LevelInput = skill.Attributes[280],
                Dogma = dogma, Effect = effect,
                Definition = fixture.Data.Effects.Single(e => e.Record.Id == 668),
                Bindings = fixture.Plan.Instances.Where(i => i.OwnerId == skill.OwnerId
                    && i.RequiredSkills.ContainsKey(skill.TypeId)).OrderBy(i => i.Id, StringComparer.Ordinal)
                    .Select(target => new { SourceInstance = skill.Id, SourceAttribute = 292,
                        TargetInstance = target.Id, TargetAttribute = 117, Operation = 6,
                        RequiredSkill = skill.TypeId, RequiredLevel = target.RequiredSkills[skill.TypeId],
                        Target = target, target.RequiredSkills }).ToArray(),
            };
        }
        return new { Kind = "raw inventory and required-skill binding; not execution trace",
            Inputs = inputs, SkillBinding = skillBinding };

        object Value(EveFitInstance node, int attribute)
        {
            var raw = fixture.Store.Attribute(node.TypeId, attribute);
            var instance = node.Attributes[attribute];
            StaticDataFixture.Bits(raw.Value, instance.Value);
            Assert.Equal($"typeDogma:{node.TypeId}:{attribute}", instance.Origin);
            return new { AttributeId = attribute, Raw = raw, Instance = instance,
                Definition = fixture.Plan.Definitions.Single(a => a.Record.Id == attribute) };
        }
    }
}
