using System.Text.Json;
using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal static class EveOrdinaryMiningSources
{
    // Frozen ordinary fitting calls ValidateEffect and Role, not runtime Sample or extraction policy.
    internal static EveDeclarativeEffectError? Validate(EveFitInstance module,
        EveTypeEffect reference, EveEffectMetadata effect)
    {
        var id = effect.Record.Id;
        var raw = effect.Record.Raw;
        if (module.CategoryId != 7 || !reference.IsDefault || raw.TryGetProperty("modifierInfo", out _))
            return Metadata(effect, "STATIC_UTILITY_EFFECT",
                "A default module operation without static modifier metadata is required.");
        if (!raw.TryGetProperty("guid", out var guid)
            || guid.ValueKind is not (JsonValueKind.String or JsonValueKind.Null)) return Malformed(effect);
        if (guid.GetString() != (id == 67 ? "effects.Laser" : "effects.CloudMining")) return Mismatch(effect);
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

        var gas = module.RequiredSkills.ContainsKey(25544) && module.GroupId is 737 or 4138;
        if (!gas && !module.RequiredSkills.ContainsKey(16281) && !module.RequiredSkills.ContainsKey(3386))
            return new(EveDeclarativeFailure.Source, "MINING_MODULE_ROLE", $"{module.Id}/requiredSkills", null,
                "A sourced mining, ice or eligible gas harvesting skill is required.", module.TypeSource);
        if (gas != (id == 2726))
            return Metadata(effect, "STATIC_UTILITY_ROLE", "Mining effect and required skill role differ.");
        return null;
    }

    private static EveDeclarativeEffectError Malformed(EveEffectMetadata effect)
        => Metadata(effect, "STATIC_UTILITY_METADATA", "Incomplete or malformed utility effect metadata.");

    private static EveDeclarativeEffectError Mismatch(EveEffectMetadata effect)
        => Metadata(effect, "MINING_MODULE_EFFECT", "Pinned native mining laser metadata required.");

    private static EveDeclarativeEffectError Metadata(EveEffectMetadata effect, string code, string detail)
        => new(EveDeclarativeFailure.Effect, code, $"effects[{effect.Record.Id}]", null, detail, effect.Record);
}
