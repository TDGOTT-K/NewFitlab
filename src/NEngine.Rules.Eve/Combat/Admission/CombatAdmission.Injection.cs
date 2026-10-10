using NEngine.Dogma.Fit;

namespace NEngine.Rules.Eve.Combat.Admission;

public static partial class CombatAdmission
{
    private static CombatAdmissionError Injection(CombatScenario input, CombatShipInput[] ships, out bool present)
    {
        present = false;
        foreach (var ship in ships)
            foreach (var candidate in ship.Modules) present |= candidate.Kind == ModuleKind.Injection;
        if (!present)
        {
            foreach (var ship in ships)
                if (ship.InjectionFit is not null) return CombatAdmissionError.Value;
            return CombatAdmissionError.None;
        }
        // One fitted stationary injector with finite loaded stock; reload and mixed mechanisms need capture.
        if (ships.Length != 1 || input.Commands is not null) return CombatAdmissionError.Value;
        var source = ships[0];
        var fit = source.InjectionFit;
        if (fit?.Program is null || source.Modules.Count != 1 || source.Motion is not null
            || source.Drone is not null || source.DroneFit is not null || source.NeutralizerFit is not null
            || source.NosFit is not null || source.LockedTargets.Count != 0) return CombatAdmissionError.Value;
        var result = fit.Evaluate();
        foreach (var issue in result.Issues)
            if (issue.Severity == IssueSeverity.Error) return CombatAdmissionError.Value;
        var module = source.Modules[0];
        FitItem? item = null;
        var count = 0;
        foreach (var candidate in fit.Items)
        {
            if (candidate.Kind == ItemKind.Drone) return CombatAdmissionError.Value;
            if (candidate.Kind == ItemKind.Module) count++;
            if (candidate.Path == module.FitPath) item = candidate;
        }
        if (count != 1 || item is not { Kind: ItemKind.Module, GroupId: 76, Other: >= 0 }
            || item.State == ModuleState.Offline || !item.Skills.Contains(3417)) return CombatAdmissionError.Value;
        var charge = fit.Items[item.Other];
        if (charge is not { Kind: ItemKind.Charge, GroupId: 87 } || charge.Other != item.Index)
            return CombatAdmissionError.Value;
        var recognized = false;
        foreach (var effect in fit.Data.TypeEffects(fit.Data.Type(item.TypeId)))
            recognized |= effect.IsDefault && effect.EffectId == 48;
        if (!recognized) return CombatAdmissionError.Value;
        var attributes = result.Items[item.Path!];
        var loaded = result.Items[charge.Path!];
        var cycle = attributes[73] * 1000;
        var reload = attributes[1795] * 1000;
        var volume = loaded[161];
        var capacity = attributes[38];
        if (!Positive(volume) || !Positive(capacity) || volume > 1e9 || capacity > 1e9
            || capacity / volume > 100000 || volume < 1e-27
            || attributes[56] != 1 || !double.IsFinite(cycle) || cycle < 1000 || cycle > 3_600_000_000
            || cycle != Math.Truncate(cycle) || !double.IsFinite(reload) || reload < 1000
            || reload > 3_600_000_000 || reload != Math.Truncate(reload)) return CombatAdmissionError.Value;
        var magazine = (int)decimal.Floor((decimal)capacity / (decimal)volume);
        var hull = result.Items["ship"];
        ships[0] = source with
        {
            CapacitorCapacity = hull[482], CapacitorRechargeSeconds = hull[55] / 1000,
            Modules = [module with
            {
                CycleUs = (long)cycle, Range = 0, CapacitorCost = 0, AmmoPerActivation = 1,
                ReloadCapacity = magazine, ReloadDurationUs = (long)reload,
                Injection = new(loaded[67], charge.TypeId),
            }],
        };
        return CombatAdmissionError.None;
    }
}
