using NEngine.Admission.NativeFitting;

namespace NEngine.Host.Static.Output;

internal static partial class OrdinaryProjection
{
    internal static object? Planning(EveOrdinaryQualificationPlanningResult? r) => r is null ? null : J(
        ("plan", QualificationPlan(r.Plan)), ("error", r.Error is { } e ? J(("category", e.Category),
            ("path", e.Path), ("rootError", e.RootError is { } root ? J(("category", root.Category),
                ("path", root.Path)) : null)) : null), ("succeeded", r.Succeeded));
    private static object? QualificationPlan(EveOrdinaryQualificationPlan? p) => p is null ? null : J(
        ("application", J(("inputSha256", p.Application.Plan!.InputSha256),
            ("succeeded", p.Application.Succeeded))), ("instancePlan", PlanRef(p.InstancePlan)),
        ("installationValidation", PlanRef(p.InstallationValidation.Instances)), ("slots", p.Slots.Select(Slot)),
        ("rootPlan", J(("instancePlan", PlanRef(p.RootPlan.InstancePlan)),
            ("roots", p.RootPlan.Roots.Select(Root)), ("reloadSpans", p.RootPlan.ReloadSpans.Select(s => J(
                ("selectorOrdinal", s.SelectorOrdinal), ("moduleId", s.ModuleId), ("chargeId", s.ChargeId)))),
            ("rootPlanSha256", p.RootPlan.RootPlanSha256))), ("rigSize", Definition(p.RigSize)),
        ("groupPlan", Groups(p.GroupPlan)), ("weaponPlan", Weapons(p.WeaponPlan)),
        ("flightPlan", p.FlightPlan is { } flights ? J(("pairs", flights.Pairs.Select(FlightPlan))) : null),
        ("tailPlan", p.TailPlan is { } tails ? J(("pairs", tails.Pairs.Select(TailPlan))) : null));
    private static object? Groups(EveOrdinaryGroupQualificationPlan? p) => p is null ? null : J(
        ("hardpoints", p.Hardpoints.Select(h => J(("label", h.Label), ("attributeId", h.AttributeId),
            ("members", h.Members.Select(m => J(("origin", Module(m.Origin)),
                ("markerReference", EffectReference(m.MarkerReference)), ("markerSource", Effect(m.MarkerSource)))))))),
        ("groups", p.Groups.Select(g => J(("groupId", g.GroupId), ("ranges", g.Ranges.Select(r => J(
            ("attributeId", r.AttributeId), ("code", r.Code), ("members", r.Members.Select(Module)))))))));
    private static object? Weapons(EveOrdinaryWeaponQualificationPlan? p) => p is null ? null : J(
        ("chargeValidation", J(("inputSha256", p.ChargeValidation.Plan.InputSha256),
            ("binding", EveNativeStaticOutput.Binding(p.ChargeValidation.Plan.Binding)),
            ("subsetSha256", p.ChargeValidation.Plan.SubsetSha256),
            ("sourceManifestSha256", p.ChargeValidation.Plan.SourceManifestSha256),
            ("scope", p.ChargeValidation.Scope))),
        ("pairs", p.Pairs.Select(WeaponPlan)));
    private static object WeaponPlan(EveOrdinaryWeaponPairPlan p) => J(
        ("completedPair", CompletedPair(p.CompletedPair)),
        ("pair", PairRef(p.Pair)), ("installation", Module(p.Installation)), ("rootOffset", p.RootOffset),
        ("rootCount", p.RootCount), ("roots", p.Roots.Select(WeaponRoot)));
    private static object WeaponRoot(EveOrdinaryWeaponRoot r) => J(("root", Root(r.Root)),
        ("expectedUnit", r.ExpectedUnit));
    private static object FlightPlan(EveOrdinaryMissileFlightPairPlan p) => J(
        ("finalPairPlan", PairPlanRef(p.FinalPairPlan)), ("completedPair", CompletedPair(p.CompletedPair)),
        ("pair", PairRef(p.Pair)), ("installation", Module(p.Installation)), ("rootOffset", p.RootOffset),
        ("rootCount", p.RootCount), ("roots", p.Roots.Select(WeaponRoot)));
    private static object TailPlan(EveOrdinaryWeaponTailPairPlan p) => J(("precondition", Precondition(p.Precondition)),
        ("pairPlan", PairPlanRef(p.PairPlan)), ("flightPlan", p.FlightPlan is { } f ? PairRef(f.Pair) : null),
        ("rootOffset", p.RootOffset), ("rootCount", p.RootCount), ("roots", p.Roots.Select(WeaponRoot)));
    private static object Precondition(EveOrdinaryWeaponReloadPrecondition p) => J(
        ("pairPlan", PairPlanRef(p.PairPlan)), ("pair", PairRef(p.Pair)),
        ("completedPair", CompletedPair(p.CompletedPair)), ("installation", Module(p.Installation)),
        ("kind", p.Kind), ("reason", p.Reason));
}
