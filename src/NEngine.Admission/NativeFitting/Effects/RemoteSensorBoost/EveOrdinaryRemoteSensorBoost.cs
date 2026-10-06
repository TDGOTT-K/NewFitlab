using System.Text.Json;
using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal static class EveOrdinaryRemoteSensorBoost
{
    internal static EveDeclarativeEffectError? Validate(EveFitInstancePlan plan, EveFitInstance module,
        EveTypeEffect reference, EveEffectMetadata effect)
    {
        var raw = effect.Record.Raw;
        if (!reference.IsDefault || module.CategoryId != 7 || module.GroupId != 290
            || !module.RequiredSkills.ContainsKey(3433) || !Number(raw, "_key", 6427)
            || !Text(raw, "name", "remoteSensorBoostFalloff") || !Number(raw, "effectCategoryID", 2)
            || !Number(raw, "dischargeAttributeID", 6) || !Number(raw, "durationAttributeID", 73)
            || !Number(raw, "rangeAttributeID", 54) || !Number(raw, "falloffAttributeID", 2044)
            || !Number(raw, "distribution", 1)
            || !raw.TryGetProperty("isAssistance", out var assist) || assist.ValueKind != JsonValueKind.True
            || new[] { "rangeChance", "electronicChance", "propulsionChance", "isOffensive", "disallowAutoRepeat" }
                .Any(key => !raw.TryGetProperty(key, out var flag) || flag.ValueKind != JsonValueKind.False)
            || raw.TryGetProperty("resistanceAttributeID", out _)
            || raw.TryGetProperty("modifierInfo", out var modifiers)
                && (modifiers.ValueKind != JsonValueKind.Array || modifiers.GetArrayLength() != 0))
            return Metadata(effect);

        // Preserve the original final metadata operands and their short-circuit attribute errors.
        var error = Explicit(plan, module, 2138, 119, out var resistance);
        if (error is not null) return error;
        if (resistance != 2135) return Metadata(effect);
        error = Explicit(plan, module, 1798, 137, out var immunity);
        if (error is not null) return error;
        if (immunity != 1) return Metadata(effect);
        foreach (var attribute in new[] { 309, 566, 1030, 1028, 1029, 1027 })
        {
            error = Explicit(plan, module, attribute, 105, out _);
            if (error is not null) return error;
        }
        foreach (var (attribute, unit) in new[] { (6, 114), (73, 101), (54, 1), (2044, 1) })
        {
            error = Explicit(plan, module, attribute, unit, out var value);
            if (error is not null) return error;
            if (value < 0)
                return new(EveDeclarativeFailure.Source, "EVE_SENSOR_BOOST_VALUE", $"{module.Id}/{attribute}",
                    null, "Negative sensor boost activation input.", module.Attributes[attribute].Source);
        }
        return null;
    }

    private static EveDeclarativeEffectError? Explicit(EveFitInstancePlan plan, EveFitInstance module,
        int attribute, int unit, out double value)
    {
        var definition = plan.Definitions.FirstOrDefault(d => d.Record.Id == attribute);
        module.Attributes.TryGetValue(attribute, out var input);
        value = input?.Value ?? double.NaN;
        return definition is not null && definition.UnitId == unit && double.IsFinite(value) ? null
            : new(EveDeclarativeFailure.Source, "EVE_SENSOR_BOOST_ATTRIBUTE", $"{module.Id}/{attribute}", null,
                $"Explicit sensor boost attribute required: {module.Id}/{attribute}",
                definition is null || definition.UnitId != unit ? definition?.Record ?? module.TypeSource
                    : input?.Source ?? module.TypeSource);
    }

    private static EveDeclarativeEffectError Metadata(EveEffectMetadata effect)
        => new(EveDeclarativeFailure.Effect, "EVE_SENSOR_BOOST_METADATA", "effects[6427]", null,
            "Remote sensor source metadata differs from admitted rules.", effect.Record);

    private static bool Number(JsonElement value, string key, int expected)
        => value.TryGetProperty(key, out var field) && field.ValueKind == JsonValueKind.Number
            && field.TryGetInt32(out var number) && number == expected;

    private static bool Text(JsonElement value, string key, string expected)
        => value.TryGetProperty(key, out var field) && field.ValueKind == JsonValueKind.String
            && field.GetString() == expected;
}
