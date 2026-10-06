using NEngine.Kernel.Attributes;

namespace NEngine.Admission.NativeFitting;

public enum EveOrdinaryWeaponOperation { None, FiniteMultiply, OrderedSumFinite, FiniteDivide }

public sealed class EveOrdinaryWeaponFailureContext
{
    internal EveOrdinaryWeaponFailureContext(EveOrdinaryWeaponPairPlan pair,
        EveOrdinaryWeaponOperation operation, IReadOnlyList<EveNativeQualificationRead> reads,
        double[] operands, double? value, AttributeFault fault)
    {
        PairPlan = pair; Operation = operation; OperandReads = Array.AsReadOnly(reads.ToArray());
        Operands = Array.AsReadOnly(operands); AttemptedValue = value; ArithmeticFault = fault;
    }
    public EveOrdinaryWeaponPairPlan PairPlan { get; }
    public EveOrdinaryChargePair Pair => PairPlan.Pair;
    public EveOrdinaryWeaponOperation Operation { get; }
    public IReadOnlyList<EveNativeQualificationRead> OperandReads { get; }
    public IReadOnlyList<double> Operands { get; }
    public double? AttemptedValue { get; }
    public AttributeFault ArithmeticFault { get; }
}

public sealed record EveOrdinaryTurretParameters(double OptimalRange, double Tracking,
    double SignatureResolution, double Falloff);
public sealed record EveOrdinaryMissileParameters(double ExplosionRadius, double ExplosionVelocity,
    double DamageReductionFactor);

public sealed class EveOrdinaryCompletedWeaponCheck
{
    internal EveOrdinaryCompletedWeaponCheck(EveOrdinaryWeaponPairPlan pair, double[] components,
        double cycle, double volley, EveOrdinaryTurretParameters? turret, EveOrdinaryMissileParameters? missile,
        List<EveNativeQualificationRead> reads)
    {
        PairPlan = pair; Components = Array.AsReadOnly(components); CycleSeconds = cycle; VolleyDamage = volley;
        Turret = turret; Missile = missile; Reads = reads.AsReadOnly();
    }
    public EveOrdinaryWeaponPairPlan PairPlan { get; }
    public EveOrdinaryChargeCompletedPair CompletedPair => PairPlan.CompletedPair;
    public EveOrdinaryChargePair Pair => PairPlan.Pair;
    public EveInstallationModule Installation => PairPlan.Installation;
    // EM, explosive, kinetic, thermal, in the original attribute order 114/116/117/118.
    public IReadOnlyList<double> Components { get; }
    public double CycleSeconds { get; }
    public double VolleyDamage { get; }
    public EveOrdinaryTurretParameters? Turret { get; }
    public EveOrdinaryMissileParameters? Missile { get; }
    public IReadOnlyList<EveNativeQualificationRead> Reads { get; }
}
