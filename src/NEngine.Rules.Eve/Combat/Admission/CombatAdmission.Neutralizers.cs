using NEngine.Dogma.Fit;

namespace NEngine.Rules.Eve.Combat.Admission;

public static partial class CombatAdmission
{
    private static CombatAdmissionError Neutralizers(CombatScenario input, CombatShipInput[] ships, out bool present)
    {
        present = false;
        foreach (var ship in ships)
            foreach (var module in ship.Modules) present |= module.Kind == ModuleKind.Neutralizer;
        if (!present)
        {
            foreach (var ship in ships)
                if (ship.NeutralizerFit is not null) return CombatAdmissionError.Value;
            return CombatAdmissionError.None;
        }
        // C6 is a captured stationary two-hull experiment; mixed mechanisms require another reference.
        if (ships.Length != 2 || input.Commands is not null) return CombatAdmissionError.Value;
        for (var s = 0; s < ships.Length; s++)
        {
            var ship = ships[s];
            var fit = ship.NeutralizerFit;
            if (fit?.Program is null || ship.Motion is not null || ship.Drone is not null
                || ship.DroneFit is not null || ship.NosFit is not null) return CombatAdmissionError.Value;
            var result = fit.Evaluate();
            foreach (var issue in result.Issues)
                if (issue.Severity == IssueSeverity.Error) return CombatAdmissionError.Value;
            var hull = result.Items["ship"];
            if (!hull.TryGetValue(2045, out var resistance) || !NonNegative(resistance) || resistance > 1)
                return CombatAdmissionError.Value;
            var modules = new CombatModuleInput[ship.Modules.Count];
            var paths = new HashSet<string>(StringComparer.Ordinal);
            for (var m = 0; m < modules.Length; m++)
            {
                var module = ship.Modules[m];
                if (module.Kind != ModuleKind.Neutralizer || module.FitPath is null
                    || !paths.Add(module.FitPath)) return CombatAdmissionError.Value;
                FitItem? item = null;
                foreach (var candidate in fit.Items)
                    if (candidate.Path == module.FitPath) item = candidate;
                if (item is not { Kind: ItemKind.Module, GroupId: 71 } || item.State == ModuleState.Offline
                    || !item.Skills.Contains(3423)) return CombatAdmissionError.Value;
                var recognized = false;
                foreach (var effect in fit.Data.TypeEffects(fit.Data.Type(item.TypeId)))
                    recognized |= effect.IsDefault && effect.EffectId == 6187;
                if (!recognized) return CombatAdmissionError.Value;
                var attributes = result.Items[module.FitPath];
                var cycle = attributes[73] * 1000;
                if (!double.IsFinite(cycle) || cycle < 1000 || cycle > 3_600_000_000
                    || cycle != Math.Truncate(cycle)) return CombatAdmissionError.Value;
                modules[m] = module with
                {
                    CycleUs = (long)cycle, Range = attributes[54], CapacitorCost = attributes[6],
                    Neutralizer = new(attributes[97], attributes[2044]),
                };
            }
            ships[s] = ship with
            {
                Modules = modules, CapacitorCapacity = hull[482], CapacitorRechargeSeconds = hull[55] / 1000,
            };
        }
        return CombatAdmissionError.None;
    }
}
