using NEngine.Dogma.Fit;

namespace NEngine.Rules.Eve.Combat.Admission;

public static partial class CombatAdmission
{
    private static CombatAdmissionError WarpDisruption(CombatScenario input, CombatShipInput[] ships,
        IReadOnlyDictionary<CompiledFit, FitResult> results, out bool present)
    {
        present = false;
        foreach (var ship in ships)
            foreach (var module in ship.Modules) present |= module.Kind == ModuleKind.WarpDisruption;
        if (!present)
        {
            foreach (var ship in ships)
                if (ship.WarpFit is not null) return CombatAdmissionError.Value;
            return CombatAdmissionError.None;
        }
        if (ships.Length != 2 || input.Commands is not null || input.DampStopAtUs is not null)
            return CombatAdmissionError.Value;
        var sources = 0;
        for (var s = 0; s < ships.Length; s++)
        {
            var ship = ships[s];
            var fit = ship.WarpFit;
            if (fit?.Program is null || ship.Motion is not null || ship.Velocity != Vec3.Zero
                || ship.Drone is not null || ship.DroneFit is not null || ship.NeutralizerFit is not null
                || ship.NosFit is not null || ship.InjectionFit is not null || ship.EcmFit is not null
                || ship.DampFit is not null || ship.DisruptionFit is not null || ship.Modules.Count > 1)
                return CombatAdmissionError.Value;
            var result = results[fit];
            foreach (var issue in result.Issues)
                if (issue.Severity == IssueSeverity.Error || issue.Code is "UNSUPPORTED" or "ATTRIBUTE_FAULT")
                    return CombatAdmissionError.Value;
            var hull = result.Items["ship"];
            if (!fit.Slots.ContainsKey(new(1, 104)) || !fit.Slots.ContainsKey(new(1, 872))
                || hull[104] != 0 || hull[872] != 0)
                return CombatAdmissionError.Value;
            var fittedModules = 0;
            foreach (var item in fit.Items)
            {
                if (item.Kind is ItemKind.Drone or ItemKind.Mode or ItemKind.Booster or ItemKind.Implant)
                    return CombatAdmissionError.Value;
                if (item.Kind == ItemKind.Module) fittedModules++;
            }
            if (fittedModules != ship.Modules.Count) return CombatAdmissionError.Value;
            if (ship.Modules.Count == 1)
            {
                sources++;
                var module = ship.Modules[0];
                FitItem? item = null;
                foreach (var candidate in fit.Items)
                    if (candidate.Path == module.FitPath) item = candidate;
                if (module.Kind != ModuleKind.WarpDisruption || !module.Active || module.StopAtUs is not > 0
                    || item is not { Kind: ItemKind.Module, State: ModuleState.Online, GroupId: 52, Other: -1 }
                    || !item.Skills.Contains(3435)) return CombatAdmissionError.Value;
                var a = result.Items[module.FitPath!];
                // Fitted 1350/1470 expose scrambler MWD/MJD blocking beyond ordinary warp disruption.
                // Reject these capabilities independently of default-effect metadata and target geometry.
                if (a.TryGetValue(1350, out var mwdBlock) && mwdBlock != 0
                    || a.TryGetValue(1470, out var mjdBlock) && mjdBlock != 0)
                    return CombatAdmissionError.Value;

                var effect = false;
                foreach (var e in fit.Data.TypeEffects(fit.Data.Type(item.TypeId)))
                    effect |= e.IsDefault && e.EffectId == 39;
                if (!effect) return CombatAdmissionError.Value;
                var recipient = ships[1 - s];
                if (module.Target != recipient.Id || recipient.WarpFit?.Program is null
                    || recipient.Modules.Count != 0) return CombatAdmissionError.Target;
                var cycle = a[73] * 1000;
                var strength = a[105];
                // The captured experiment has one ordinary disruptor and an unmodified receiver in range.
                if (!double.IsFinite(cycle) || cycle < 1000 || cycle > 3_600_000_000
                    || cycle != Math.Truncate(cycle) || !double.IsFinite(strength)
                    || strength is < 1 or > 1_000_000_000 || strength != Math.Truncate(strength)
                    || (ship.Position - recipient.Position).Length() > a[54]) return CombatAdmissionError.Value;
                ship = ship with
                    { Modules = [FittedModuleParameters.Source(module, fit, item, result.Items, 39, 0)] };
            }
            ships[s] = ship with
            {
                LockRange = hull[76], CapacitorCapacity = hull[482],
                CapacitorRechargeSeconds = hull[55] / 1000, SignatureRadius = hull[552],
            };
        }
        return sources == 1 ? CombatAdmissionError.None : CombatAdmissionError.Value;
    }
}
