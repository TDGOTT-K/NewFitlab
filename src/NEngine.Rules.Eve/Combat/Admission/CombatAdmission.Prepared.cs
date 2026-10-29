using NEngine.Dogma.Fit;

namespace NEngine.Rules.Eve.Combat.Admission;

public static partial class CombatAdmission
{
    // Both typed fitted replay and the scalar captured controls reach this boundary. SessionFit is
    // no longer a blanket exemption from fitting, mechanism, binding or receiver admission.
    private static CombatAdmissionError PreparedFits(CombatScenario input, CombatShipInput[] ships,
        IReadOnlyDictionary<CompiledFit, FitResult> results)
    {
        var fits = new Dictionary<string, CompiledFit>(StringComparer.Ordinal);
        foreach (var ship in ships)
        {
            if (ship.Drone is not null)
            {
                if (ship.SessionFit is not null) return CombatAdmissionError.Value;
                continue;
            }
            if (ship.SessionFit is not { } fit || !Usable(fit, results[fit])) return CombatAdmissionError.Value;
            if (!fits.TryAdd(ship.Id, fit)) return CombatAdmissionError.Identity;
            if (CombatMechanisms.Check(fit, results[fit], ship.Id).Count != 0) return CombatAdmissionError.Value;
            if (input.Station is null && ship.StationFit is not null) return CombatAdmissionError.Value;
            foreach (var module in ship.Modules)
            {
                // Scalar lifecycle controls may have no fit binding. A declared binding must be genuine.
                if (module.FitPath is null) continue;
                FitItem? item = null;
                foreach (var candidate in fit.Items)
                    if (candidate.Path == module.FitPath) { item = candidate; break; }
                if (item is not { Kind: ItemKind.Module }) return CombatAdmissionError.Value;
                ModuleKind? kind = null;
                foreach (var effect in fit.Data.TypeEffects(fit.Data.Type(item.TypeId)))
                    if (effect.IsDefault) kind = CombatMechanisms.Kind(effect.EffectId);
                if (kind != module.Kind) return CombatAdmissionError.Value;
            }
        }
        foreach (var ship in ships)
        {
            if (ship.Drone is not null) continue;
            foreach (var module in ship.Modules)
            {
                if (module.Target is null) continue;
                CombatShipInput? target = null;
                foreach (var candidate in ships)
                    if (candidate.Id == module.Target && candidate.Drone is null) { target = candidate; break; }
                if (target is null) return CombatAdmissionError.Target;
                var disruptors = 0;
                foreach (var source in ships)
                    foreach (var other in source.Modules)
                        if (other.Kind == ModuleKind.TrackingDisruption && other.Target == target.Id) disruptors++;
                if (!CombatReceivers.Supported(module, ship, target, results[fits[target.Id]],
                    results[fits[ship.Id]], disruptors))
                    return CombatAdmissionError.Value;
            }
        }
        return CombatAdmissionError.None;
    }
}
