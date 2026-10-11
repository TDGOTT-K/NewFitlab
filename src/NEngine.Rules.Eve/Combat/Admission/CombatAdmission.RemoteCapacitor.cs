using NEngine.Dogma.Fit;

namespace NEngine.Rules.Eve.Combat.Admission;

public static partial class CombatAdmission
{
    private static CombatAdmissionError RemoteCapacitors(CombatScenario input, CombatShipInput[] ships,
        out bool present)
    {
        present = false;
        foreach (var ship in ships)
            foreach (var module in ship.Modules) present |= module.Kind == ModuleKind.RemoteCapacitor;
        if (!present)
        {
            foreach (var ship in ships)
                if (ship.RemoteCapacitorFit is not null) return CombatAdmissionError.Value;
            return CombatAdmissionError.None;
        }
        if (ships.Length < 2 || input.Commands is not null || input.DampStopAtUs is not null)
            return CombatAdmissionError.Value;
        for (var s = 0; s < ships.Length; s++)
        {
            var ship = ships[s];
            var fit = ship.RemoteCapacitorFit;
            if (fit?.Program is null || ship.Motion is not null || ship.Velocity != Vec3.Zero
                || ship.Drone is not null || ship.DroneFit is not null || ship.NeutralizerFit is not null
                || ship.NosFit is not null || ship.InjectionFit is not null || ship.EcmFit is not null
                || ship.DampFit is not null || ship.DisruptionFit is not null || ship.WarpFit is not null
                || ship.WebFit is not null || ship.PainterFit is not null) return CombatAdmissionError.Value;
            var result = fit.Evaluate();
            foreach (var issue in result.Issues)
                if (issue.Severity == IssueSeverity.Error || issue.Code is "UNSUPPORTED" or "ATTRIBUTE_FAULT")
                    return CombatAdmissionError.Value;
            var installed = 0;
            foreach (var item in fit.Items)
                if (item.Kind == ItemKind.Module)
                {
                    installed++;
                    if (item.State != ModuleState.Online) return CombatAdmissionError.Value;
                }
            if (installed != ship.Modules.Count) return CombatAdmissionError.Value;
            var hull = result.Items["ship"];
            // Captured assistance receiver: allowed and unmodified.
            if (hull[854] != 0 || hull[2116] != 1) return CombatAdmissionError.Value;
            var modules = new CombatModuleInput[ship.Modules.Count];
            var paths = new HashSet<string>(StringComparer.Ordinal);
            for (var m = 0; m < modules.Length; m++)
            {
                var module = ship.Modules[m];
                if (module.Kind != ModuleKind.RemoteCapacitor || module.FitPath is null
                    || !paths.Add(module.FitPath) || module.StopAtUs is not null) return CombatAdmissionError.Value;
                CombatShipInput? target = null;
                foreach (var candidate in ships)
                    if (candidate.Id == module.Target) target = candidate;
                if (target is null || target.Id == ship.Id || target.Team != ship.Team)
                    return CombatAdmissionError.Target;
                FitItem? item = null;
                foreach (var candidate in fit.Items)
                    if (candidate.Path == module.FitPath) item = candidate;
                if (item is not { Kind: ItemKind.Module, GroupId: 67, Other: -1 }
                    || !item.Skills.Contains(3423)) return CombatAdmissionError.Value;
                var recognized = false;
                foreach (var effect in fit.Data.TypeEffects(fit.Data.Type(item.TypeId)))
                    recognized |= effect.IsDefault && effect.EffectId == 6184;
                var a = result.Items[module.FitPath];
                var falloff = a.TryGetValue(2044, out var fittedFalloff)
                    ? fittedFalloff : fit.Data.Attribute(2044).DefaultValue;
                var cycle = a[73] * 1000;
                if (!recognized || a[2138] != 2116 || falloff != 0 || !Positive(a[90])
                    || !double.IsFinite(cycle) || cycle < 1000 || cycle > 3_600_000_000
                    || cycle != Math.Truncate(cycle)) return CombatAdmissionError.Value;
                int Slot(int attribute) => fit.Slots[new(item.Index, attribute)];
                modules[m] = module with
                {
                    CycleUs = (long)cycle, Range = a[54], CapacitorCost = a[6],
                    RemoteCapacitor = new(Slot(90), Slot(73), Slot(6), Slot(54)),
                };
            }
            ships[s] = ship with
            {
                Modules = modules, LockRange = hull[76], SignatureRadius = hull[552],
                CapacitorCapacity = hull[482], CapacitorRechargeSeconds = hull[55] / 1000,
            };
            foreach (var locked in ship.LockedTargets)
                foreach (var target in ships)
                    if (target.Id == locked && (ship.Position - target.Position).Length() > hull[76])
                        return CombatAdmissionError.Target;
        }
        return CombatAdmissionError.None;
    }
}
