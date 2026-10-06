using System.Text.Json;
using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal static class EveOrdinaryEwar
{
    // Frozen effect6426 selects grapplers by their real group, rather than borrowing ordinary web skills.
    internal static EveDeclarativeEffectError? Validate(EveFitInstancePlan plan, EveFitInstance module,
        EveTypeEffect reference, EveEffectMetadata effect)
    {
        var (group, skill, strength, resistance, name) = effect.Record.Id == 6425
            ? (379, 19921, 554, 2114, "remoteTargetPaintFalloff")
            : module.GroupId == 1672 ? (1672, 3453, 20, 2115, "remoteWebifierFalloff")
            : (65, 3435, 20, 2115, "remoteWebifierFalloff");
        var raw = effect.Record.Raw;
        if (!reference.IsDefault || module.CategoryId != 7 || module.GroupId != group
            || !module.RequiredSkills.ContainsKey(skill) || !Text(raw, "name", name)
            || !Number(raw, "effectCategoryID", 2) || !Number(raw, "durationAttributeID", 73)
            || !Number(raw, "dischargeAttributeID", 6) || !Number(raw, "rangeAttributeID", 54)
            || !Number(raw, "falloffAttributeID", 2044) || !Number(raw, "distribution", 1)
            || !Flag(raw, "rangeChance", false) || !Flag(raw, "electronicChance", false)
            || !Flag(raw, "propulsionChance", false) || !Flag(raw, "isAssistance", false)
            || !Flag(raw, "isOffensive", true)
            || raw.TryGetProperty("modifierInfo", out var modifiers)
                && (modifiers.ValueKind != JsonValueKind.Array || modifiers.GetArrayLength() != 0)
            || raw.TryGetProperty("resistanceAttributeID", out _)
            || raw.TryGetProperty("fittingUsageChanceAttributeID", out _))
            return new(EveDeclarativeFailure.Effect, "EVE_EWAR_METADATA", $"effects[{effect.Record.Id}]", null,
                "Targeted effect metadata differs from the current verified source binding.", effect.Record);

        foreach (var (attribute, unit, positive) in new[]
            { (strength, 124, false), (6, 114, false), (73, 101, true), (54, 1, false),
                (2044, 1, false), (2138, 119, true) })
        {
            module.Attributes.TryGetValue(attribute, out var input);
            if (input is null || !double.IsFinite(input.Value)
                || attribute != strength && (positive ? input.Value <= 0 : input.Value < 0))
                return Attribute(module, attribute, unit, input?.Source ?? module.TypeSource);
            var definition = plan.Definitions.FirstOrDefault(d => d.Record.Id == attribute);
            if (definition?.UnitId != unit)
                return Attribute(module, attribute, unit, definition?.Record ?? module.TypeSource);
        }
        var target = plan.Definitions.FirstOrDefault(d => d.Record.Id == resistance);
        var remote = module.Attributes[2138];
        return remote.Value == resistance && target?.UnitId == 108 ? null
            : new(EveDeclarativeFailure.Source, "EVE_EWAR_RESISTANCE", $"{module.Id}/2138", null,
                "Module must name the verified target resistance attribute via remoteResistanceID.",
                remote.Value != resistance ? remote.Source : target?.Record ?? module.TypeSource);
    }

    private static EveDeclarativeEffectError Attribute(EveFitInstance module, int attribute, int unit,
        EveStaticRecord? source)
        => new(EveDeclarativeFailure.Source, "EVE_EWAR_ATTRIBUTE", $"{module.Id}/{attribute}", null,
            $"Explicit {module.Id}/{attribute} with unit {unit} required.", source);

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
