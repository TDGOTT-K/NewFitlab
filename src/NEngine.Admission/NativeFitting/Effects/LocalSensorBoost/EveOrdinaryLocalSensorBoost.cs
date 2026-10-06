using System.Text.Json;
using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal static class EveOrdinaryLocalSensorBoost
{
    internal static EveDeclarativeEffectError? Validate(EveFitInstancePlan plan, EveFitInstance module,
        EveTypeEffect reference, EveEffectMetadata effect)
    {
        var raw = effect.Record.Raw;
        if (!reference.IsDefault || module.CategoryId != 7 || module.GroupId != 212
            || !module.RequiredSkills.ContainsKey(3428) || !Number(raw, "_key", 2670)
            || !Text(raw, "name", "sensorBoosterActivePercentage") || !Number(raw, "effectCategoryID", 1)
            || !Number(raw, "durationAttributeID", 73) || !Number(raw, "dischargeAttributeID", 6)
            || new[] { "rangeChance", "electronicChance", "propulsionChance", "disallowAutoRepeat",
                "isOffensive", "isAssistance" }.Any(key =>
                    !raw.TryGetProperty(key, out var flag) || flag.ValueKind != JsonValueKind.False)
            || new[] { "rangeAttributeID", "falloffAttributeID", "resistanceAttributeID" }
                .Any(key => raw.TryGetProperty(key, out _)))
            return Metadata(effect, "Local sensor activation metadata differs from admitted rules.");

        foreach (var (attribute, unit) in EveLocalSensorBoostExpansion.Mappings.Select(m => (m.Source, 105))
            .Concat(new[] { (6, 114), (73, 101) }))
        {
            var definition = plan.Definitions.FirstOrDefault(d => d.Record.Id == attribute);
            module.Attributes.TryGetValue(attribute, out var value);
            if (definition?.UnitId != unit || value is null || !double.IsFinite(value.Value)
                || value.Value < 0 || attribute == 73 && value.Value == 0)
                return new(EveDeclarativeFailure.Source, "EVE_LOCAL_SENSOR_ATTRIBUTE",
                    $"{module.Id}/{attribute}", null, "Explicit sensor strength and activation inputs required.",
                    definition?.UnitId != unit ? definition?.Record ?? module.TypeSource
                        : value?.Source ?? module.TypeSource);
        }

        if (effect.Modifiers.Count != EveLocalSensorBoostExpansion.Mappings.Count)
            return Metadata(effect, "Exactly six local sensor modifiers required.");
        for (var i = 0; i < effect.Modifiers.Count; i++)
        {
            var modifier = effect.Modifiers[i].Raw;
            var mapping = EveLocalSensorBoostExpansion.Mappings[i];
            if (!Text(modifier, "domain", "shipID") || !Text(modifier, "func", "ItemModifier")
                || !Number(modifier, "operation", 6) || !Number(modifier, "modifyingAttributeID", mapping.Source)
                || !Number(modifier, "modifiedAttributeID", mapping.Target))
                return Metadata(effect, "Local sensor modifier mapping differs.");
        }
        return null;
    }

    private static EveDeclarativeEffectError Metadata(EveEffectMetadata effect, string detail)
        => new(EveDeclarativeFailure.Effect, "EVE_LOCAL_SENSOR_METADATA", $"effects[{effect.Record.Id}]",
            null, detail, effect.Record);

    private static bool Number(JsonElement value, string key, int expected)
        => value.TryGetProperty(key, out var field) && field.ValueKind == JsonValueKind.Number
            && field.TryGetInt32(out var number) && number == expected;

    private static bool Text(JsonElement value, string key, string expected)
        => value.TryGetProperty(key, out var field) && field.ValueKind == JsonValueKind.String
            && field.GetString() == expected;
}
