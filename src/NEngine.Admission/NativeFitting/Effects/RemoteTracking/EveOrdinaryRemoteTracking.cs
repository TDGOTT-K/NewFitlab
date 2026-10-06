using System.Text.Json;
using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal static class EveOrdinaryRemoteTracking
{
    internal static EveDeclarativeEffectError? Validate(EveFitInstancePlan plan, EveFitInstance module,
        EveTypeEffect reference, EveEffectMetadata effect)
    {
        var raw = effect.Record.Raw;
        if (module.CategoryId != 7 || !reference.IsDefault || raw.TryGetProperty("modifierInfo", out _))
            return Metadata(effect, "STATIC_UTILITY_EFFECT",
                "A default module operation without static modifier metadata is required.");
        if (module.GroupId != 209 || !module.RequiredSkills.ContainsKey(3433) || !Number(raw, "_key", 6428))
            return TrackingMetadata(effect);
        if (!raw.TryGetProperty("name", out var name)
            || name.ValueKind is not (JsonValueKind.String or JsonValueKind.Null))
            return Metadata(effect, "STATIC_UTILITY_METADATA", "Incomplete or malformed utility effect metadata.");
        if (name.GetString() != "shipModuleRemoteTrackingComputer" || !Number(raw, "effectCategoryID", 2)
            || !Number(raw, "dischargeAttributeID", 6) || !Number(raw, "durationAttributeID", 73)
            || !Number(raw, "rangeAttributeID", 54) || !Number(raw, "falloffAttributeID", 2044)
            || !Number(raw, "distribution", 1) || !Number(raw, "resistanceAttributeID", 2135)
            || !raw.TryGetProperty("isAssistance", out var assist) || assist.ValueKind != JsonValueKind.True
            || new[] { "rangeChance", "electronicChance", "propulsionChance", "isOffensive", "isWarpSafe",
                "disallowAutoRepeat" }.Any(key => !raw.TryGetProperty(key, out var flag)
                    || flag.ValueKind != JsonValueKind.False)
            || raw.TryGetProperty("modifierInfo", out _) || raw.TryGetProperty("fittingUsageChanceAttributeID", out _))
            return TrackingMetadata(effect);

        foreach (var (attribute, unit) in new[]
            { (6, 114), (73, 101), (54, 1), (2044, 1), (349, 105), (351, 105), (767, 105) })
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

    private static EveDeclarativeEffectError TrackingMetadata(EveEffectMetadata effect)
        => Metadata(effect, "STATIC_REMOTE_TRACKING_METADATA",
            "Remote tracking group, skill or complete activation signature differs from verified source.");

    private static EveDeclarativeEffectError Metadata(EveEffectMetadata effect, string code, string detail)
        => new(EveDeclarativeFailure.Effect, code, $"effects[{effect.Record.Id}]", null, detail, effect.Record);

    private static EveDeclarativeEffectError Attribute(EveFitInstance module, int attribute, EveStaticRecord? source)
        => new(EveDeclarativeFailure.Source, "STATIC_REMOTE_TRACKING_ATTRIBUTE", $"{module.Id}/{attribute}", null,
            $"Explicit finite remote tracking source parameter with correct unit required: {module.Id}/{attribute}",
            source);

    private static bool Number(JsonElement value, string key, int expected)
        => value.TryGetProperty(key, out var field) && field.ValueKind == JsonValueKind.Number
            && field.TryGetInt32(out var number) && number == expected;
}
