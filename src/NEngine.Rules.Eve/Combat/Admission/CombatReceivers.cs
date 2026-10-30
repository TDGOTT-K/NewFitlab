using NEngine.Dogma.Fit;

namespace NEngine.Rules.Eve.Combat.Admission;

public static class CombatReceivers
{
    public static bool Supported(CombatModuleInput module, CombatShipInput ship, CombatShipInput target,
        IReadOnlyDictionary<string, CompiledFit> fits, int disruptors, bool checkRuntime = true)
        => Supported(module, ship, target, fits[target.Id].Evaluate(),
            module.Kind == ModuleKind.Nos ? fits[ship.Id].Evaluate() : null, disruptors, checkRuntime);

    internal static bool Supported(CombatModuleInput module, CombatShipInput ship, CombatShipInput target,
        FitResult targetResult, FitResult? sourceResult, int disruptors, bool checkRuntime = true)
    {
        var hull = targetResult.Items["ship"];
        var receiver = module.Kind switch
        {
            ModuleKind.StasisWeb => 2115, ModuleKind.TargetPainter => 2114,
            ModuleKind.SensorDamp => 2112, ModuleKind.TrackingDisruption => 2113,
            _ => 0,
        };
        var rejected = receiver != 0 && (hull[receiver] != 1 || hull[872] != 0);
        if (checkRuntime && module.Kind is ModuleKind.SensorDamp or ModuleKind.TrackingDisruption)
            rejected |= ship.Velocity != Vec3.Zero || target.Velocity != Vec3.Zero
                || (ship.Position - target.Position).Length() > module.Range;
        if (module.Kind == ModuleKind.Ecm)
        {
            var positive = 0;
            for (var a = 208; a < 212; a++) if (hull[a] > 0) positive++;
            rejected |= positive != 1 || hull[2253] is < 0 or > 1;
        }
        rejected |= checkRuntime && module.Kind == ModuleKind.TrackingDisruption && disruptors > 1;
        rejected |= module.Kind == ModuleKind.Nos
            && sourceResult!.Items[module.FitPath ?? module.Id].GetValueOrDefault(1945) != 0;
        rejected |= module.Kind is ModuleKind.RemoteRepair or ModuleKind.RemoteCapacitor
            && (target.Team != ship.Team || hull[854] != 0 || hull[872] != 0
                || !double.IsFinite(hull[2116]) || hull[2116] < 0);
        if (checkRuntime && module.Kind == ModuleKind.RemoteRepair)
        {
            var distance = (ship.Position - target.Position).Length();
            rejected |= distance > module.Range && distance <= module.Range + 3 * module.Falloff;
            rejected |= module.Falloff != 0 && (ship.Velocity != Vec3.Zero || target.Velocity != Vec3.Zero);
        }
        return !rejected;
    }

    internal static FittedPreparation<List<CombatMechanismDiagnostic>> Validate(List<CombatShipInput> ships,
        IReadOnlyDictionary<string, CompiledFit> fits, IReadOnlyDictionary<CompiledFit, FitResult> results)
    {
        var failures = new List<CombatMechanismDiagnostic>();
        var disruptors = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var ship in ships)
            foreach (var module in ship.Modules)
                if (module.Kind == ModuleKind.TrackingDisruption && module.Target is not null)
                    disruptors[module.Target] = disruptors.GetValueOrDefault(module.Target) + 1;
        for (var s = 0; s < ships.Count; s++)
        {
            var ship = ships[s];
            var admitted = new List<CombatModuleInput>();
            foreach (var module in ship.Modules)
            {
                if (module.Target is null) { admitted.Add(module); continue; }
                var fit = fits[ship.Id];
                FitItem? item = null;
                foreach (var candidate in fit.Items)
                    if (candidate.Path == module.Id) { item = candidate; break; }
                var effect = 0;
                foreach (var candidate in fit.Data.TypeEffects(fit.Data.Type(item!.TypeId)))
                    if (candidate.IsDefault) { effect = candidate.EffectId; break; }
                CombatShipInput? target = null;
                foreach (var candidate in ships)
                    if (candidate.Id == module.Target) { target = candidate; break; }
                if (target is null) return new(null, new(FittedAdmissionError.InvalidInput,
                    ship.Id + "/" + module.Id + "/target"));
                var count = disruptors.GetValueOrDefault(module.Target);
                if (!Supported(module, ship, target, results[fits[target.Id]], results[fit], count))
                {
                    if (module.Active) failures.Add(new(ship.Id + "/" + item.Path, item.TypeId, effect,
                        count > 1 ? "multiple tracking disruptors outside C1-C8 coverage"
                            : "receiver/range outside C1-C8 coverage"));
                }
                else admitted.Add(module);
            }
            ships[s] = ship with { Modules = admitted };
        }
        return new(failures, null);
    }
}
