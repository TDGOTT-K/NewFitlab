using NEngine.Dogma.Fit;
using NEngine.Rules.Eve.Combat.Ecm;

namespace NEngine.Rules.Eve.Combat.Admission;

public static partial class CombatAdmission
{
    private static CombatAdmissionError EcmModules(CombatScenario input, CombatShipInput[] ships, out bool present)
    {
        present = false;
        foreach (var ship in ships)
            foreach (var module in ship.Modules) present |= module.Kind == ModuleKind.Ecm;
        if (!present)
        {
            foreach (var ship in ships)
                if (ship.EcmFit is not null) return CombatAdmissionError.Value;
            return CombatAdmissionError.None;
        }
        // One fitted source/recipient experiment; no other gameplay or autonomous targeting is admitted.
        if (ships.Length != 2 || input.Commands is not null) return CombatAdmissionError.Value;
        var moduleCount = 0;
        for (var s = 0; s < ships.Length; s++)
        {
            var ship = ships[s];
            var fit = ship.EcmFit;
            if (fit?.Program is null || ship.Motion is not null || ship.Velocity != Vec3.Zero
                || ship.Drone is not null || ship.DroneFit is not null || ship.NeutralizerFit is not null
                || ship.NosFit is not null || ship.InjectionFit is not null) return CombatAdmissionError.Value;
            var result = fit.Evaluate();
            foreach (var issue in result.Issues)
                if (issue.Severity == IssueSeverity.Error) return CombatAdmissionError.Value;
            if (Receiver(result) is null) return CombatAdmissionError.Value;
            var hull = result.Items["ship"];
            var modules = new CombatModuleInput[ship.Modules.Count];
            for (var m = 0; m < modules.Length; m++)
            {
                moduleCount++;
                var module = ship.Modules[m];
                if (module.Kind != ModuleKind.Ecm || module.FitPath is null) return CombatAdmissionError.Value;
                FitItem? item = null;
                foreach (var candidate in fit.Items)
                    if (candidate.Path == module.FitPath) item = candidate;
                if (item is not { Kind: ItemKind.Module, GroupId: 201 } || item.State == ModuleState.Offline
                    || !item.Skills.Contains(3427)) return CombatAdmissionError.Value;
                var recognized = false;
                foreach (var effect in fit.Data.TypeEffects(fit.Data.Type(item.TypeId)))
                    recognized |= effect.IsDefault && effect.EffectId == 6470;
                if (!recognized) return CombatAdmissionError.Value;
                var attributes = result.Items[module.FitPath];
                var cycle = attributes[73] * 1000;
                if (!double.IsFinite(cycle) || cycle < 1000 || cycle > 3_600_000_000
                    || cycle != Math.Truncate(cycle) || attributes[2138] != 2253)
                    return CombatAdmissionError.Value;
                modules[m] = module with
                {
                    CycleUs = (long)cycle, Range = attributes[54], CapacitorCost = attributes[6],
                    Ecm = new(attributes[241], attributes[239], attributes[240], attributes[238], attributes[2044]),
                };
            }
            ships[s] = ship with
            {
                Modules = modules, CapacitorCapacity = hull[482], CapacitorRechargeSeconds = hull[55] / 1000,
                LockRange = hull[76],
            };
        }
        return moduleCount == 1 ? CombatAdmissionError.None : CombatAdmissionError.Value;
    }

    private static EcmReceiverParameters? Receiver(FitResult result)
    {
        var hull = result.Items["ship"];
        var channel = SensorChannel.Radar;
        var strength = 0d;
        var positives = 0;
        for (var i = 0; i < 4; i++)
        {
            if (!hull.TryGetValue(208 + i, out var value)) return null;
            if (!NonNegative(value)) return null;
            if (value == 0) continue;
            positives++;
            channel = (SensorChannel)i;
            strength = value;
        }
        return positives == 1 && hull.TryGetValue(2253, out var multiplier) && NonNegative(multiplier)
            && multiplier <= 1 && hull.TryGetValue(872, out var disallowed)
            ? new(channel, strength, multiplier, disallowed == 0) : null;
    }
}
