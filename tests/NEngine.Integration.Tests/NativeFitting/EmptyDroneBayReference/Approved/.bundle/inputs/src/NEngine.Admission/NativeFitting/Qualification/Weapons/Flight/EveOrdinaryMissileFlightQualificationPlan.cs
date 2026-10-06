namespace NEngine.Admission.NativeFitting;

public sealed class EveOrdinaryMissileFlightPairPlan
{
    private EveOrdinaryMissileFlightPairPlan(EveOrdinaryWeaponPairPlan final, int offset,
        List<EveOrdinaryWeaponRoot> roots)
    { FinalPairPlan = final; RootOffset = offset; Roots = roots.AsReadOnly(); }

    public EveOrdinaryWeaponPairPlan FinalPairPlan { get; }
    public EveOrdinaryChargeCompletedPair CompletedPair => FinalPairPlan.CompletedPair;
    public EveOrdinaryChargePair Pair => FinalPairPlan.Pair;
    public EveInstallationModule Installation => FinalPairPlan.Installation;
    public int RootOffset { get; }
    public int RootCount => Roots.Count;
    public IReadOnlyList<EveOrdinaryWeaponRoot> Roots { get; }

    internal static EveOrdinaryMissileFlightPairPlan Append(EveOrdinaryWeaponPairPlan final,
        List<EveNativeQualificationRoot> allRoots)
    {
        var roots = new List<EveOrdinaryWeaponRoot>();
        foreach (var (attribute, unit) in new[] { (37, 11), (281, 101), (9, 113), (552, 1) })
            roots.Add(new(new(final.Pair.Charge.Id, attribute), unit));
        var result = new EveOrdinaryMissileFlightPairPlan(final, allRoots.Count, roots);
        foreach (var root in roots) allRoots.Add(root.Root);
        return result;
    }
}

public sealed class EveOrdinaryMissileFlightQualificationPlan
{
    internal EveOrdinaryMissileFlightQualificationPlan(List<EveOrdinaryMissileFlightPairPlan> pairs)
        => Pairs = pairs.AsReadOnly();
    public IReadOnlyList<EveOrdinaryMissileFlightPairPlan> Pairs { get; }
}
