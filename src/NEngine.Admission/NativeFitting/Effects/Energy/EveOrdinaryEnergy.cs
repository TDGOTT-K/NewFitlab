using System.Text.Json;
using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal static class EveOrdinaryEnergy
{
    // Dispatch selects only the frozen transmitter, neutralizer and NOS effects6184/6187/6197.
    internal static EveDeclarativeEffectError? Validate(EveFitInstancePlan plan, EveFitInstance module,
        EveTypeEffect reference, EveEffectMetadata effect)
    {
        var (group, amount, unit, resistance, name) = effect.Record.Id switch
        {
            6184 => (67, 90, 120, 2116, "shipModuleRemoteCapacitorTransmitter"),
            6187 => (71, 97, 114, 2045, "energyNeutralizerFalloff"),
            _ => (68, 90, 120, 2045, "energyNosferatuFalloff")
        };
        var transmit = effect.Record.Id == 6184;
        var raw = effect.Record.Raw;
        if (!reference.IsDefault || module.CategoryId != 7 || module.GroupId != group
            || !module.RequiredSkills.ContainsKey(3423) || !Text(raw, "name", name)
            || !Number(raw, "effectCategoryID", 2) || !Number(raw, "durationAttributeID", 73)
            || !Number(raw, "dischargeAttributeID", 6) || !Number(raw, "rangeAttributeID", 54)
            || !Number(raw, "falloffAttributeID", 2044) || !Number(raw, "resistanceAttributeID", resistance)
            || !Flag(raw, "isAssistance", transmit) || !Flag(raw, "isOffensive", !transmit)
            || new[] { "rangeChance", "electronicChance", "propulsionChance", "disallowAutoRepeat" }
                .Any(key => !Flag(raw, key, false))
            || raw.TryGetProperty("modifierInfo", out var modifiers)
                && (modifiers.ValueKind != JsonValueKind.Array || modifiers.GetArrayLength() != 0)
            || raw.TryGetProperty("fittingUsageChanceAttributeID", out _))
            return new(EveDeclarativeFailure.Effect, "EVE_ENERGY_METADATA", $"effects[{effect.Record.Id}]",
                null, "Energy effect differs from the admitted source binding.", effect.Record);

        foreach (var (attribute, expectedUnit, positive) in new[]
            { (amount, unit, true), (73, 101, true), (6, 114, false), (54, 1, false), (2044, 1, false) })
        {
            var definition = plan.Definitions.FirstOrDefault(d => d.Record.Id == attribute);
            if (definition?.UnitId != expectedUnit)
                return Error(module, attribute, "EVE_ENERGY_ATTRIBUTE", "Invalid energy attribute unit.",
                    definition?.Record ?? module.TypeSource);
            module.Attributes.TryGetValue(attribute, out var input);
            // Frozen small transmitters omit falloff; only the official zero default is admitted.
            var value = input?.Value ?? (attribute == 2044 && definition.DefaultValue == 0 ? 0 : double.NaN);
            if (!double.IsFinite(value) || (positive ? value <= 0 : value < 0))
                return Error(module, attribute, "EVE_ENERGY_ATTRIBUTE",
                    $"Missing or invalid energy input: {module.Id}/{attribute}", input?.Source ?? module.TypeSource);
        }
        if (effect.Record.Id != 6187)
        {
            module.Attributes.TryGetValue(2138, out var input);
            var definition = plan.Definitions.FirstOrDefault(d => d.Record.Id == 2138);
            if (input?.Value != resistance || definition?.UnitId != 119)
                return Error(module, 2138, "EVE_ENERGY_RESISTANCE",
                    "Energy module must name its admitted target resistance.",
                    input?.Value != resistance ? input?.Source ?? module.TypeSource
                        : definition?.Record ?? module.TypeSource);
        }
        var target = plan.Definitions.FirstOrDefault(d => d.Record.Id == resistance);
        return target?.UnitId == 108 ? null : Error(module, resistance, "EVE_ENERGY_RESISTANCE",
            "Invalid target resistance definition.", target?.Record ?? module.TypeSource);
    }

    private static EveDeclarativeEffectError Error(EveFitInstance module, int attribute, string code,
        string detail, EveStaticRecord? source)
        => new(EveDeclarativeFailure.Source, code, $"{module.Id}/{attribute}", null, detail, source);

    private static bool Number(JsonElement value, string key, int expected)
        => value.TryGetProperty(key, out var field) && field.ValueKind == JsonValueKind.Number
            && field.TryGetInt32(out var number) && number == expected;

    private static bool Text(JsonElement value, string key, string expected)
        => value.TryGetProperty(key, out var field) && field.ValueKind == JsonValueKind.String
            && field.GetString() == expected;

    private static bool Flag(JsonElement value, string key, bool expected)
        => value.TryGetProperty(key, out var field)
            && field.ValueKind == (expected ? JsonValueKind.True : JsonValueKind.False);
}
