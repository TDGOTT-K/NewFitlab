using NEngine.Kernel.Attributes;

namespace NEngine.Admission.NativeFitting;

public sealed record EveOrdinaryMissileNominalPathResult(double Value, AttributeFault Fault)
{
    public bool Succeeded => Fault == AttributeFault.None;
    public string? Code => Succeeded ? null : "NON_FINITE";
    public string? Message => Succeeded ? null : "Non-finite number.";
    public object? Details => null;
    public object? Issues => null;
}

public sealed class EveOrdinaryCompletedMissileFlight
{
    internal EveOrdinaryCompletedMissileFlight(EveOrdinaryMissileFlightPairPlan plan,
        EveOrdinaryCompletedWeaponCheck final, double speed, double lifetime, double hp, double signature,
        List<EveNativeQualificationRead> reads)
    {
        PairPlan = plan; FinalWeapon = final; SpeedMetersPerSecond = speed; LifetimeSeconds = lifetime;
        HitPoints = hp; SignatureRadiusMeters = signature; Reads = reads.AsReadOnly();
    }
    public EveOrdinaryMissileFlightPairPlan PairPlan { get; }
    public EveOrdinaryCompletedWeaponCheck FinalWeapon { get; }
    public EveOrdinaryChargeCompletedPair CompletedPair => PairPlan.CompletedPair;
    public EveOrdinaryChargePair Pair => PairPlan.Pair;
    public EveInstallationModule Installation => PairPlan.Installation;
    public double SpeedMetersPerSecond { get; }
    public double LifetimeSeconds { get; }
    public double HitPoints { get; }
    public double SignatureRadiusMeters { get; }
    public IReadOnlyList<EveNativeQualificationRead> Reads { get; }
    public EveOrdinaryMissileNominalPathResult NominalPath
    {
        get
        {
            var fault = AttributeScalarArithmetic.FiniteMultiply(SpeedMetersPerSecond, LifetimeSeconds, out var value);
            return new(value, fault);
        }
    }
}
