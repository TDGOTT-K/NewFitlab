using System.Collections.Generic;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

public sealed record PilotPlanBoosterEffect(int EffectId, string DisplayName, int ChanceAttributeId);

public sealed record PilotPlanBoosterEffectCatalog(string? UnavailableReason,
    IReadOnlyList<PilotPlanBoosterEffect> Effects);

public static class PilotPlanBoosterEffects
{
    public static PilotPlanBoosterEffectCatalog Describe(StaticData data, int slot, int typeId)
    {
        if (!data.TryGetType(typeId, out var type) || FitBoosterSlots.DeclaredSlot(data, typeId) != slot)
            return new("slotNotAdmitted", []);

        var effects = new List<PilotPlanBoosterEffect>();
        foreach (var reference in data.TypeEffects(type))
        {
            if (!data.TryGetEffect(reference.EffectId, out var effect))
                return new("sideEffectMetadataUnavailable", []);
            if (!data.TryGetBoosterEffect(reference.EffectId, out var declaration)) continue;
            var chance = declaration.ChanceAttributeId;
            if (effect.Category != EffectCategory.Passive || declaration.DisplayNameLength == 0
                || chance is < 1089 or > 1093 || !data.TryGetAttribute(chance, out var attribute)
                || attribute.UnitId != 127 || !data.TryGetTypeAttribute(type, chance, out var value)
                || !double.IsFinite(value) || value is < 0 or > 1)
                return new("sideEffectMetadataUnavailable", []);

            effects.Add(new(effect.EffectId, data.Name(declaration.DisplayNameStart, declaration.DisplayNameLength),
                chance));
        }
        effects.Sort(static (a, b) => a.EffectId.CompareTo(b.EffectId));
        return new(null, effects);
    }
}
