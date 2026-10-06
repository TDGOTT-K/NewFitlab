using System.Text.Json;
using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal static class EveOrdinaryWarpDisruption
{
    internal static EveDeclarativeEffectError? Validate(EveFitInstancePlan plan, AdmittedEveStaticData data,
        EveFitInstance module, EveTypeEffect reference, EveEffectMetadata effect)
    {
        var id = effect.Record.Id;
        var raw = effect.Record.Raw;
        var civilianZero = false;
        if (id == 39 && module.RequiredSkills.Count == 0)
        {
            var error = Explicit(plan, module, 105, null, out var strength);
            if (error is not null) return error;
            civilianZero = strength == 0;
        }
        if (!reference.IsDefault || module.CategoryId != 7 || module.GroupId != 52
            || !module.RequiredSkills.ContainsKey(3435) && !civilianZero
            || !Text(raw, "name", id == 39 ? "warpDisrupt" : "warpScrambleBlockMWDWithNPCEffect")
            || !Number(raw, "effectCategoryID", 2) || !Number(raw, "durationAttributeID", 73)
            || !Number(raw, "dischargeAttributeID", 6) || !Number(raw, "rangeAttributeID", 54)
            || !Number(raw, "distribution", 1)
            || new[] { "rangeChance", "electronicChance", "propulsionChance", "disallowAutoRepeat",
                "isAssistance", "isWarpSafe" }.Any(key => !raw.TryGetProperty(key, out var flag)
                    || flag.ValueKind != JsonValueKind.False)
            || !raw.TryGetProperty("isOffensive", out var offensive) || offensive.ValueKind != JsonValueKind.True
            || new[] { "falloffAttributeID", "resistanceAttributeID", "fittingUsageChanceAttributeID" }
                .Any(key => raw.TryGetProperty(key, out _))
            || !Rules(raw, id))
            return new(EveDeclarativeFailure.Effect, "EVE_WARP_METADATA", $"effects[{id}]", null,
                "Warp disruption activation or complete target modifier set differs from admitted metadata.",
                effect.Record);

        if (id == 5934)
            foreach (var stopped in new[] { 6441, 6442 })
            {
                // Core metadata admission already requires every declared modifier.effectID reference.
                var source = data.Effects.Single(e => e.Record.Id == stopped).Record;
                var stop = source.Raw;
                var name = stopped == 6441 ? "fighterAbilityMicroWarpDrive" : "fighterAbilityMicroJumpDrive";
                if (!Text(stop, "name", name)
                    || !Number(stop, "effectCategoryID", 1)
                    || !Number(stop, "durationAttributeID", stopped == 6441 ? 2157 : 2155)
                    || (stopped == 6441 ? stop.TryGetProperty("rangeAttributeID", out _)
                        : !Number(stop, "rangeAttributeID", 2154)))
                    return new(EveDeclarativeFailure.Effect, "EVE_WARP_STOP_EFFECT", $"effects[{stopped}]", null,
                        "Referenced fighter propulsion effect identity or timing metadata differs.", source);
            }
        foreach (var (attribute, unit) in new (int, int?)[] { (6, 114), (73, 101), (54, 1), (105, null) })
        {
            var error = Explicit(plan, module, attribute, unit, out var value);
            if (error is not null) return error;
            if (value < 0 || (attribute == 73 || attribute == 105 && id == 5934) && value == 0)
                return Value(module, attribute,
                    "Positive duration/scrambler strength and nonnegative disruptor strength/cost/range required.");
        }
        var integral = Whole(module, 105, module.Attributes[105].Value, id == 39);
        if (integral is not null) return integral;
        if (id == 5934)
        {
            var error = Explicit(plan, module, 1350, null, out var block);
            if (error is not null) return error;
            integral = Whole(module, 1350, block, false);
            if (integral is not null) return integral;
            error = Explicit(plan, module, 1470, 104, out var velocity);
            if (error is not null) return error;
            if (velocity != 1)
                return Value(module, 1470, "Only the pinned target velocity reset to one is admitted.");
        }
        return null;
    }

    // Complete canonical modifier objects: fixed fields, values and order; no execution is bound here.
    private static bool Rules(JsonElement raw, int effect)
    {
        if (!raw.TryGetProperty("modifierInfo", out var modifiers) || modifiers.ValueKind != JsonValueKind.Array
            || modifiers.GetArrayLength() != (effect == 39 ? 1 : 5)
            || !Item(modifiers[0], 105, 104, 2)) return false;
        if (effect == 39) return true;
        var skill = modifiers[1];
        return skill.EnumerateObject().Count() == 6 && Text(skill, "domain", "targetID")
            && Text(skill, "func", "LocationRequiredSkillModifier") && Number(skill, "modifyingAttributeID", 1350)
            && Number(skill, "modifiedAttributeID", 1349) && Number(skill, "operation", 2)
            && Number(skill, "skillTypeID", 3454) && Item(modifiers[2], 1470, 1470, 7)
            && Stop(modifiers[3], 6441) && Stop(modifiers[4], 6442);
    }

    private static bool Item(JsonElement raw, int source, int target, int operation)
        => raw.EnumerateObject().Count() == 5 && Text(raw, "domain", "targetID")
            && Text(raw, "func", "ItemModifier") && Number(raw, "modifyingAttributeID", source)
            && Number(raw, "modifiedAttributeID", target) && Number(raw, "operation", operation);

    private static bool Stop(JsonElement raw, int effect)
        => raw.EnumerateObject().Count() == 3 && Text(raw, "domain", "target")
            && Text(raw, "func", "EffectStopper") && Number(raw, "effectID", effect);

    private static EveDeclarativeEffectError? Explicit(EveFitInstancePlan plan, EveFitInstance module,
        int attribute, int? unit, out double value)
    {
        var definition = plan.Definitions.FirstOrDefault(d => d.Record.Id == attribute);
        module.Attributes.TryGetValue(attribute, out var input);
        value = input?.Value ?? double.NaN;
        return definition is not null && definition.UnitId == unit && input is not null
            && input.Origin != "declared_dogma_default" && double.IsFinite(value) ? null
            : new(EveDeclarativeFailure.Source, "EVE_WARP_ATTRIBUTE", $"{module.Id}/{attribute}", null,
                $"Explicit source attribute with admitted unit required: {module.Id}/{attribute}",
                definition is null || definition.UnitId != unit ? definition?.Record ?? module.TypeSource
                    : input?.Source ?? module.TypeSource);
    }

    private static EveDeclarativeEffectError? Whole(EveFitInstance module, int attribute, double value, bool zero)
        => value < (zero ? 0 : 1) || value > 1000000000 || value != Math.Truncate(value)
            ? new(EveDeclarativeFailure.Source, "EVE_WARP_STRENGTH", $"{module.Id}/{attribute}", null,
                "Explicit bounded integral strength required; only disruptor source strength may be zero.",
                module.Attributes[attribute].Source) : null;

    private static EveDeclarativeEffectError Value(EveFitInstance module, int attribute, string detail)
        => new(EveDeclarativeFailure.Source, "EVE_WARP_VALUE", $"{module.Id}/{attribute}", null,
            detail, module.Attributes[attribute].Source);

    private static bool Number(JsonElement value, string key, int expected)
        => value.TryGetProperty(key, out var field) && field.ValueKind == JsonValueKind.Number
            && field.TryGetInt32(out var number) && number == expected;

    private static bool Text(JsonElement value, string key, string expected)
        => value.TryGetProperty(key, out var field) && field.ValueKind == JsonValueKind.String
            && field.GetString() == expected;
}
