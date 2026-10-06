using NEngine.Admission.NativeFitting;

namespace NEngine.Host.Static.Output;

internal static partial class OrdinaryProjection
{
    internal static object? Qualification(EveOrdinaryQualificationResult? r, EveNativeQueryEvaluation? evaluation)
    {
        if (r is null) return null;
        var result = (Dictionary<string, object?>)J(("plan", J(("rootPlanSha256", r.Plan.RootPlan.RootPlanSha256),
            ("inputSha256", r.Plan.InstancePlan.InputSha256),
            ("binding", EveNativeStaticOutput.Binding(r.Plan.InstancePlan.Binding)),
            ("subsetSha256", r.Plan.InstancePlan.SubsetSha256),
            ("sourceManifestSha256", r.Plan.InstancePlan.SourceManifestSha256))),
            ("scope", r.Scope), ("isComplete", r.IsComplete),
            ("permitsUserReads", r.PermitsUserReads), ("failure", Failure(r.Failure)),
            ("diagnostics", r.Diagnostics.Select(QualificationDiagnostic)),
            ("warnings", r.Warnings.Select(QualificationDiagnostic)),
            ("resources", r.Resources.Select(x => J(("id", x.Id), ("unit", x.Unit), ("used", N(x.Used)),
                ("capacity", N(x.Capacity)), ("sources", x.Sources.Select(Read)), ("remaining", N(x.Remaining)),
                ("withinCapacity", x.WithinCapacity)))), ("reads", r.Reads.Select(Read)),
            ("completedWeaponChecks", r.CompletedWeaponChecks.Select(Final)),
            ("completedMissileFlights", r.CompletedMissileFlights.Select(Flight)),
            ("completedWeaponTails", r.CompletedWeaponTails.Select(Tail)),
            ("evaluationQualification", evaluation?.Qualification is { } h ? J(("status", h.Status),
                ("reads", h.Reads.Select(Read)), ("capability", Capability(h.Capability))) : null));
        if (r.Scope == EveOrdinaryQualificationScope
            .SlotCapacityRigSizeHardpointsGroupsCpuPowergridCalibrationConventionalWeaponTailsAndEmptyDroneBay)
            result.Add("droneBay", EmptyDroneBay(r.DroneBay));
        return result;
    }
    private static object? Failure(EveOrdinaryQualificationFailure? f) => f is null ? null : J(
        ("kind", f.Kind), ("code", f.Code), ("message", f.Message), ("readIndex", f.ReadIndex),
        ("attempt", f.Attempt is { } a ? Read(a) : null), ("capability", Capability(f.Capability)),
        ("details", f.Details), ("issues", f.Issues), ("weaponContext", WeaponContext(f.WeaponContext)),
        ("reloadContext", Reload(f.ReloadContext)));
    private static object QualificationDiagnostic(EveOrdinaryQualificationDiagnostic d) => J(("code", d.Code),
        ("message", d.Message), ("instanceId", d.InstanceId), ("details", d.Details is { } x
            ? Details(x.FieldPath, x.TypeId, x.InstanceId, x.ResourceId, x.Used, x.Limit, x.SkillTypeId, x.Dependencies)
            : null), ("origin", d.Origin is { } s ? Slot(s) : null), ("sources", d.Sources.Select(Read)));
    private static object Read(EveNativeQualificationRead r) => J(("readIndex", r.ReadIndex), ("key", Key(r.Key)),
        ("slot", r.Slot), ("status", r.Status), ("value", N(r.Value)), ("fault", r.Fault), ("location", r.Location),
        ("source", Source(r.Source)), ("planOrdinal", r.PlanOrdinal));
    private static object Source(EveNativeQualificationSource s) => J(("item", s.Item.Id),
        ("definition", Definition(s.Definition)), ("unit", Unit(s.Unit)), ("explicitValue", Value(s.ExplicitValue)),
        ("origin", s.Origin), ("baseSource", Record(s.BaseSource)), ("modifiers", s.Modifiers.Select(Modifier)));
    private static object? Capability(EveNativeQualificationCapability? c) => c is null ? null : J(
        ("readIndex", c.ReadIndex), ("error", c.Error), ("location", c.Location), ("planOrdinal", c.PlanOrdinal));
    private static object? WeaponContext(EveOrdinaryWeaponFailureContext? c) => c is null ? null : J(
        ("pairPlan", PairPlanRef(c.PairPlan)), ("pair", PairRef(c.Pair)), ("operation", c.Operation),
        ("operandReads", c.OperandReads.Select(Read)), ("operands", Numbers(c.Operands)),
        ("attemptedValue", N(c.AttemptedValue)), ("arithmeticFault", c.ArithmeticFault));
    private static object Final(EveOrdinaryCompletedWeaponCheck f) => J(("pairPlan", PairPlanRef(f.PairPlan)),
        ("completedPair", CompletedPair(f.CompletedPair)), ("pair", PairRef(f.Pair)),
        ("installation", Module(f.Installation)), ("components", Numbers(f.Components)),
        ("cycleSeconds", N(f.CycleSeconds)), ("volleyDamage", N(f.VolleyDamage)),
        ("turret", f.Turret is { } t ? J(("optimalRange", N(t.OptimalRange)), ("tracking", N(t.Tracking)),
            ("signatureResolution", N(t.SignatureResolution)), ("falloff", N(t.Falloff))) : null),
        ("missile", f.Missile is { } m ? J(("explosionRadius", N(m.ExplosionRadius)),
            ("explosionVelocity", N(m.ExplosionVelocity)), ("damageReductionFactor", N(m.DamageReductionFactor)))
            : null), ("reads", f.Reads.Select(Read)));
    private static object Flight(EveOrdinaryCompletedMissileFlight f) => J(("pairPlan", PairRef(f.PairPlan.Pair)),
        ("finalWeapon", PairRef(f.FinalWeapon.Pair)), ("completedPair", CompletedPair(f.CompletedPair)),
        ("pair", PairRef(f.Pair)), ("installation", Module(f.Installation)),
        ("speedMetersPerSecond", N(f.SpeedMetersPerSecond)), ("lifetimeSeconds", N(f.LifetimeSeconds)),
        ("hitPoints", N(f.HitPoints)), ("signatureRadiusMeters", N(f.SignatureRadiusMeters)),
        ("reads", f.Reads.Select(Read)));
    private static object Tail(EveOrdinaryCompletedWeaponTail t) => J(("tailPlan", PairRef(t.TailPlan.PairPlan.Pair)),
        ("pairPlan", PairPlanRef(t.PairPlan)), ("completedPair", CompletedPair(t.CompletedPair)),
        ("pair", PairRef(t.Pair)), ("installation", Module(t.Installation)), ("final", PairRef(t.Final.Pair)),
        ("flight", t.Flight is { } f ? PairRef(f.Pair) : null), ("reload", Reload(t.Reload)), ("reason", t.Reason),
        ("nominalDps", N(t.NominalDps)), ("reads", t.Reads.Select(Read)));
    private static object? Reload(EveOrdinaryWeaponReloadResult? r) => r is null ? null : J(
        ("inputs", ReloadInputs(r.Inputs)), ("projection", ReloadProjection(r.Projection)),
        ("failure", r.Failure is { } f ? J(("kind", f.Kind), ("code", f.Code), ("message", f.Message),
            ("attemptedValue", N(f.AttemptedValue)), ("arithmeticFault", f.ArithmeticFault),
            ("details", f.Details), ("issues", f.Issues)) : null), ("pairPlan", PairPlanRef(r.PairPlan)),
        ("pair", PairRef(r.Pair)), ("installation", Module(r.Installation)), ("reads", r.Reads.Select(Read)),
        ("final", PairRef(r.Final.Pair)), ("succeeded", r.Succeeded));
    private static object ReloadInputs(EveOrdinaryWeaponReloadInputs i) => J(("final", PairRef(i.Final.Pair)),
        ("pairPlan", PairPlanRef(i.PairPlan)), ("pair", PairRef(i.Pair)), ("installation", Module(i.Installation)),
        ("capacityRead", Read(i.CapacityRead)), ("chargeVolumeRead", Read(i.ChargeVolumeRead)),
        ("reloadRead", Read(i.ReloadRead)), ("reads", i.Reads.Select(Read)));
    private static object? ReloadProjection(EveOrdinaryWeaponReloadProjection? p) => p is null ? null : J(
        ("magazineCubicMeters", N(p.MagazineCubicMeters)), ("chargeCubicMeters", N(p.ChargeCubicMeters)),
        ("magazineCharges", p.MagazineCharges), ("reloadSeconds", N(p.ReloadSeconds)),
        ("coldSustainedDps", N(p.ColdSustainedDps)), ("attributeKeys", p.AttributeKeys),
        ("scope", p.Scope), ("ruleVersion", p.RuleVersion));
}
