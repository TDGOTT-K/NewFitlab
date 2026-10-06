using System.Text.Json;
using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal static class EveOrdinaryEcm
{
    internal static EveDeclarativeEffectError? Validate(EveFitInstancePlan plan, EveFitInstance module,
        EveTypeEffect reference, EveEffectMetadata effect)
    {
        var raw = effect.Record.Raw;
        if (!reference.IsDefault || module.CategoryId != 7 || module.GroupId != 201
            || !module.RequiredSkills.ContainsKey(3427) || !Number(raw, "_key", 6470)
            || !Text(raw, "name", "remoteECMFalloff") || !Number(raw, "effectCategoryID", 2)
            || !Number(raw, "dischargeAttributeID", 6) || !Number(raw, "durationAttributeID", 73)
            || !Number(raw, "rangeAttributeID", 54) || !Number(raw, "falloffAttributeID", 2044)
            || !Number(raw, "distribution", 1) || !Number(raw, "resistanceAttributeID", 2253)
            || !raw.TryGetProperty("isOffensive", out var offensive) || offensive.ValueKind != JsonValueKind.True
            || new[] { "rangeChance", "electronicChance", "propulsionChance", "isAssistance", "disallowAutoRepeat" }
                .Any(key => !raw.TryGetProperty(key, out var flag) || flag.ValueKind != JsonValueKind.False)
            || raw.TryGetProperty("modifierInfo", out var modifiers)
                && (modifiers.ValueKind != JsonValueKind.Array || modifiers.GetArrayLength() != 0))
            return Metadata(effect);

        // Frozen Explicit(2138) is the final metadata operand: its own attribute failure wins here only.
        var error = Explicit(plan, module, 2138, 119, out var resistance);
        if (error is not null) return error;
        if (resistance != 2253) return Metadata(effect);
        foreach (var attribute in new[] { 238, 239, 240, 241 })
        {
            error = Explicit(plan, module, attribute, null, out var strength);
            if (error is not null) return error;
            if (strength < 0) return Value(module, attribute, "Negative ECM strength.");
        }
        foreach (var (attribute, unit) in new[] { (6, 114), (73, 101), (54, 1), (2044, 1) })
        {
            error = Explicit(plan, module, attribute, unit, out var value);
            if (error is not null) return error;
            if (value < 0) return Value(module, attribute, "Negative ECM activation input.");
        }
        return null;
    }

    private static EveDeclarativeEffectError? Explicit(EveFitInstancePlan plan, EveFitInstance module,
        int attribute, int? unit, out double value)
    {
        var definition = plan.Definitions.FirstOrDefault(d => d.Record.Id == attribute);
        module.Attributes.TryGetValue(attribute, out var input);
        value = input?.Value ?? double.NaN;
        return definition is not null && definition.UnitId == unit && double.IsFinite(value) ? null
            : new(EveDeclarativeFailure.Source, "EVE_ECM_ATTRIBUTE", $"{module.Id}/{attribute}", null,
                $"Explicit ECM attribute required: {module.Id}/{attribute}",
                definition is null || definition.UnitId != unit ? definition?.Record ?? module.TypeSource
                    : input?.Source ?? module.TypeSource);
    }

    private static EveDeclarativeEffectError Metadata(EveEffectMetadata effect)
        => new(EveDeclarativeFailure.Effect, "EVE_ECM_METADATA", "effects[6470]", null,
            "ECM source metadata differs from admitted rules.", effect.Record);

    private static EveDeclarativeEffectError Value(EveFitInstance module, int attribute, string detail)
        => new(EveDeclarativeFailure.Source, "EVE_ECM_VALUE", $"{module.Id}/{attribute}", null,
            detail, module.Attributes[attribute].Source);

    private static bool Number(JsonElement value, string key, int expected)
        => value.TryGetProperty(key, out var field) && field.ValueKind == JsonValueKind.Number
            && field.TryGetInt32(out var number) && number == expected;

    private static bool Text(JsonElement value, string key, string expected)
        => value.TryGetProperty(key, out var field) && field.ValueKind == JsonValueKind.String
            && field.GetString() == expected;
}
