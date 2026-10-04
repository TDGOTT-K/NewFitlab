using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;

namespace NEngine.Integration.Tests.NativeFitting.ChargeValidation;

internal static class ChargeStructureFixture
{
    internal static StaticDataFixture Files(int moduleGroup = 20, int chargeGroup = 30,
        int[]? defaults = null, int[]? extra = null, bool missingSizeDefinition = false)
    {
        defaults ??= [34]; extra ??= [];
        var files = InstanceFixture.Control();
        InstanceFixture.Rows(files, "groups", new[] { (1, 0), (10, 6), (moduleGroup, 7), (chargeGroup, 8), (100, 16) }
            .Select(p => new JsonObject { ["_key"] = p.Item1, ["categoryID"] = p.Item2,
                ["name"] = new JsonObject { ["en"] = "Control" }, ["published"] = true }).ToArray());
        InstanceFixture.Rows(files, "types", InstanceFixture.Type(1373, 1), InstanceFixture.Type(10, 10),
            InstanceFixture.Type(20, moduleGroup), InstanceFixture.Type(30, chargeGroup),
            InstanceFixture.Type(21, 20), InstanceFixture.Type(31, chargeGroup));
        // Type 21 is only used by default-group controls; special-group cases retain group20 too.
        if (moduleGroup != 20)
        {
            var groups = StaticDataFixture.Lines(files.Content[StaticDataFixture.MainPath("groups")])
                .Select(l => JsonNode.Parse(l)!.AsObject()).ToList();
            groups.Add(new JsonObject { ["_key"] = 20, ["categoryID"] = 7,
                ["name"] = new JsonObject { ["en"] = "Ordinary" }, ["published"] = true });
            InstanceFixture.Rows(files, "groups", groups.ToArray());
        }
        InstanceFixture.Rows(files, "dogmaUnits", new[] { 1, 115, 117 }
            .Select(id => new JsonObject { ["_key"] = id, ["name"] = "Unit" }).ToArray());
        var attributes = StaticDataFixture.Lines(files.Content[StaticDataFixture.MainPath("dogmaAttributes")])
            .Select(l => JsonNode.Parse(l)!.AsObject()).ToList();
        attributes.AddRange(new[] { 604, 605, 606, 609, 610 }.Select(id => InstanceFixture.Attribute(id, 115)));
        if (!missingSizeDefinition) attributes.Add(InstanceFixture.Attribute(128, 117));
        InstanceFixture.Rows(files, "dogmaAttributes", attributes.ToArray());
        var module = InstanceFixture.Dogma(20, (604, chargeGroup));
        if (!missingSizeDefinition) module["dogmaAttributes"]!.AsArray().Add(
            new JsonObject { ["attributeID"] = 128, ["value"] = 1 });
        module["dogmaEffects"] = new JsonArray(defaults.Select(id => Effect(id, true))
            .Concat(extra.Select(id => Effect(id, false))).ToArray());
        var other = InstanceFixture.Dogma(21, (604, chargeGroup));
        other["dogmaEffects"] = new JsonArray(Effect(101, true));
        InstanceFixture.Rows(files, "typeDogma", InstanceFixture.Dogma(1373,
                (192, 2), (1267, 10), (1277, 0.5), (458, 20000)), InstanceFixture.Dogma(10), module,
            missingSizeDefinition ? InstanceFixture.Dogma(30) : InstanceFixture.Dogma(30, (128, 1)),
            other, InstanceFixture.Dogma(31));
        InstanceFixture.Rows(files, "dogmaEffects", defaults.Concat(extra).Append(101).Distinct()
            .Select(id => EffectFixture.Effect(id, [], category: 0)).ToArray());
        return files;
    }

    internal static JsonNode Effect(int id, bool isDefault)
        => new JsonObject { ["effectID"] = id, ["isDefault"] = isDefault };
}
