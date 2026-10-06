using System.Text.Json;
using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal static class EveOrdinaryTargetingUtilities
{
    // These source parameters do not bind target acquisition or tractor displacement.
    internal static EveDeclarativeEffectError? Validate(EveFitInstancePlan plan, EveFitInstance module,
        EveTypeEffect reference, EveEffectMetadata effect)
    {
        var id = effect.Record.Id;
        var raw = effect.Record.Raw;
        if (module.CategoryId != 7 || !reference.IsDefault || raw.TryGetProperty("modifierInfo", out _))
            return Metadata(effect, "STATIC_UTILITY_EFFECT",
                "A default module operation without static modifier metadata is required.");
        var group = id switch { 54 => 82, 55 => 96, _ => 650 };
        var expected = id switch { 54 => "targetPassively", 55 => "targetHostiles", _ => "tractorBeamCan" };
        if (module.GroupId != group) return UtilityMetadata(effect);
        // Preserve the frozen utility wrapper's translation of GetProperty/GetString faults.
        if (!raw.TryGetProperty("name", out var name)
            || name.ValueKind is not (JsonValueKind.String or JsonValueKind.Null))
            return Metadata(effect, "STATIC_UTILITY_METADATA", "Incomplete or malformed utility effect metadata.");
        if (name.GetString() != expected
            || (id == 2255 ? !module.RequiredSkills.ContainsKey(3402) && !module.RequiredSkills.ContainsKey(11446)
                : !module.RequiredSkills.ContainsKey(3429))
            || !Number(raw, "effectCategoryID", id == 55 ? 1 : 2) || !Number(raw, "durationAttributeID", 73)
            || !Number(raw, "dischargeAttributeID", 6)
            || (id == 2255 ? !Number(raw, "rangeAttributeID", 54) : raw.TryGetProperty("rangeAttributeID", out _))
            || new[] { "rangeChance", "electronicChance", "propulsionChance", "isAssistance", "isOffensive",
                "isWarpSafe", "disallowAutoRepeat" }.Any(key => !raw.TryGetProperty(key, out var flag)
                    || flag.ValueKind != JsonValueKind.False)
            || new[] { "modifierInfo", "falloffAttributeID", "resistanceAttributeID", "distribution",
                "fittingUsageChanceAttributeID" }.Any(key => raw.TryGetProperty(key, out _)))
            return UtilityMetadata(effect);

        var attributes = new List<(int Id, int Unit)> { (6, 114), (73, 101) };
        if (id == 55) { attributes.Add((143, 1)); attributes.Add((235, 139)); }
        if (id == 2255) { attributes.Add((54, 1)); attributes.Add((1045, 10)); }
        foreach (var (attribute, unit) in attributes)
        {
            module.Attributes.TryGetValue(attribute, out var input);
            if (input is null || input.Origin == "declared_dogma_default" || !double.IsFinite(input.Value)
                || input.Value < 0 || attribute == 73 && input.Value == 0
                || attribute == 235 && (input.Value != Math.Truncate(input.Value) || input.Value > 100000))
                return Attribute(module, attribute, input?.Source ?? module.TypeSource);
            var definition = plan.Definitions.FirstOrDefault(d => d.Record.Id == attribute);
            if (definition is null || definition.UnitId != unit)
                return Attribute(module, attribute, definition?.Record ?? module.TypeSource);
        }
        return null;
    }

    private static EveDeclarativeEffectError UtilityMetadata(EveEffectMetadata effect)
        => Metadata(effect, "TARGETING_UTILITY_METADATA",
            "Reviewed fitted module group, skill and complete source activation signature required.");

    private static EveDeclarativeEffectError Metadata(EveEffectMetadata effect, string code, string detail)
        => new(EveDeclarativeFailure.Effect, code, $"effects[{effect.Record.Id}]", null, detail, effect.Record);

    private static EveDeclarativeEffectError Attribute(EveFitInstance module, int attribute, EveStaticRecord? source)
        => new(EveDeclarativeFailure.Source, "TARGETING_UTILITY_ATTRIBUTE", $"{module.Id}/{attribute}", null,
            $"Explicit finite source parameter with correct unit required: {module.Id}/{attribute}", source);

    private static bool Number(JsonElement value, string key, int expected)
        => value.TryGetProperty(key, out var field) && field.ValueKind == JsonValueKind.Number
            && field.TryGetInt32(out var number) && number == expected;
}
