using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;

namespace NEngine.Integration.Tests.NativeFitting.Application;

internal static class ApplicationFixture
{
    internal static StaticDataFixture Files(int effect = 9000, int category = 0,
        JsonObject[]? modifiers = null, bool isDefault = true)
    {
        var files = EffectFixture.Control(effect, modifiers ?? [EffectFixture.Modifier()], category);
        if (effect == 101)
            InstanceFixture.Rows(files, "dogmaEffects", Rows(files, "dogmaEffects").Last());
        SetEffects(files, 20, (effect, isDefault));
        return files;
    }

    internal static JsonObject Request(bool online = true, bool active = false, bool hot = false)
    {
        var request = InstanceFixture.BasicRequest();
        var item = request["items"]![0]!;
        item["online"] = online; item["active"] = active; item["overheated"] = hot;
        return request;
    }

    internal static void SetEffects(StaticDataFixture files, int type, params (int Id, bool Default)[] effects)
    {
        var rows = Rows(files, "typeDogma");
        var row = rows.SingleOrDefault(r => r["_key"]!.GetValue<int>() == type);
        if (row is null) { row = InstanceFixture.Dogma(type); rows.Add(row); }
        row["dogmaEffects"] = new JsonArray(effects.Select(e => (JsonNode?)new JsonObject
            { ["effectID"] = e.Id, ["isDefault"] = e.Default }).ToArray());
        InstanceFixture.Rows(files, "typeDogma", rows.ToArray());
    }

    internal static List<JsonObject> Rows(StaticDataFixture files, string table)
        => StaticDataFixture.Lines(files.Content[StaticDataFixture.MainPath(table)])
            .Select(l => JsonNode.Parse(l)!.AsObject()).ToList();

    internal static void AddEffect(StaticDataFixture files, int id, int category = 0,
        params JsonObject[] modifiers)
    {
        var rows = Rows(files, "dogmaEffects");
        rows.Add(EffectFixture.Effect(id, modifiers, category));
        InstanceFixture.Rows(files, "dogmaEffects", rows.ToArray());
    }

    internal static void Group(StaticDataFixture files, int type, int group, int category)
    {
        var types = Rows(files, "types");
        types.Single(t => t["_key"]!.GetValue<int>() == type)["groupID"] = group;
        InstanceFixture.Rows(files, "types", types.ToArray());
        var groups = Rows(files, "groups");
        if (groups.All(g => g["_key"]!.GetValue<int>() != group))
            groups.Add(new JsonObject { ["_key"] = group, ["categoryID"] = category,
                ["name"] = new JsonObject { ["en"] = "Control" }, ["published"] = true });
        InstanceFixture.Rows(files, "groups", groups.ToArray());
    }
}
