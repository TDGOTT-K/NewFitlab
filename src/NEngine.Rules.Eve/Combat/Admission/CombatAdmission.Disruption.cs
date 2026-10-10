using NEngine.Dogma.Fit;

namespace NEngine.Rules.Eve.Combat.Admission;

public static partial class CombatAdmission
{
    private static CombatAdmissionError TrackingDisruption(CombatScenario input, CombatShipInput[] ships,
        out bool present)
    {
        present = false;
        foreach (var ship in ships)
            foreach (var module in ship.Modules) present |= module.Kind == ModuleKind.TrackingDisruption;
        if (!present)
        {
            foreach (var ship in ships)
                if (ship.DisruptionFit is not null) return CombatAdmissionError.Value;
            return CombatAdmissionError.None;
        }
        if (ships.Length != 2 || input.Commands is not null || input.DampStopAtUs is not null)
            return CombatAdmissionError.Value;
        var sources = 0;
        var turrets = 0;
        for (var s = 0; s < ships.Length; s++)
        {
            var ship = ships[s];
            var fit = ship.DisruptionFit;
            if (fit?.Program is null || ship.Motion is not null || ship.Velocity != Vec3.Zero
                || ship.Drone is not null || ship.DroneFit is not null || ship.NeutralizerFit is not null
                || ship.NosFit is not null || ship.InjectionFit is not null || ship.EcmFit is not null
                || ship.DampFit is not null
                || ship.Modules.Count != 1) return CombatAdmissionError.Value;
            var result = fit.Evaluate();
            foreach (var issue in result.Issues)
                if (issue.Severity == IssueSeverity.Error || issue.Code is "UNSUPPORTED" or "ATTRIBUTE_FAULT")
                    return CombatAdmissionError.Value;
            var hull = result.Items["ship"];
            var module = ship.Modules[0];
            FitItem? item = null;
            foreach (var candidate in fit.Items)
                if (candidate.Path == module.FitPath) item = candidate;
            if (item is not { Kind: ItemKind.Module } || item.State != ModuleState.Online)
                return CombatAdmissionError.Value;
            var a = result.Items[module.FitPath!];
            if (module.Kind == ModuleKind.TrackingDisruption)
            {
                sources++;
                var effect = false;
                foreach (var e in fit.Data.TypeEffects(fit.Data.Type(item.TypeId)))
                    effect |= e.IsDefault && e.EffectId == 6424;
                if (!effect || item.GroupId != 291 || !item.Skills.Contains(3434) || item.Other != -1
                    || !module.Active || module.StopAtUs is not > 0)
                    return CombatAdmissionError.Value;
                var recipient = ships[1 - s];
                if (module.Target != recipient.Id || recipient.DisruptionFit?.Program is null
                    || recipient.Modules.Count != 1 || recipient.Modules[0].Kind != ModuleKind.Turret)
                    return CombatAdmissionError.Target;
                var receiver = recipient.DisruptionFit.Evaluate().Items["ship"];
                // Only the captured unscripted, in-optimal, unresisted stationary experiment is admitted.
                if (receiver[872] != 0 || receiver[2113] != 1
                    || (ship.Position - recipient.Position).Length() > a[54])
                    return CombatAdmissionError.Value;
                module = module with
                {
                    Range = a[54], CapacitorCost = a[6],
                    Disruption = new(a[767], a[351], a[349]), TurretSlots = null,
                };
            }
            else if (module.Kind == ModuleKind.Turret && !module.Active)
            {
                turrets++;
                if (!item.Skills.Contains(3300) || item.OutputKind != WeaponOutputKind.Turret)
                    return CombatAdmissionError.Value;
                module = module with
                {
                    Tracking = a[160], Range = a[54], Falloff = a[158], SignatureResolution = a[620],
                    TurretSlots = new(fit.Slots[new(item.Index, 160)], fit.Slots[new(item.Index, 54)],
                        fit.Slots[new(item.Index, 158)]),
                };
            }
            else return CombatAdmissionError.Value;
            var cycle = a[module.Kind == ModuleKind.Turret ? 51 : 73] * 1000;
            if (!double.IsFinite(cycle) || cycle < 1000 || cycle > 3_600_000_000 || cycle != Math.Truncate(cycle))
                return CombatAdmissionError.Value;
            ships[s] = ship with
            {
                Modules = [module with { CycleUs = (long)cycle }], LockRange = hull[76],
                CapacitorCapacity = hull[482], CapacitorRechargeSeconds = hull[55] / 1000,
                SignatureRadius = hull[552],
            };
        }
        return sources == 1 && turrets == 1 ? CombatAdmissionError.None : CombatAdmissionError.Value;
    }
}
