namespace NEngine.Admission.NativeFitting;

public enum EveOrdinaryWeaponReloadPreconditionKind
{
    RequiresSelector,
    TurretChargeConsumptionUnverified,
    ExplicitVolumeRequired,
    OutsideScope,
}

/// <summary>Static classification only; consume at this pair's original final/flight completion point.</summary>
public sealed class EveOrdinaryWeaponReloadPrecondition
{
    internal EveOrdinaryWeaponReloadPrecondition(EveOrdinaryWeaponPairPlan pair,
        EveOrdinaryWeaponReloadPreconditionKind kind)
    { PairPlan = pair; Kind = kind; }

    public EveOrdinaryWeaponPairPlan PairPlan { get; }
    public EveOrdinaryChargePair Pair => PairPlan.Pair;
    public EveOrdinaryChargeCompletedPair CompletedPair => PairPlan.CompletedPair;
    public EveInstallationModule Installation => PairPlan.Installation;
    public EveOrdinaryWeaponReloadPreconditionKind Kind { get; }
    public string? Reason => Kind switch
    {
        EveOrdinaryWeaponReloadPreconditionKind.TurretChargeConsumptionUnverified
            => "TURRET_CHARGE_CONSUMPTION_UNVERIFIED",
        EveOrdinaryWeaponReloadPreconditionKind.ExplicitVolumeRequired => "EXPLICIT_VOLUME_REQUIRED",
        _ => null,
    };
}

public static class EveOrdinaryWeaponReloadPreconditions
{
    public static EveOrdinaryWeaponReloadPrecondition Classify(EveOrdinaryWeaponPairPlan pair)
    {
        var group = pair.Pair.Module.GroupId;
        if (group == 53) return new(pair, EveOrdinaryWeaponReloadPreconditionKind.OutsideScope);
        if (pair.CompletedPair.Family == EveOrdinaryChargeFamily.ConventionalTurret
            && group is not (55 or 74 or 1986))
            return new(pair, EveOrdinaryWeaponReloadPreconditionKind.TurretChargeConsumptionUnverified);
        if (!pair.Pair.Module.Attributes.ContainsKey(38) || !pair.Pair.Charge.Attributes.ContainsKey(161))
            return new(pair, EveOrdinaryWeaponReloadPreconditionKind.ExplicitVolumeRequired);
        return new(pair, EveOrdinaryWeaponReloadPreconditionKind.RequiresSelector);
    }
}
