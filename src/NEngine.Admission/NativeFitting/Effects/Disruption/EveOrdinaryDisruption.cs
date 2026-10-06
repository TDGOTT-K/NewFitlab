using System.Text.Json;
using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal static class EveOrdinaryDisruption
{
    internal static EveDeclarativeEffectError? Validate(EveFitInstancePlan plan, EveFitInstance module,
        EveTypeEffect reference, EveEffectMetadata effect)
    {
        var id = effect.Record.Id;
        var damp = id == 6422;
        var raw = effect.Record.Raw;
        var name = damp ? "remoteSensorDampFalloff"
            : id == 6424 ? "shipModuleTrackingDisruptor" : "shipModuleGuidanceDisruptor";
        if (!reference.IsDefault || module.CategoryId != 7 || module.GroupId != (damp ? 208 : 291)
            || !module.RequiredSkills.ContainsKey(damp ? 3433 : 3434) || !Text(raw, "name", name)
            || !Number(raw, "effectCategoryID", 2) || !Number(raw, "durationAttributeID", 73)
            || !Number(raw, "dischargeAttributeID", 6) || !Number(raw, "rangeAttributeID", 54)
            || !Number(raw, "falloffAttributeID", 2044) || !Number(raw, "distribution", 1))
            return Metadata(effect);

        // Frozen dampener's Explicit(2138) precedes the remaining metadata flags and modifier checks.
        if (damp)
        {
            if (raw.TryGetProperty("resistanceAttributeID", out _)) return Metadata(effect);
            var error = Explicit(plan, module, 2138, 119, out var resistance);
            if (error is not null) return error;
            if (resistance != 2112) return Metadata(effect);
        }
        else if (!Number(raw, "resistanceAttributeID", 2113)) return Metadata(effect);
        if (new[] { "rangeChance", "electronicChance", "propulsionChance", "isAssistance", "disallowAutoRepeat" }
                .Any(key => !raw.TryGetProperty(key, out var flag) || flag.ValueKind != JsonValueKind.False)
            || !raw.TryGetProperty("isOffensive", out var offensive) || offensive.ValueKind != JsonValueKind.True
            || raw.TryGetProperty("modifierInfo", out var modifiers)
                && (modifiers.ValueKind != JsonValueKind.Array || modifiers.GetArrayLength() != 0))
            return Metadata(effect);

        var channels = damp ? new[] { (309, 105), (566, 105) }
            : id == 6424 ? new[] { (767, 105), (351, 105), (349, 105) }
            : new[] { (547, 105), (596, 121), (847, 105), (848, 105) };
        foreach (var (attribute, unit) in channels)
        {
            var error = Explicit(plan, module, attribute, unit, out _);
            if (error is not null) return error;
        }
        foreach (var (attribute, unit, positive) in new[]
            { (6, 114, false), (73, 101, true), (54, 1, false), (2044, 1, false) })
        {
            var error = Explicit(plan, module, attribute, unit, out var value);
            if (error is not null) return error;
            if (positive ? value <= 0 : value < 0)
                return new(EveDeclarativeFailure.Source, "EVE_DISRUPTION_VALUE", $"{module.Id}/{attribute}",
                    null, "Invalid activation or range input.", module.Attributes[attribute].Source);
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
            : new(EveDeclarativeFailure.Source, "EVE_DISRUPTION_ATTRIBUTE", $"{module.Id}/{attribute}", null,
                $"Explicit attribute with admitted unit required: {module.Id}/{attribute}",
                definition is null || definition.UnitId != unit ? definition?.Record ?? module.TypeSource
                    : input?.Source ?? module.TypeSource);
    }

    private static EveDeclarativeEffectError Metadata(EveEffectMetadata effect)
        => new(EveDeclarativeFailure.Effect, "EVE_DISRUPTION_METADATA", $"effects[{effect.Record.Id}]", null,
            "Disruption metadata differs from admitted source rules.", effect.Record);

    private static bool Number(JsonElement value, string key, int expected)
        => value.TryGetProperty(key, out var field) && field.ValueKind == JsonValueKind.Number
            && field.TryGetInt32(out var number) && number == expected;

    private static bool Text(JsonElement value, string key, string expected)
        => value.TryGetProperty(key, out var field) && field.ValueKind == JsonValueKind.String
            && field.GetString() == expected;
}
