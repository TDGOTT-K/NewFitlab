using System.Text.Json;
using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal static class EveOrdinaryWarpStabilizer
{
    internal static EveDeclarativeEffectError? Validate(EveFitInstancePlan plan, EveFitInstance module,
        EveTypeEffect reference, EveEffectMetadata effect)
    {
        var raw = effect.Record.Raw;
        if (!reference.IsDefault || module.CategoryId != 7 || module.GroupId != 315
            || !module.RequiredSkills.ContainsKey(3455) || module.Overheated
            || !Text(raw, "name", "warpCoreStabilizerActive") || !Number(raw, "_key", 8121)
            || !Number(raw, "effectCategoryID", 1) || !Number(raw, "durationAttributeID", 73)
            || !Number(raw, "dischargeAttributeID", 6)
            || new[] { "rangeChance", "electronicChance", "propulsionChance", "disallowAutoRepeat",
                "isAssistance", "isOffensive", "isWarpSafe" }.Any(key =>
                    !raw.TryGetProperty(key, out var flag) || flag.ValueKind != JsonValueKind.False)
            || new[] { "rangeAttributeID", "falloffAttributeID" }.Any(key => raw.TryGetProperty(key, out _))
            || effect.Modifiers.Count != 1 || !Modifier(effect.Modifiers[0].Raw))
            return new(EveDeclarativeFailure.Effect, "EVE_STABILIZER_METADATA", "effects[8121]", null,
                "Exact conventional self stabilizer metadata required.", effect.Record);

        foreach (var (attribute, unit) in new (int, int?)[] { (6, 114), (73, 101), (669, 101), (105, null) })
        {
            var definition = plan.Definitions.FirstOrDefault(d => d.Record.Id == attribute);
            module.Attributes.TryGetValue(attribute, out var value);
            var source = definition is null || definition.UnitId != unit
                ? definition?.Record ?? module.TypeSource : value?.Source ?? module.TypeSource;
            if (definition is null || definition.UnitId != unit || value is null || !double.IsFinite(value.Value))
                return Attribute(module, attribute, "Explicit source attribute and unit required.", source);
            if (attribute == 105)
            {
                if (value.Value is >= 0 or < -1000000000 || value.Value != Math.Truncate(value.Value))
                    return new(EveDeclarativeFailure.Source, "STABILIZER_STRENGTH", $"{module.Id}/{attribute}",
                        null, "Negative integral self stabilization required.", source);
            }
            else if (value.Value < 0 || attribute is 73 or 669 && value.Value == 0)
                return Attribute(module, attribute, "Positive duration/delay and nonnegative cost required.", source);
        }
        return null;
    }

    internal static List<EveDeclarativeEdge> Edges(EveFitInstance module)
        => [new(module.Id + ".8121", module.Id, 105, module.ShipId, 104, 2, false, 8121, "default")];

    private static EveDeclarativeEffectError Attribute(EveFitInstance module, int attribute, string detail,
        EveStaticRecord? source)
        => new(EveDeclarativeFailure.Source, "EVE_STABILIZER_ATTRIBUTE", $"{module.Id}/{attribute}",
            null, detail, source);

    // Frozen Wire.Hash compares the complete canonical five-field object, including extra-field rejection.
    private static bool Modifier(JsonElement raw)
        => raw.EnumerateObject().Count() == 5 && Text(raw, "domain", "shipID")
            && Text(raw, "func", "ItemModifier") && Number(raw, "modifyingAttributeID", 105)
            && Number(raw, "modifiedAttributeID", 104) && Number(raw, "operation", 2);

    private static bool Number(JsonElement value, string key, int expected)
        => value.TryGetProperty(key, out var field) && field.ValueKind == JsonValueKind.Number
            && field.TryGetInt32(out var number) && number == expected;

    private static bool Text(JsonElement value, string key, string expected)
        => value.TryGetProperty(key, out var field) && field.ValueKind == JsonValueKind.String
            && field.GetString() == expected;
}
