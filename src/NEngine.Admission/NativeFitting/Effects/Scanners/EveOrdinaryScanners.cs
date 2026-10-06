using System.Text.Json;
using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal static class EveOrdinaryScanners
{
    // Dispatch invokes this only after the original ordinary state gate.
    internal static EveDeclarativeEffectError? Validate(EveFitInstancePlan plan, EveFitInstance module,
        EveTypeEffect reference, EveEffectMetadata effect)
    {
        var id = effect.Record.Id;
        var raw = effect.Record.Raw;
        if (module.CategoryId != 7 || !reference.IsDefault || raw.TryGetProperty("modifierInfo", out _))
            return Metadata(effect, "STATIC_UTILITY_EFFECT",
                "A default module operation without static modifier metadata is required.");
        if (module.GroupId != (id == 46 ? 48 : 47) || !module.RequiredSkills.ContainsKey(3426))
            return ScannerMetadata(effect);
        // Frozen GetProperty/GetString faults are translated by the utility wrapper before later fields.
        if (!raw.TryGetProperty("name", out var name)
            || name.ValueKind is not (JsonValueKind.String or JsonValueKind.Null))
            return Metadata(effect, "STATIC_UTILITY_METADATA", "Incomplete or malformed utility effect metadata.");
        if (name.GetString() != (id == 46 ? "shipScan" : "cargoScan")
            || !Number(raw, "effectCategoryID", 2) || !Number(raw, "dischargeAttributeID", 6)
            || !Number(raw, "durationAttributeID", 73) || !Number(raw, "rangeAttributeID", id == 46 ? 125 : 126)
            || (id == 46 ? !Number(raw, "falloffAttributeID", 510) : raw.TryGetProperty("falloffAttributeID", out _))
            || new[] { "rangeChance", "electronicChance", "propulsionChance", "isAssistance", "isOffensive",
                "isWarpSafe", "disallowAutoRepeat" }.Any(key => !raw.TryGetProperty(key, out var flag)
                    || flag.ValueKind != JsonValueKind.False)
            || new[] { "resistanceAttributeID", "fittingUsageChanceAttributeID", "distribution" }
                .Any(key => raw.TryGetProperty(key, out _)))
            return ScannerMetadata(effect);

        var attributes = new List<(int Id, int Unit)> { (6, 114), (73, 101), (id == 46 ? 125 : 126, 1) };
        if (id == 46) attributes.Add((510, 1));
        foreach (var (attribute, unit) in attributes)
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

    private static EveDeclarativeEffectError ScannerMetadata(EveEffectMetadata effect)
        => Metadata(effect, "STATIC_SCANNER_METADATA",
            "Scanner group, skill or complete activation signature differs from verified source.");

    private static EveDeclarativeEffectError Metadata(EveEffectMetadata effect, string code, string detail)
        => new(EveDeclarativeFailure.Effect, code, $"effects[{effect.Record.Id}]", null, detail, effect.Record);

    private static EveDeclarativeEffectError Attribute(EveFitInstance module, int attribute, EveStaticRecord? source)
        => new(EveDeclarativeFailure.Source, "STATIC_SCANNER_ATTRIBUTE", $"{module.Id}/{attribute}", null,
            $"Explicit finite scanner parameter with correct unit required: {module.Id}/{attribute}", source);

    private static bool Number(JsonElement value, string key, int expected)
        => value.TryGetProperty(key, out var field) && field.ValueKind == JsonValueKind.Number
            && field.TryGetInt32(out var number) && number == expected;
}
