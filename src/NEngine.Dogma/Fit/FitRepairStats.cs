using System.Collections.Generic;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

/// <summary>Conventional subcapital local repair, from final attributes; no sustained tank simulation.</summary>
internal static class FitRepairStats
{
    public static void Add(CompiledFit fit, IReadOnlyDictionary<string, Dictionary<int, double>> items,
        Dictionary<string, double> stats)
    {
        double armor = 0, shield = 0;
        foreach (var item in fit.Items)
        {
            if (item.Kind != ItemKind.Module || item.State < ModuleState.Active || item.Other >= 0) continue;
            ref readonly var type = ref fit.Data.Type(item.TypeId);
            foreach (var te in fit.Data.TypeEffects(type))
            {
                // Pinned SDE: default conventional local effects, not ancillary or remote repair effects.
                if (!te.IsDefault || te.EffectId is not (4 or 27)) continue;
                var isArmor = te.EffectId == 27;
                var amount = isArmor ? 84 : 68;
                // Bound mutations inherit base declarations; unbound abyssal types still lack those attributes.
                var basis = item.Mutation is { } mutation ? fit.Data.Type(mutation.BaseTypeId) : type;
                if (item.GroupId != (isArmor ? 62 : 40) || !item.Skills.Contains(isArmor ? 3393 : 3416)
                    || !fit.Data.TryGetTypeAttribute(basis, amount, out _)
                    || !fit.Data.TryGetTypeAttribute(basis, 73, out _)) continue;
                var effect = fit.Data.Effect(te.EffectId);
                var values = items[item.Path!];
                var rate = values[amount] / (values[effect.DurationAttributeId] / 1000);
                if (isArmor) armor += rate;
                else shield += rate;
            }
        }
        stats["repair.armor_hp_s"] = armor;
        stats["repair.shield_hp_s"] = shield;
    }
}
