using System.Text.Json;
using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal static class EveOrdinaryBurstJammers
{
    internal static EveDeclarativeEffectError? Validate(EveFitInstancePlan plan, EveFitInstance module,
        EveTypeEffect reference, EveEffectMetadata effect)
    {
        var raw = effect.Record.Raw;
        if (module.CategoryId != 7 || !reference.IsDefault || raw.TryGetProperty("modifierInfo", out _))
            return Metadata(effect, "STATIC_UTILITY_EFFECT",
                "A default module operation without static modifier metadata is required.");
        if (module.GroupId != 80 || !module.RequiredSkills.ContainsKey(3427) || !Number(raw, "_key", 6714))
            return BurstMetadata(effect);
        if (!raw.TryGetProperty("name", out var name)
            || name.ValueKind is not (JsonValueKind.String or JsonValueKind.Null)) return Malformed(effect);
        if (name.GetString() != "ECMBurstJammer" || !Number(raw, "effectCategoryID", 1)
            || !Number(raw, "durationAttributeID", 73) || !Number(raw, "dischargeAttributeID", 6)
            || !Number(raw, "rangeAttributeID", 142) || !Number(raw, "resistanceAttributeID", 2253))
            return BurstMetadata(effect);
        // The frozen direct GetProperty read faults only when this key is missing, not for a wrong kind.
        if (!raw.TryGetProperty("isOffensive", out var offensive)) return Malformed(effect);
        if (offensive.ValueKind != JsonValueKind.True
            || new[] { "rangeChance", "electronicChance", "propulsionChance", "isAssistance", "isWarpSafe",
                "disallowAutoRepeat" }.Any(key => !raw.TryGetProperty(key, out var flag)
                    || flag.ValueKind != JsonValueKind.False)
            || new[] { "modifierInfo", "falloffAttributeID", "distribution", "fittingUsageChanceAttributeID" }
                .Any(key => raw.TryGetProperty(key, out _)))
            return BurstMetadata(effect);

        foreach (var (attribute, unit) in new (int, int?)[]
            { (6, 114), (73, 101), (142, 1), (238, null), (239, null), (240, null), (241, null) })
        {
            module.Attributes.TryGetValue(attribute, out var input);
            if (input is null || input.Origin == "declared_dogma_default" || !double.IsFinite(input.Value)
                || input.Value < 0 || attribute == 73 && input.Value == 0)
                return Attribute(module, attribute, input?.Source ?? module.TypeSource);
            var definition = plan.Definitions.FirstOrDefault(d => d.Record.Id == attribute);
            if (definition is null || definition.UnitId != unit)
                return Attribute(module, attribute, definition?.Record ?? module.TypeSource);
        }
        return null;
    }

    private static EveDeclarativeEffectError BurstMetadata(EveEffectMetadata effect)
        => Metadata(effect, "STATIC_BURST_JAMMER_METADATA",
            "Reviewed burst jammer group, skill and source activation signature required.");

    private static EveDeclarativeEffectError Malformed(EveEffectMetadata effect)
        => Metadata(effect, "STATIC_UTILITY_METADATA", "Incomplete or malformed utility effect metadata.");

    private static EveDeclarativeEffectError Metadata(EveEffectMetadata effect, string code, string detail)
        => new(EveDeclarativeFailure.Effect, code, $"effects[{effect.Record.Id}]", null, detail, effect.Record);

    private static EveDeclarativeEffectError Attribute(EveFitInstance module, int attribute, EveStaticRecord? source)
        => new(EveDeclarativeFailure.Source, "STATIC_BURST_JAMMER_ATTRIBUTE", $"{module.Id}/{attribute}", null,
            $"Explicit dimensioned source parameter required: {module.Id}/{attribute}", source);

    private static bool Number(JsonElement value, string key, int expected)
        => value.TryGetProperty(key, out var field) && field.ValueKind == JsonValueKind.Number
            && field.TryGetInt32(out var number) && number == expected;
}
