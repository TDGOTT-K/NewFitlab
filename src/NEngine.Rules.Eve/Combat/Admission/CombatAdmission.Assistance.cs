using NEngine.Dogma.Fit;

namespace NEngine.Rules.Eve.Combat.Admission;

public static partial class CombatAdmission
{
    // Bounded receiver experiment, not an Entosis runtime action. The supplied Dogma program owns
    // active 6063's attribute edges; no warmup, fuel, capture or module lifecycle is simulated here.
    private static bool AssistanceFit(CompiledFit fit, CombatShipInput ship, CombatShipInput[] ships,
        out int installed)
    {
        installed = 0;
        // A missing compiled default must not silently turn an assisted hull into a scalar receiver.
        if (!fit.Slots.ContainsKey(new(1, 2116))) return false;
        foreach (var item in fit.Items)
        {
            if (item.Kind != ItemKind.Module) continue;
            if (item.State == ModuleState.Online)
            {
                installed++;
                continue;
            }
            if (!FixedEntosisReceiver(fit, item, ship, ships)) return false;
        }
        return true;
    }

    private static bool FixedEntosisReceiver(CompiledFit fit, FitItem item, CombatShipInput ship,
        CombatShipInput[] ships)
    {
        // Only an otherwise inert recipient can carry the fixed active Entosis source.
        // In particular, this does not admit active logistics, weapons, overload or charges.
        if (item.State != ModuleState.Active || item.GroupId != 1313 || item.Other >= 0
            || ship.Modules.Count != 0) return false;
        ref readonly var type = ref fit.Data.Type(item.TypeId);
        // The unpublished QA bearer is audit-only, not an additional runtime permission.
        if (!type.Published) return false;
        var entosis = false;
        foreach (var effect in fit.Data.TypeEffects(type))
            entosis |= effect.IsDefault && effect.EffectId == 6063;
        if (!entosis) return false;

        foreach (var source in ships)
        {
            if (source.Id == ship.Id || source.Team != ship.Team) continue;
            foreach (var module in source.Modules)
                if (module.Target == ship.Id
                    && module.Kind is ModuleKind.RemoteRepair or ModuleKind.RemoteCapacitor) return true;
        }
        return false;
    }
}
