using NEngine.Rules.Eve.Combat.Fitted;

namespace NEngine.Rules.Eve.Combat.Admission;

public static partial class CombatAdmission
{
    // Existing fixture families select their already-admitted fit here, never in runtime consumers.
    // Motion-only fixtures still own scalar targeting/signature evidence (not fitted hull replacements).
    private static FittedDefinition? Fitted(CombatShipInput ship)
    {
        var ewar = ship.SessionFit ?? ship.DampFit ?? ship.DisruptionFit ?? ship.WarpFit ?? ship.WebFit
            ?? ship.PainterFit
            ?? ship.RepairFit ?? ship.RemoteCapacitorFit;
        var fit = ship.StationFit?.Fit ?? ewar ?? ship.Motion?.Fit;
        if (fit is null) return null;
        int Slot(int attribute) => fit.Slots.TryGetValue(new(1, attribute), out var slot) ? slot : -1;
        return new FittedDefinition(fit.Program!, Slot(37), Slot(70), Slot(4),
            ewar is null && ship.StationFit is null ? -1 : Slot(76),
            ship.SessionFit is null && ship.DampFit is null && ship.StationFit is null ? -1 : Slot(564),
            ewar is null && ship.StationFit is null ? -1 : Slot(552),
            ship.SessionFit is null && ship.WarpFit is null ? -1 : Slot(104))
        {
            MaxLockTargets = fit.Evaluate().Stats["lock.max_targets"],
            AssistanceImpedanceSlot = Slot(2116),
            WarpBaseSpeedSlot = Slot(1281), WarpMultiplierSlot = Slot(600), WarpCostSlot = Slot(153),
        };
    }
}
