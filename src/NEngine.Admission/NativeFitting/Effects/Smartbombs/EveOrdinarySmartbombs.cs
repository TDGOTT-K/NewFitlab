using System.Text.Json;
using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal static class EveOrdinarySmartbombs
{
    internal static EveDeclarativeEffectError? Validate(EveFitInstancePlan plan, EveFitInstance module,
        EveTypeEffect reference, EveEffectMetadata effect)
    {
        var raw = effect.Record.Raw;
        if (module.CategoryId != 7 || module.GroupId != 72 || !module.RequiredSkills.ContainsKey(3421)
            || !reference.IsDefault || !Number(raw, "_key", 38) || !Number(raw, "effectCategoryID", 1)
            || !Number(raw, "durationAttributeID", 73) || !Number(raw, "dischargeAttributeID", 6)
            || !Number(raw, "rangeAttributeID", 99) || !Text(raw, "name", "empWave")
            || !Flag(raw, "isOffensive", true) || !Flag(raw, "isAssistance", false)
            || new[] { "rangeChance", "electronicChance", "propulsionChance", "disallowAutoRepeat", "isWarpSafe" }
                .Any(key => !Flag(raw, key, false))
            || new[] { "falloffAttributeID", "trackingSpeedAttributeID", "resistanceAttributeID" }
                .Any(key => raw.TryGetProperty(key, out _))
            || effect.Modifiers.Count != 0)
            return new(EveDeclarativeFailure.Effect, "SMARTBOMB_METADATA", "effects[38]", null,
                "Expected untargeted native smartbomb activation metadata.", effect.Record);

        foreach (var attribute in new[] { 73, 6, 99, 114, 116, 117, 118 })
        {
            var unit = attribute == 73 ? 101 : attribute == 6 ? 114 : attribute == 99 ? 1 : 113;
            var definition = plan.Definitions.FirstOrDefault(d => d.Record.Id == attribute);
            if (definition is null || definition.UnitId != unit)
                return Attribute(module, attribute, "Missing smartbomb attribute definition.",
                    definition?.Record ?? module.TypeSource);
            var value = module.Attributes.TryGetValue(attribute, out var input) ? input.Value
                : attribute >= 114 && definition.DefaultValue == 0 ? 0 : double.NaN;
            if (!double.IsFinite(value) || value < 0 || attribute is 73 or 99 && value <= 0)
                return Attribute(module, attribute,
                    "Explicit radius, duration, cost and declared damage defaults required.",
                    input?.Source ?? definition.Record);
        }
        return null;
    }

    private static EveDeclarativeEffectError Attribute(EveFitInstance module, int attribute, string detail,
        EveStaticRecord? source)
        => new(EveDeclarativeFailure.Source, "SMARTBOMB_ATTRIBUTE", $"{module.Id}/{attribute}", null, detail, source);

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
