using NEngine.Dogma.Fit;

namespace NEngine.Rules.Eve.Combat.Admission;

public static partial class CombatAdmission
{
    private static IReadOnlyDictionary<CompiledFit, FitResult> EvaluateFits(CombatScenario input)
    {
        // These values belong only to this admission. Several bodies/roles may share one compiled fit.
        var results = new Dictionary<CompiledFit, FitResult>();
        foreach (var ship in input.Ships)
        {
            CompiledFit?[] fits =
            [
                ship.SessionFit, ship.Motion?.Fit, ship.DroneFit, ship.StationFit?.Fit, ship.ReloadFit,
                ship.NeutralizerFit, ship.NosFit, ship.InjectionFit, ship.EcmFit, ship.DampFit,
                ship.DisruptionFit, ship.WarpFit, ship.WebFit, ship.PainterFit, ship.RepairFit,
                ship.RemoteCapacitorFit,
            ];
            foreach (var fit in fits)
                if (fit is not null && !results.ContainsKey(fit)) results.Add(fit, fit.Evaluate());
        }
        return results;
    }
}
