using System.Text.Json;
using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

// Frozen ReviewedEffect signature, not a sample/type allowlist or an activation adapter.
internal static class EveOrdinaryJumpPortal
{
    internal static int? Reviewed(AdmittedEveStaticData data, EveFitInstance item)
    {
        if (item.GroupId is not (590 or 4184 or 4127)) return null;
        var references = data.TypeDogma.Single(d => d.Record.Id == item.TypeId).Effects;
        if (references.Any(r => r.IsDefault)) return null;
        var activations = references.Where(r => r.EffectId != 16)
            .Select(r => data.Effects.Single(e => e.Record.Id == r.EffectId))
            .Where(e => e.CategoryId is 1 or 2).ToList();
        if (activations.Count != 1 || activations[0].Record.Id is not (2152 or 3674)) return null;
        var effect = activations[0];
        var id = effect.Record.Id;
        if (id == 2152 ? item.GroupId is not (590 or 4184) : item.GroupId != 4127) return null;
        var raw = effect.Record.Raw;
        if (effect.Name != (id == 2152 ? "jumpPortalGeneration" : "jumpPortalGenerationBO")
            || !raw.TryGetProperty("guid", out var guid)
            || guid.GetString() != (id == 2152 ? "effects.JumpPortal" : "effects.JumpPortalBO")
            || effect.CategoryId != 1 || effect.DischargeAttributeId != 6 || effect.DurationAttributeId != 1002)
            return null;
        foreach (var flag in new[] { "disallowAutoRepeat", "electronicChance", "isAssistance", "isOffensive",
            "isWarpSafe", "propulsionChance", "rangeChance" })
            if (!raw.TryGetProperty(flag, out var value) || value.ValueKind != JsonValueKind.False) return null;
        foreach (var field in new[] { "rangeAttributeID", "falloffAttributeID", "resistanceAttributeID",
            "distribution", "fittingUsageChanceAttributeID" })
            if (raw.TryGetProperty(field, out _)) return null;
        if (effect.Modifiers.Count != 2 || !effect.Modifiers.Any(m => Modifier(m, 104, 852, 2))
            || !effect.Modifiers.Any(m => Modifier(m, 37, 20, 6))) return null;
        var attributes = data.TypeDogma.Single(d => d.Record.Id == item.TypeId).Attributes
            .ToDictionary(a => a.AttributeId, a => a.Value);
        if (!attributes.TryGetValue(182, out var skill) || skill != 24562
            || !attributes.TryGetValue(6, out var cost) || !double.IsFinite(cost) || cost < 0
            || !attributes.TryGetValue(1002, out var duration) || !double.IsFinite(duration) || duration <= 0
            || !attributes.TryGetValue(20, out var speed) || !double.IsFinite(speed)
            || !attributes.TryGetValue(852, out var warp) || !double.IsFinite(warp)) return null;
        foreach (var (attribute, unit) in new (int, int?)[] { (6, 114), (1002, 101), (20, 124), (852, null) })
            if (data.Attribute(item.TypeId, attribute).UnitId != unit) return null;
        return id;
    }

    private static bool Modifier(EveModifierMetadata m, int target, int source, int operation)
        => m.Raw.EnumerateObject().Count() == 5 && m.Domain == "shipID" && m.Function == "ItemModifier"
            && m.ModifiedAttributeId == target && m.ModifyingAttributeId == source && m.Operation == operation;
}
