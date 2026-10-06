namespace NEngine.Admission.NativeFitting;

public sealed class EveOrdinaryWeaponTailPairPlan
{
    private EveOrdinaryWeaponTailPairPlan(EveOrdinaryWeaponReloadPrecondition precondition,
        EveOrdinaryMissileFlightPairPlan? flight, int offset, List<EveOrdinaryWeaponRoot> roots)
    { Precondition = precondition; FlightPlan = flight; RootOffset = offset; Roots = roots.AsReadOnly(); }

    public EveOrdinaryWeaponReloadPrecondition Precondition { get; }
    public EveOrdinaryWeaponPairPlan PairPlan => Precondition.PairPlan;
    public EveOrdinaryMissileFlightPairPlan? FlightPlan { get; }
    public int RootOffset { get; }
    public int RootCount => Roots.Count;
    public IReadOnlyList<EveOrdinaryWeaponRoot> Roots { get; }

    internal static EveOrdinaryWeaponTailPairPlan Append(EveOrdinaryWeaponPairPlan pair,
        EveOrdinaryMissileFlightPairPlan? flight, List<EveNativeQualificationRoot> allRoots,
        List<EveNativeReloadRootSpan> spans)
    {
        var precondition = EveOrdinaryWeaponReloadPreconditions.Classify(pair);
        var roots = new List<EveOrdinaryWeaponRoot>();
        var offset = allRoots.Count;
        if (precondition.Kind == EveOrdinaryWeaponReloadPreconditionKind.RequiresSelector)
        {
            var module = pair.Pair.Module.Id; var charge = pair.Pair.Charge.Id;
            roots.Add(new(new(module, 56), null)); roots.Add(new(new(module, 38), 9));
            roots.Add(new(new(charge, 161), 9)); roots.Add(new(new(module, 1795), 101));
            spans.Add(new(offset, module, charge));
            foreach (var root in roots) allRoots.Add(root.Root);
        }
        return new(precondition, flight, offset, roots);
    }
}

public sealed class EveOrdinaryWeaponTailQualificationPlan
{
    internal EveOrdinaryWeaponTailQualificationPlan(List<EveOrdinaryWeaponTailPairPlan> pairs)
        => Pairs = pairs.AsReadOnly();
    public IReadOnlyList<EveOrdinaryWeaponTailPairPlan> Pairs { get; }
}
