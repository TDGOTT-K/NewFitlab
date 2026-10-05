using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

public enum EveOrdinaryQualificationPlanningFailure
{
    ApplicationRejected, InstallationMissing, InstallationRejected, InstanceBinding, RigSizeDefinition, Roots,
    ChargeMissing, ChargeScope, ChargeRejected, ChargeBinding,
}

public sealed record EveOrdinaryQualificationPlanningError(EveOrdinaryQualificationPlanningFailure Category,
    string Path, EveNativeQualificationRootError? RootError = null);

public sealed record EveOrdinaryQualificationPlanningResult(EveOrdinaryQualificationPlan? Plan,
    EveOrdinaryQualificationPlanningError? Error)
{
    public bool Succeeded => Plan is not null;
}

/// <summary>Cold, bounded rules derived only from a successful original installation application.</summary>
public sealed class EveOrdinaryQualificationPlan
{
    internal EveOrdinaryQualificationPlan(EveOrdinaryEffectResult application,
        AdmittedEveNativeQualificationRootPlan roots, EveAttributeMetadata? rigSize, int rigCount,
        EveOrdinaryGroupQualificationPlan? groups)
        : this(application, roots, rigSize, rigCount, groups, null) { }

    internal EveOrdinaryQualificationPlan(EveOrdinaryEffectResult application,
        AdmittedEveNativeQualificationRootPlan roots, EveAttributeMetadata? rigSize, int rigCount,
        EveOrdinaryGroupQualificationPlan? groups, EveOrdinaryWeaponQualificationPlan? weapons)
        : this(application, roots, rigSize, rigCount, groups, weapons, null) { }

    internal EveOrdinaryQualificationPlan(EveOrdinaryEffectResult application,
        AdmittedEveNativeQualificationRootPlan roots, EveAttributeMetadata? rigSize, int rigCount,
        EveOrdinaryGroupQualificationPlan? groups, EveOrdinaryWeaponQualificationPlan? weapons,
        EveOrdinaryMissileFlightQualificationPlan? flights)
        : this(application, roots, rigSize, rigCount, groups, weapons, flights, null) { }

    internal EveOrdinaryQualificationPlan(EveOrdinaryEffectResult application,
        AdmittedEveNativeQualificationRootPlan roots, EveAttributeMetadata? rigSize, int rigCount,
        EveOrdinaryGroupQualificationPlan? groups, EveOrdinaryWeaponQualificationPlan? weapons,
        EveOrdinaryMissileFlightQualificationPlan? flights, EveOrdinaryWeaponTailQualificationPlan? tails)
        : this(application, roots, rigSize, rigCount, groups, weapons, flights, tails, false) { }

    internal EveOrdinaryQualificationPlan(EveOrdinaryEffectResult application,
        AdmittedEveNativeQualificationRootPlan roots, EveAttributeMetadata? rigSize, int rigCount,
        EveOrdinaryGroupQualificationPlan? groups, EveOrdinaryWeaponQualificationPlan? weapons,
        EveOrdinaryMissileFlightQualificationPlan? flights, EveOrdinaryWeaponTailQualificationPlan? tails,
        bool emptyDroneResources)
        : this(application, roots, rigSize, rigCount, groups, weapons, flights, tails, emptyDroneResources,
            false) { }

    internal EveOrdinaryQualificationPlan(EveOrdinaryEffectResult application,
        AdmittedEveNativeQualificationRootPlan roots, EveAttributeMetadata? rigSize, int rigCount,
        EveOrdinaryGroupQualificationPlan? groups, EveOrdinaryWeaponQualificationPlan? weapons,
        EveOrdinaryMissileFlightQualificationPlan? flights, EveOrdinaryWeaponTailQualificationPlan? tails,
        bool emptyDroneResources, bool emptyDroneBay)
    {
        Application = application; RootPlan = roots; RigSize = rigSize;
        RigCount = rigCount; GroupPlan = groups;
        WeaponPlan = weapons;
        FlightPlan = flights;
        TailPlan = tails;
        EmptyDroneResources = emptyDroneResources;
        EmptyDroneBay = emptyDroneBay;
    }

    public EveOrdinaryEffectResult Application { get; }
    public EveFitInstancePlan InstancePlan => Application.Plan!.InstancePlan;
    public EveInstallationValidationResult InstallationValidation => Application.InstallationValidation!;
    public IReadOnlyList<EveInstallationSlotDescription> Slots => InstallationValidation.Slots;
    public AdmittedEveNativeQualificationRootPlan RootPlan { get; }
    public EveAttributeMetadata? RigSize { get; }
    public EveOrdinaryGroupQualificationPlan? GroupPlan { get; }
    public EveOrdinaryWeaponQualificationPlan? WeaponPlan { get; }
    public EveOrdinaryMissileFlightQualificationPlan? FlightPlan { get; }
    public EveOrdinaryWeaponTailQualificationPlan? TailPlan { get; }
    internal int RigCount { get; }
    internal bool EmptyDroneResources { get; }
    internal bool EmptyDroneBay { get; }
}

public static class EveOrdinaryQualificationPlanning
{
    public static EveOrdinaryQualificationPlanningResult Create(EveOrdinaryEffectResult application)
        => CreateCore(application, false);

    public static EveOrdinaryQualificationPlanningResult CreateWithGroups(EveOrdinaryEffectResult application)
        => CreateCore(application, true);

    public static EveOrdinaryQualificationPlanningResult CreateWithGroupsAndWeapons(
        EveOrdinaryEffectResult application, EveOrdinaryChargeResult chargeValidation)
        => CreateCore(application, true, chargeValidation, true);

    public static EveOrdinaryQualificationPlanningResult CreateWithGroupsAndWeaponFlights(
        EveOrdinaryEffectResult application, EveOrdinaryChargeResult chargeValidation)
        => CreateCore(application, true, chargeValidation, true, true);

    public static EveOrdinaryQualificationPlanningResult CreateWithGroupsAndWeaponTails(
        EveOrdinaryEffectResult application, EveOrdinaryChargeResult chargeValidation)
        => CreateCore(application, true, chargeValidation, true, true, true);

    public static EveOrdinaryQualificationPlanningResult CreateWithGroupsWeaponTailsAndEmptyDroneResources(
        EveOrdinaryEffectResult application, EveOrdinaryChargeResult chargeValidation)
        => CreateCore(application, true, chargeValidation, true, true, true, true);

    public static EveOrdinaryQualificationPlanningResult CreateWithGroupsWeaponTailsAndEmptyDroneBay(
        EveOrdinaryEffectResult application, EveOrdinaryChargeResult chargeValidation)
        => CreateCore(application, true, chargeValidation, true, true, true, true, true);

    private static EveOrdinaryQualificationPlanningResult CreateCore(EveOrdinaryEffectResult application,
        bool withGroups, EveOrdinaryChargeResult? chargeValidation = null, bool withWeapons = false,
        bool withFlights = false, bool withTails = false, bool emptyDroneResources = false,
        bool emptyDroneBay = false)
    {
        if (application?.Plan is null || application.Error is not null)
            return Fail(EveOrdinaryQualificationPlanningFailure.ApplicationRejected, "application");
        var installation = application.InstallationValidation;
        if (installation is null)
            return Fail(EveOrdinaryQualificationPlanningFailure.InstallationMissing, "installationValidation");
        if (!installation.Succeeded)
            return Fail(EveOrdinaryQualificationPlanningFailure.InstallationRejected, "installationValidation");
        var instances = application.Plan.InstancePlan;
        if (!ReferenceEquals(instances, installation.Instances))
            return Fail(EveOrdinaryQualificationPlanningFailure.InstanceBinding, "installationValidation/instances");
        if (withWeapons)
        {
            if (chargeValidation is null)
                return Fail(EveOrdinaryQualificationPlanningFailure.ChargeMissing, "chargeValidation");
            if (chargeValidation.Scope != EveOrdinaryChargeScope.RawConventionalWeaponChargePairAndWeaponSources)
                return Fail(EveOrdinaryQualificationPlanningFailure.ChargeScope, "chargeValidation/scope");
            if (chargeValidation.Status != EveOrdinaryChargeStatus.LimitedComplete)
                return Fail(EveOrdinaryQualificationPlanningFailure.ChargeRejected, "chargeValidation/status");
            if (!ReferenceEquals(instances, chargeValidation.Plan))
                return Fail(EveOrdinaryQualificationPlanningFailure.ChargeBinding, "chargeValidation/plan");
        }
        var rigCount = installation.Slots.Count(s => s.MarkerReference.EffectId == 2663);
        EveAttributeMetadata? rigSize = null;
        if (rigCount != 0)
        {
            var definitions = instances.Definitions.Where(d => d.Name == "rigSize").ToArray();
            if (definitions.Length != 1)
                return Fail(EveOrdinaryQualificationPlanningFailure.RigSizeDefinition, "definitions/rigSize");
            rigSize = definitions[0];
        }
        var roots = new List<EveNativeQualificationRoot>();
        foreach (var slot in installation.Slots)
        {
            roots.Add(new("ship", slot.CapacityAttributeId));
            if (slot.Slot != EveInstallationSlot.Rig) continue;
            roots.Add(new("ship", rigSize!.Record.Id));
            roots.Add(new(slot.Origin.Module.Id, rigSize.Record.Id));
        }
        var groups = withGroups ? EveOrdinaryGroupQualificationPlan.Create(installation) : null;
        groups?.AppendRoots(roots);
        roots.Add(new("ship", 49)); roots.Add(new("ship", 48));
        roots.Add(new("ship", 15)); roots.Add(new("ship", 11));
        foreach (var slot in installation.Slots)
            if (slot.MarkerReference.EffectId == 2663) roots.Add(new(slot.Origin.Module.Id, 1153));
        roots.Add(new("ship", 1132));
        var flightPairs = withFlights ? new List<EveOrdinaryMissileFlightPairPlan>() : null;
        var tailPairs = withTails ? new List<EveOrdinaryWeaponTailPairPlan>() : null;
        var spans = new List<EveNativeReloadRootSpan>();
        var weapons = withWeapons
            ? EveOrdinaryWeaponQualificationPlan.Create(chargeValidation!, installation, roots,
                flightPairs, tailPairs, spans) : null;
        var flights = flightPairs is null ? null : new EveOrdinaryMissileFlightQualificationPlan(flightPairs);
        var tails = tailPairs is null ? null : new EveOrdinaryWeaponTailQualificationPlan(tailPairs);
        if (emptyDroneResources)
        {
            roots.Add(new("pilot", 352)); roots.Add(new("ship", 283)); roots.Add(new("ship", 1271));
        }
        if (emptyDroneBay)
        {
            roots.Add(new("pilot", 458)); roots.Add(new("ship", 283)); roots.Add(new("ship", 1271));
        }
        var admission = withTails ? EveNativeQualificationRootAdmission.AdmitWithReloadSpans(instances, roots, spans)
            : EveNativeQualificationRootAdmission.Admit(instances, roots);
        return admission.Plan is { } admitted
            ? new(new(application, admitted, rigSize, rigCount, groups, weapons, flights, tails,
                emptyDroneResources, emptyDroneBay), null)
            : new(null, new(EveOrdinaryQualificationPlanningFailure.Roots, admission.Error!.Path, admission.Error));
    }

    private static EveOrdinaryQualificationPlanningResult Fail(EveOrdinaryQualificationPlanningFailure kind,
        string path) => new(null, new(kind, path));
}
