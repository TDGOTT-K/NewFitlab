using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;

namespace NEngine.Integration.Tests.NativeFitting.PilotMissileDamage;

internal static class PilotDamageFixture
{
    internal static StaticDataFixture Files(double? scalar = 1, bool upgrades = false)
    {
        var files = ApplicationFixture.Files(101, 1, []);
        ApplicationFixture.AddEffect(files, 763, 4, upgrades
            ? [EffectFixture.Modifier("charID", "ItemModifier", 2, 547, 212)] : []);
        var attributes = ApplicationFixture.Rows(files, "dogmaAttributes");
        var scalarAttribute = InstanceFixture.Attribute(212);
        if (scalar.HasValue) scalarAttribute["defaultValue"] = scalar.Value;
        attributes.Add(scalarAttribute);
        foreach (var id in new[] { 114, 116, 117, 118 })
            attributes.Single(a => a["_key"]!.GetValue<int>() == id)["defaultValue"] = 10;
        InstanceFixture.Rows(files, "dogmaAttributes", attributes.ToArray());
        if (upgrades)
        {
            var types = ApplicationFixture.Rows(files, "types");
            types.Add(InstanceFixture.Type(21, 20));
            InstanceFixture.Rows(files, "types", types.ToArray());
            var dogma = ApplicationFixture.Rows(files, "typeDogma");
            dogma.Add(InstanceFixture.Dogma(21, (547, 2)));
            InstanceFixture.Rows(files, "typeDogma", dogma.ToArray());
            ApplicationFixture.SetEffects(files, 21, (763, false));
        }
        return files;
    }

    internal static JsonObject Request(bool upgrades = false)
    {
        var request = EffectFixture.Request();
        request["items"]![0]!["online"] = true;
        if (upgrades)
            foreach (var id in new[] { "upgrade2", "upgrade10" })
                request["items"]!.AsArray().Add(new JsonObject { ["id"] = id, ["typeId"] = 21 });
        return request;
    }
}
