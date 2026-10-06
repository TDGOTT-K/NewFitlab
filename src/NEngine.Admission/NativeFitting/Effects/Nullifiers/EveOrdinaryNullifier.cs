using System.Text.Json;
using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal static class EveOrdinaryNullifier
{
    internal static EveDeclarativeEffectError? Validate(EveFitInstancePlan plan, EveFitInstance module,
        EveTypeEffect reference, EveEffectMetadata effect)
    {
        var raw = effect.Record.Raw;
        if (!reference.IsDefault || module.CategoryId != 7 || module.GroupId != 4117
            || !module.RequiredSkills.ContainsKey(3455) || module.Overheated
            || !Text(raw, "name", "interdictionNullifierBonus") || !Number(raw, "_key", 8117)
            || !Number(raw, "effectCategoryID", 1) || !Number(raw, "durationAttributeID", 3115)
            || !Number(raw, "dischargeAttributeID", 6)
            || new[] { "rangeChance", "electronicChance", "propulsionChance", "disallowAutoRepeat",
                "isAssistance", "isOffensive" }.Any(key => !raw.TryGetProperty(key, out var flag)
                    || flag.ValueKind != JsonValueKind.False)
            || !raw.TryGetProperty("isWarpSafe", out var safe) || safe.ValueKind != JsonValueKind.True
            || new[] { "rangeAttributeID", "falloffAttributeID" }.Any(key => raw.TryGetProperty(key, out _))
            || effect.Modifiers.Count != 1 || !Modifier(effect.Modifiers[0].Raw))
            return new(EveDeclarativeFailure.Effect, "NULLIFIER_METADATA", "effects[8117]", null,
                "Exact conventional nullifier source metadata required.", effect.Record);

        foreach (var (attribute, unit) in new (int, int?)[] { (6, 114), (3115, 101), (669, 101), (3120, null) })
        {
            var definition = plan.Definitions.FirstOrDefault(d => d.Record.Id == attribute);
            module.Attributes.TryGetValue(attribute, out var value);
            if (definition is null || definition.UnitId != unit || value is null
                || !double.IsFinite(value.Value) || value.Value < 0
                || attribute is 3115 or 669 && value.Value <= 0 || attribute == 3120 && value.Value != 1)
                return new(EveDeclarativeFailure.Source, "NULLIFIER_ATTRIBUTE", $"{module.Id}/{attribute}", null,
                    "Explicit bounded duration, delay, cost and unit immunity bonus required.",
                    definition is null || definition.UnitId != unit ? definition?.Record ?? module.TypeSource
                        : value?.Source ?? module.TypeSource);
        }

        var ship = plan.Instances.Single(i => i.Id == module.ShipId);
        var allowed = false;
        foreach (var (attribute, value) in module.Attributes)
        {
            var definition = plan.Definitions.Single(d => d.Record.Id == attribute);
            var group = definition.Name.StartsWith("canFitShipGroup", StringComparison.Ordinal);
            var type = definition.Name.StartsWith("canFitShipType", StringComparison.Ordinal);
            if (!group && !type) continue;
            if (definition.UnitId != (group ? 115 : 116) || !double.IsFinite(value.Value)
                || value.Value <= 0 || value.Value > int.MaxValue || value.Value != Math.Truncate(value.Value))
                return new(EveDeclarativeFailure.Source, "NULLIFIER_HULL", $"{module.Id}/{attribute}", null,
                    "Explicit typed group/type fitting restrictions required.", definition.Record);
            if (value.Value == (group ? ship.GroupId : ship.TypeId)) allowed = true;
        }
        return allowed ? null : new(EveDeclarativeFailure.Source, "NULLIFIER_HULL", module.Id, null,
            "Hull does not match the official nullifier group or type restriction.", module.TypeSource);
    }

    internal static List<EveDeclarativeEdge> Edges(EveFitInstance module)
        => [new(module.Id + ".8117", module.Id, 3120, module.ShipId, 1538, -1, false, 8117, "default")];

    // Frozen canonical hashing compares the entire object, including extra-field rejection.
    private static bool Modifier(JsonElement raw)
        => raw.EnumerateObject().Count() == 5 && Text(raw, "domain", "shipID")
            && Text(raw, "func", "ItemModifier") && Number(raw, "modifyingAttributeID", 3120)
            && Number(raw, "modifiedAttributeID", 1538) && Number(raw, "operation", -1);

    private static bool Number(JsonElement value, string key, int expected)
        => value.TryGetProperty(key, out var field) && field.ValueKind == JsonValueKind.Number
            && field.TryGetInt32(out var number) && number == expected;

    private static bool Text(JsonElement value, string key, string expected)
        => value.TryGetProperty(key, out var field) && field.ValueKind == JsonValueKind.String
            && field.GetString() == expected;
}
