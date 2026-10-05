using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.MixedTailReference;

public sealed class MixedTailControlTests
{
    [Fact]
    public void SixInputsKeepBindingsAndExactlyDeclaredSourceOccurrences()
    {
        Assert.Equal(6, MixedTailCases.All.Length);
        foreach (var c in MixedTailCases.All)
        {
            var changes = new JsonArray();
            var files = MixedTailCases.Files(c, changes);
            var original = new StaticDataFixture();
            Assert.Equal(31, files.Content.Count);
            var changed = files.Content.Keys.Where(p => !files.Content[p].SequenceEqual(original.Content[p]))
                .Order(StringComparer.Ordinal).ToArray();
            Assert.Equal(changes.Select(n => n!["File"]!.GetValue<string>()).Distinct()
                .Order(StringComparer.Ordinal), changed);
            Assert.Equal(c.Id switch
            {
                "gun-missile" or "missile-gun" => 0,
                "final56-select-raw2" => 3,
                _ => 2,
            }, changes.Count(n => n!["Kind"]!.GetValue<string>() == "synthetic source control"));
            var input = MixedTailCases.Input(c);
            var request = JsonNode.Parse(input)!;
            Assert.Equal(587, request["shipTypeId"]!.GetValue<int>());
            var expectedSkills = new JsonObject();
            foreach (var caracal in new[] { false, true })
                foreach (var (key, _) in JsonNode.Parse(WeaponCases.Input(new("original", caracal)))!
                    ["skills"]!.AsObject()) expectedSkills[key] = 5;
            Assert.Equal(expectedSkills.Select(p => p.Key), request["skills"]!.AsObject().Select(p => p.Key));
            Assert.All(request["skills"]!.AsObject(), p => Assert.Equal(5, p.Value!.GetValue<int>()));
            var items = request["items"]!.AsArray();
            Assert.Equal(2, items.Count);
            var ids = c.MissileFirst ? new[] { "a.missile.3", "z.gun.20" }
                : new[] { "z.gun.20", "a.missile.3" };
            Assert.Equal(ids, items.Select(i => i!["id"]!.GetValue<string>()));
            for (var index = 0; index < 2; index++)
            {
                var item = items[index]!;
                var gun = ids[index] == "z.gun.20";
                Assert.Equal(gun ? 484 : 499, item["typeId"]!.GetValue<int>());
                Assert.Equal(gun ? 178 : 210, item["chargeTypeId"]!.GetValue<int>());
                Assert.Equal(index, item["slotIndex"]!.GetValue<int>());
                Assert.True(item["online"]!.GetValue<bool>());
                Assert.False(item["active"]!.GetValue<bool>()); Assert.False(item["overheated"]!.GetValue<bool>());
                Assert.Null(item["mutation"]);
            }
            var data = files.Admit();
            var admitted = EveFitInstanceAdmission.Compile(input, data);
            Assert.Null(admitted.Error); var plan = Assert.IsType<EveFitInstancePlan>(admitted.Plan);
            var module = plan.Instances.Single(i => i.Id == "module.z.gun.20");
            StaticDataFixture.Bits(3000, module.Attributes[51].Value);
            Assert.Equal(1, module.RequiredSkills[3300]);
            var skill = plan.Instances.Single(i => i.Id == "skill.3300");
            StaticDataFixture.Bits(5, skill.Attributes[280].Value);
            if (c.Skill.HasValue) StaticDataFixture.Bits(c.Skill.Value, skill.Attributes[441].Value);
            Assert.Contains(data.TypeDogma.Single(t => t.Record.Id == 3300).Effects, e => e.EffectId == 132);
            var effect = data.Effects.Single(e => e.Record.Id == 414);
            var modifier = Assert.Single(effect.Modifiers);
            Assert.Equal(c.Target56 ? 56 : 51, modifier.ModifiedAttributeId);
            Assert.Equal(3300, modifier.SkillTypeId); Assert.Equal(441, modifier.ModifyingAttributeId);
            Assert.Equal(6, modifier.Operation); Assert.Equal("shipID", modifier.Domain);
            Assert.Equal("LocationRequiredSkillModifier", modifier.Function);
        }
    }
}
