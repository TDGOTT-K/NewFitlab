using NEngine.Kernel.Attributes;

namespace NEngine.Admission.NativeFitting;

/// <summary>Bound final row and successful, unit-qualified reads; constructed by the internal caller.</summary>
public sealed class EveOrdinaryWeaponReloadInputs
{
    internal EveOrdinaryWeaponReloadInputs(EveOrdinaryCompletedWeaponCheck final,
        EveNativeQualificationRead capacity, EveNativeQualificationRead volume, EveNativeQualificationRead reload)
    {
        Final = final; CapacityRead = capacity; ChargeVolumeRead = volume; ReloadRead = reload;
        Reads = Array.AsReadOnly(new[] { capacity, volume, reload });
    }
    public EveOrdinaryCompletedWeaponCheck Final { get; }
    public EveOrdinaryWeaponPairPlan PairPlan => Final.PairPlan;
    public EveOrdinaryChargePair Pair => Final.Pair;
    public EveInstallationModule Installation => Final.Installation;
    public EveNativeQualificationRead CapacityRead { get; }
    public EveNativeQualificationRead ChargeVolumeRead { get; }
    public EveNativeQualificationRead ReloadRead { get; }
    public IReadOnlyList<EveNativeQualificationRead> Reads { get; }
}

public enum EveOrdinaryWeaponReloadFailureKind
{
    Volume, VolumePrecision, CapacityLimit, CapacityCount, ReloadProjection, ConsumerArithmetic,
}

public sealed record EveOrdinaryWeaponReloadFailure(EveOrdinaryWeaponReloadFailureKind Kind,
    string Code, string Message, double? AttemptedValue = null, AttributeFault ArithmeticFault = AttributeFault.None)
{
    public object? Details => null;
    public object? Issues => null;
}

public sealed class EveOrdinaryWeaponReloadProjection
{
    internal EveOrdinaryWeaponReloadProjection(EveOrdinaryWeaponReloadInputs inputs, int count,
        double reloadSeconds, double dps)
    {
        MagazineCubicMeters = inputs.CapacityRead.Value!.Value;
        ChargeCubicMeters = inputs.ChargeVolumeRead.Value!.Value;
        MagazineCharges = count; ReloadSeconds = reloadSeconds; ColdSustainedDps = dps;
        var module = inputs.Pair.Module.Id; var charge = inputs.Pair.Charge.Id;
        AttributeKeys = Array.AsReadOnly(new[]
            { module + "/38", charge + "/161", module + "/1795", module + "/56", module + "/51" });
    }
    public double MagazineCubicMeters { get; }
    public double ChargeCubicMeters { get; }
    public int MagazineCharges { get; }
    public double ReloadSeconds { get; }
    public double ColdSustainedDps { get; }
    public IReadOnlyList<string> AttributeKeys { get; }
    public string Scope => "one_consumed_charge_per_activation_full_magazines_unlimited_reserve_no_target_application";
    public string RuleVersion => "eve-static-reload-v1";
}

/// <summary>Local numeric rule outcome, without Host routing or user-session completion.</summary>
public sealed class EveOrdinaryWeaponReloadResult
{
    internal EveOrdinaryWeaponReloadResult(EveOrdinaryWeaponReloadInputs inputs,
        EveOrdinaryWeaponReloadProjection? projection, EveOrdinaryWeaponReloadFailure? failure)
    { Inputs = inputs; Projection = projection; Failure = failure; }
    public EveOrdinaryWeaponReloadInputs Inputs { get; }
    public EveOrdinaryCompletedWeaponCheck Final => Inputs.Final;
    public EveOrdinaryWeaponPairPlan PairPlan => Inputs.PairPlan;
    public EveOrdinaryChargePair Pair => Inputs.Pair;
    public EveInstallationModule Installation => Inputs.Installation;
    public IReadOnlyList<EveNativeQualificationRead> Reads => Inputs.Reads;
    public bool Succeeded => Failure is null;
    public EveOrdinaryWeaponReloadProjection? Projection { get; }
    public EveOrdinaryWeaponReloadFailure? Failure { get; }
}
