using System.Text.Json;
using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal static class EveOrdinaryExplorationSources
{
    // Ordinary fitting qualifies source effects, without executing a hacking or salvage operation.
    internal static EveDeclarativeEffectError? Validate(EveFitInstance module,
        EveTypeEffect reference, EveEffectMetadata effect)
    {
        var hacking = effect.Record.Id == 1738;
        var raw = effect.Record.Raw;
        if (module.CategoryId != 7 || !reference.IsDefault || raw.TryGetProperty("modifierInfo", out _))
            return Metadata(effect, "STATIC_UTILITY_EFFECT",
                "A default module operation without static modifier metadata is required.");
        if (hacking && module.GroupId != 538)
            return Metadata(effect, "STATIC_UTILITY_ROLE", "Analyzer group required.");
        if (!hacking && (module.GroupId != 1122 || !module.RequiredSkills.ContainsKey(25863)))
            return Metadata(effect, "STATIC_UTILITY_ROLE", "Salvager group and skill required.");

        // Hacking uses TryGetProperty for guid; salvage uses GetProperty. Missing-key refusals differ.
        if (!raw.TryGetProperty("guid", out var guid)) return hacking ? Mismatch(effect) : Malformed(effect);
        if (guid.ValueKind is not (JsonValueKind.String or JsonValueKind.Null)) return Malformed(effect);
        if (guid.GetString() != (hacking ? "effects.TargetScan" : "effects.Salvaging")) return Mismatch(effect);
        if (hacking)
        {
            if (!raw.TryGetProperty("name", out var name)
                || name.ValueKind is not (JsonValueKind.String or JsonValueKind.Null)) return Malformed(effect);
            if (name.GetString() != "doHacking") return Mismatch(effect);
        }
        foreach (var (key, expected) in new[] { ("effectCategoryID", 2), ("durationAttributeID", 73),
            ("rangeAttributeID", 54), ("dischargeAttributeID", 6) })
        {
            if (!raw.TryGetProperty(key, out var field) || field.ValueKind != JsonValueKind.Number
                || !field.TryGetInt32(out var number)) return Malformed(effect);
            if (number != expected) return Mismatch(effect);
        }
        foreach (var key in new[] { "isOffensive", "isAssistance", "isWarpSafe", "rangeChance",
            "electronicChance", "propulsionChance", "disallowAutoRepeat" })
        {
            if (!raw.TryGetProperty(key, out var flag)
                || flag.ValueKind is not (JsonValueKind.False or JsonValueKind.True)) return Malformed(effect);
            if (flag.ValueKind == JsonValueKind.True) return Mismatch(effect);
        }
        return null;
    }

    private static EveDeclarativeEffectError Malformed(EveEffectMetadata effect)
        => Metadata(effect, "STATIC_UTILITY_METADATA", "Incomplete or malformed utility effect metadata.");

    private static EveDeclarativeEffectError Mismatch(EveEffectMetadata effect)
        => effect.Record.Id == 1738 ? Metadata(effect, "HACKING_EFFECT", "Native analyzer effect metadata required.")
            : Metadata(effect, "SALVAGE_MODULE_EFFECT", "Complete reviewed native salvaging metadata required.");

    private static EveDeclarativeEffectError Metadata(EveEffectMetadata effect, string code, string detail)
        => new(EveDeclarativeFailure.Effect, code, $"effects[{effect.Record.Id}]", null, detail, effect.Record);
}
