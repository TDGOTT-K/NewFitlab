using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;

namespace NEngine.Integration.Tests.NativeFitting.ImperativeSkills;

internal static class ImperativeSkillFixture
{
    internal static StaticDataFixture Files(int skill = 3321, bool targets = true)
    {
        var files = ApplicationFixture.Files(9000, modifiers:
            [EffectFixture.Modifier("itemID", "ItemModifier", 4, 280, 292)]);
        var types = ApplicationFixture.Rows(files, "types");
        if (types.All(t => t["_key"]!.GetValue<int>() != skill)) types.Add(InstanceFixture.Type(skill, 100));
        InstanceFixture.Rows(files, "types", types.ToArray());
        var attributes = ApplicationFixture.Rows(files, "dogmaAttributes");
        attributes.Add(InstanceFixture.Attribute(292));
        InstanceFixture.Rows(files, "dogmaAttributes", attributes.ToArray());
        foreach (var id in new[] { 660, 661, 662, 668 }) ApplicationFixture.AddEffect(files, id);
        var rows = ApplicationFixture.Rows(files, "typeDogma");
        foreach (var type in new[] { 10, 20, 30, 2001 })
        {
            rows.RemoveAll(r => r["_key"]!.GetValue<int>() == type);
            rows.Add(targets ? InstanceFixture.Dogma(type, (182, skill), (277, 1),
                (114, 10), (116, 20), (118, 30), (117, 40)) : InstanceFixture.Dogma(type));
        }
        rows.Add(InstanceFixture.Dogma(skill, (292, 5)));
        InstanceFixture.Rows(files, "typeDogma", rows.ToArray());
        ApplicationFixture.SetEffects(files, 20, (12, false));
        // Scaling follows the first damage edge in dispatch: graph dependencies must still consume it.
        ApplicationFixture.SetEffects(files, skill, (660, false), (9000, false), (668, false),
            (661, false), (662, false));
        return files;
    }

    internal static JsonObject Request(int skill = 3321, int level = 3)
    {
        var request = EffectFixture.Request();
        request["skills"] = new JsonObject { [skill.ToString()] = level, ["2001"] = 0 };
        return request;
    }
}
