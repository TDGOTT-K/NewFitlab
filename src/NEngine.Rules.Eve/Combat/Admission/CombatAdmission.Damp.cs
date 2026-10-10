using NEngine.Dogma.Fit;
using NEngine.Rules.Eve.Combat.Damp;

namespace NEngine.Rules.Eve.Combat.Admission;

public static partial class CombatAdmission
{
    private static CombatAdmissionError DampModules(CombatScenario input, CombatShipInput[] ships, out bool present)
    {
        present = false;
        foreach (var ship in ships)
            foreach (var module in ship.Modules) present |= module.Kind == ModuleKind.SensorDamp;
        if (!present)
        {
            if (input.DampStopAtUs is not null) return CombatAdmissionError.Value;
            foreach (var ship in ships)
                if (ship.DampFit is not null) return CombatAdmissionError.Value;
            return CombatAdmissionError.None;
        }
        if (ships.Length != 2 || input.Commands is not null || input.DampStopAtUs is not > 0)
            return CombatAdmissionError.Value;
        var count = 0;
        for (var s = 0; s < ships.Length; s++)
        {
            var ship = ships[s];
            var fit = ship.DampFit;
            if (fit?.Program is null || ship.Motion is not null || ship.Velocity != Vec3.Zero
                || ship.Drone is not null || ship.DroneFit is not null || ship.NeutralizerFit is not null
                || ship.NosFit is not null || ship.InjectionFit is not null || ship.EcmFit is not null)
                return CombatAdmissionError.Value;
            var result = fit.Evaluate();
            foreach (var issue in result.Issues)
                if (issue.Severity == IssueSeverity.Error) return CombatAdmissionError.Value;
            var hull = result.Items["ship"];
            // The captured slice excludes immunity/resistance, scripts and falloff experiments.
            if (hull[872] != 0 || hull[2112] != 1 || !Positive(hull[564]) || !Positive(hull[552]))
                return CombatAdmissionError.Value;
            var modules = new CombatModuleInput[ship.Modules.Count];
            for (var m = 0; m < modules.Length; m++)
            {
                count++;
                var module = ship.Modules[m];
                if (module.Kind != ModuleKind.SensorDamp || module.FitPath is null || !module.Active)
                    return CombatAdmissionError.Value;
                FitItem? item = null;
                foreach (var candidate in fit.Items)
                    if (candidate.Path == module.FitPath) item = candidate;
                if (item is not { Kind: ItemKind.Module, GroupId: 208, Other: -1 }
                    || item.State == ModuleState.Offline) return CombatAdmissionError.Value;
                var recognized = false;
                foreach (var effect in fit.Data.TypeEffects(fit.Data.Type(item.TypeId)))
                    recognized |= effect.IsDefault && effect.EffectId == 6422;
                var a = result.Items[module.FitPath];
                var cycle = a[73] * 1000;
                var delta = ship.Position - ships[1 - s].Position;
                if (!recognized || a[2138] != 2112 || !double.IsFinite(cycle)
                    || cycle < 1000 || cycle > 3_600_000_000 || cycle != Math.Truncate(cycle)
                    || delta.Length() > a[54] || a[309] <= -100 || a[309] >= 0 || a[566] <= -100 || a[566] >= 0)
                    return CombatAdmissionError.Value;
                modules[m] = module with
                {
                    CycleUs = (long)cycle, Range = a[54], CapacitorCost = a[6],
                    Damp = new(a[309], a[566], input.DampStopAtUs.Value),
                };
            }
            ships[s] = ship with
            {
                Modules = modules, CapacitorCapacity = hull[482], CapacitorRechargeSeconds = hull[55] / 1000,
                LockRange = hull[76], SignatureRadius = hull[552],
            };
        }
        return count == 1 ? CombatAdmissionError.None : CombatAdmissionError.Value;
    }

    private static DampReceiver DampReceiverOf(CompiledFit fit)
    {
        var hull = fit.Evaluate().Items["ship"];
        return new(fit.Program!, fit.Slots[new(1, 76)], fit.Slots[new(1, 564)], hull[2112], hull[552]);
    }
}
