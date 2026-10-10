using NEngine.Dogma.Fit;
using NEngine.Rules.Eve.Combat.Painter;

namespace NEngine.Rules.Eve.Combat.Admission;

public static partial class CombatAdmission
{
    private static CombatAdmissionError PainterModules(CombatScenario input, CombatShipInput[] ships, out bool present)
    {
        present = false;
        foreach (var ship in ships)
            foreach (var module in ship.Modules) present |= module.Kind == ModuleKind.TargetPainter;
        if (!present)
        {
            foreach (var ship in ships)
                if (ship.PainterFit is not null) return CombatAdmissionError.Value;
            return CombatAdmissionError.None;
        }
        if (ships.Length != 2 || input.Commands is not null || input.DampStopAtUs is not null)
            return CombatAdmissionError.Value;
        var count = 0;
        for (var s = 0; s < ships.Length; s++)
        {
            var ship = ships[s];
            var fit = ship.PainterFit;
            if (fit?.Program is null || ship.Motion is not null || ship.Velocity != Vec3.Zero
                || ship.Drone is not null || ship.DroneFit is not null || ship.NeutralizerFit is not null
                || ship.NosFit is not null || ship.InjectionFit is not null || ship.EcmFit is not null
                || ship.DampFit is not null || ship.DisruptionFit is not null || ship.WarpFit is not null
                || ship.WebFit is not null || ship.Modules.Count > 1)
                return CombatAdmissionError.Value;
            var result = fit.Evaluate();
            foreach (var issue in result.Issues)
                if (issue.Severity == IssueSeverity.Error || issue.Code is "UNSUPPORTED" or "ATTRIBUTE_FAULT")
                    return CombatAdmissionError.Value;
            foreach (var fitted in fit.Items)
                if (fitted.Kind == ItemKind.Module && fitted.State != ModuleState.Online)
                    return CombatAdmissionError.Value;
            var hull = result.Items["ship"];
            // One in-optimal, unresisted painter on a stationary fitted signature recipient.
            if (hull[872] != 0 || hull[2114] != 1 || !Positive(hull[552])) return CombatAdmissionError.Value;
            var modules = new CombatModuleInput[ship.Modules.Count];
            for (var m = 0; m < modules.Length; m++)
            {
                count++;
                var module = ship.Modules[m];
                if (module.Kind != ModuleKind.TargetPainter || !module.Active || module.StopAtUs is not > 0)
                    return CombatAdmissionError.Value;
                FitItem? item = null;
                foreach (var candidate in fit.Items)
                    if (candidate.Path == module.FitPath) item = candidate;
                if (item is not { Kind: ItemKind.Module, GroupId: 379, Other: -1 }
                    || !item.Skills.Contains(19921)) return CombatAdmissionError.Value;
                var recognized = false;
                foreach (var effect in fit.Data.TypeEffects(fit.Data.Type(item.TypeId)))
                    recognized |= effect.IsDefault && effect.EffectId == 6425;
                var a = result.Items[module.FitPath!];
                var cycle = a[73] * 1000;
                if (!recognized || a[2138] != 2114 || !double.IsFinite(cycle)
                    || cycle < 1000 || cycle > 3_600_000_000 || cycle != Math.Truncate(cycle)
                    || (ship.Position - ships[1 - s].Position).Length() > a[54])
                    return CombatAdmissionError.Value;
                if (module.Target != ships[1 - s].Id) return CombatAdmissionError.Target;
                modules[m] = module with
                {
                    CycleUs = (long)cycle, Range = a[54], CapacitorCost = a[6], PainterPercent = a[554],
                };
            }
            ships[s] = ship with
            {
                Modules = modules, LockRange = hull[76], SignatureRadius = hull[552],
                CapacitorCapacity = hull[482], CapacitorRechargeSeconds = hull[55] / 1000,
            };
        }
        return count == 1 ? CombatAdmissionError.None : CombatAdmissionError.Value;
    }

    private static PainterReceiver PainterReceiverOf(CompiledFit fit) =>
        new(fit.Program!, fit.Slots[new(1, 552)]);
}
