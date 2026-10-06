namespace NEngine.Admission.NativeFitting;

/// <summary>One complete ordinary pair tail; reads belong only to its selector/reload stage.</summary>
public sealed class EveOrdinaryCompletedWeaponTail
{
    internal EveOrdinaryCompletedWeaponTail(EveOrdinaryWeaponTailPairPlan plan,
        EveOrdinaryCompletedWeaponCheck final, EveOrdinaryCompletedMissileFlight? flight,
        EveOrdinaryWeaponReloadResult? reload, string? reason, double dps,
        List<EveNativeQualificationRead> reads)
    {
        TailPlan = plan; Final = final; Flight = flight; Reload = reload;
        Reason = reason; NominalDps = dps; Reads = reads.AsReadOnly();
    }
    public EveOrdinaryWeaponTailPairPlan TailPlan { get; }
    public EveOrdinaryWeaponPairPlan PairPlan => TailPlan.PairPlan;
    public EveOrdinaryChargeCompletedPair CompletedPair => PairPlan.CompletedPair;
    public EveOrdinaryChargePair Pair => PairPlan.Pair;
    public EveInstallationModule Installation => PairPlan.Installation;
    public EveOrdinaryCompletedWeaponCheck Final { get; }
    public EveOrdinaryCompletedMissileFlight? Flight { get; }
    public EveOrdinaryWeaponReloadResult? Reload { get; }
    public string? Reason { get; }
    public double NominalDps { get; }
    public IReadOnlyList<EveNativeQualificationRead> Reads { get; }
}
