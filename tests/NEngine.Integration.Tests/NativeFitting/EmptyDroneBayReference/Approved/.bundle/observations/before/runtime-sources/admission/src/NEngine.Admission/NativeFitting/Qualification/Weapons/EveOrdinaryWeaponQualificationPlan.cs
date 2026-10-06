namespace NEngine.Admission.NativeFitting;

public sealed record EveOrdinaryWeaponRoot(EveNativeQualificationRoot Root, int? ExpectedUnit);

public sealed class EveOrdinaryWeaponPairPlan
{
    internal EveOrdinaryWeaponPairPlan(EveOrdinaryChargeCompletedPair pair, EveInstallationModule installation,
        int offset, List<EveOrdinaryWeaponRoot> roots)
    { CompletedPair = pair; Installation = installation; RootOffset = offset; Roots = roots.AsReadOnly(); }
    public EveOrdinaryChargeCompletedPair CompletedPair { get; }
    public EveOrdinaryChargePair Pair => CompletedPair.Pair;
    public EveInstallationModule Installation { get; }
    public int RootOffset { get; }
    public int RootCount => Roots.Count;
    public IReadOnlyList<EveOrdinaryWeaponRoot> Roots { get; }
}

public sealed class EveOrdinaryWeaponQualificationPlan
{
    private EveOrdinaryWeaponQualificationPlan(EveOrdinaryChargeResult charge,
        List<EveOrdinaryWeaponPairPlan> pairs)
    { ChargeValidation = charge; Pairs = pairs.AsReadOnly(); }
    public EveOrdinaryChargeResult ChargeValidation { get; }
    public IReadOnlyList<EveOrdinaryWeaponPairPlan> Pairs { get; }

    internal static EveOrdinaryWeaponQualificationPlan Create(EveOrdinaryChargeResult charge,
        EveInstallationValidationResult installation, List<EveNativeQualificationRoot> allRoots)
        => Create(charge, installation, allRoots, null);

    internal static EveOrdinaryWeaponQualificationPlan Create(EveOrdinaryChargeResult charge,
        EveInstallationValidationResult installation, List<EveNativeQualificationRoot> allRoots,
        List<EveOrdinaryMissileFlightPairPlan>? flights)
        => Create(charge, installation, allRoots, flights, null, null);

    internal static EveOrdinaryWeaponQualificationPlan Create(EveOrdinaryChargeResult charge,
        EveInstallationValidationResult installation, List<EveNativeQualificationRoot> allRoots,
        List<EveOrdinaryMissileFlightPairPlan>? flights, List<EveOrdinaryWeaponTailPairPlan>? tails,
        List<EveNativeReloadRootSpan>? spans)
    {
        var pairs = new List<EveOrdinaryWeaponPairPlan>();
        foreach (var completed in charge.CompletedPairs)
        {
            var pair = completed.Pair;
            if (!pair.Module.Online) continue;
            var origin = installation.Slots.Single(s => s.Origin.InstanceIndex == pair.ModuleInstanceIndex
                && ReferenceEquals(s.Origin.Module, pair.Module)).Origin;
            var turret = completed.Family == EveOrdinaryChargeFamily.ConventionalTurret;
            var roots = new List<EveOrdinaryWeaponRoot>();
            foreach (var attribute in new[] { 114, 116, 117, 118 })
            {
                Add(pair.Charge.Id, attribute, 113);
                if (turret) Add(pair.Module.Id, 64, 104);
            }
            Add(pair.Module.Id, 51, 101);
            if (turret)
            {
                Add(pair.Module.Id, 54, 1); Add(pair.Module.Id, 160, null);
                Add(pair.Module.Id, 620, 1); Add(pair.Module.Id, 158, 1);
            }
            else
            {
                Add(pair.Charge.Id, 654, 1); Add(pair.Charge.Id, 653, 10); Add(pair.Charge.Id, 1353, null);
            }
            var planned = new EveOrdinaryWeaponPairPlan(completed, origin, allRoots.Count, roots);
            pairs.Add(planned);
            foreach (var root in roots) allRoots.Add(root.Root);
            EveOrdinaryMissileFlightPairPlan? flight = null;
            if (!turret && flights is not null)
            {
                flight = EveOrdinaryMissileFlightPairPlan.Append(planned, allRoots);
                flights.Add(flight);
            }
            if (tails is not null) tails.Add(EveOrdinaryWeaponTailPairPlan.Append(planned, flight, allRoots, spans!));
            void Add(string item, int attribute, int? unit) => roots.Add(new(new(item, attribute), unit));
        }
        return new(charge, pairs);
    }
}
