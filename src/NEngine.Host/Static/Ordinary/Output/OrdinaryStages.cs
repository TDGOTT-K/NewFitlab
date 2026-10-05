using NEngine.Admission.NativeFitting;

namespace NEngine.Host.Static.Output;

internal static partial class OrdinaryProjection
{
    internal static object? Charge(EveOrdinaryChargeResult? r) => r is null ? null : J(
        ("plan", PlanRef(r.Plan)), ("scope", r.Scope), ("status", r.Status),
        ("completedPairs", r.CompletedPairs.Select(CompletedPair)), ("attempts", r.Attempts.Select(Attempt)),
        ("validatedInputs", r.ValidatedInputs.Select(Attempt)), ("failure", ChargeFailure(r.Failure)));
    private static object Pair(EveOrdinaryChargePair p) => J(("pairIndex", p.PairIndex),
        ("moduleIndex", p.ModuleIndex), ("moduleInstanceIndex", p.ModuleInstanceIndex),
        ("chargeInstanceIndex", p.ChargeInstanceIndex), ("module", p.Module.Id), ("charge", p.Charge.Id),
        ("moduleDogma", Dogma(p.ModuleDogma)), ("chargeDogma", Dogma(p.ChargeDogma)),
        ("moduleTypeSource", Record(p.ModuleTypeSource)), ("chargeTypeSource", Record(p.ChargeTypeSource)));
    private static object CompletedPair(EveOrdinaryChargeCompletedPair p) => J(
        ("pair", Pair(p.Pair)), ("family", p.Family));
    private static object? Attempt(EveOrdinaryChargeAttempt? a) => a is null ? null : J(
        ("pair", PairRef(a.Pair)), ("instance", a.Instance.Id), ("instanceIndex", a.InstanceIndex),
        ("attributeId", a.AttributeId), ("expectedUnit", a.ExpectedUnit), ("raw", Raw(a.Raw)),
        ("definition", Definition(a.Definition)));
    private static object? ChargeFailure(EveOrdinaryChargeFailure? f) => f is null ? null : J(
        ("category", f.Category), ("code", f.Code), ("message", f.Message),
        ("details", f.Details is { } d ? Details(d.FieldPath, d.TypeId, d.InstanceId, d.ResourceId,
            d.Used, d.Limit, d.SkillTypeId, d.Dependencies) : null),
        ("issues", f.Issues?.Select(i => J(("code", i.Code), ("message", i.Message)))),
        ("pair", PairRef(f.Pair)), ("attempt", Attempt(f.Attempt)), ("barrier", f.Barrier));

    internal static object? Application(EveOrdinaryEffectResult? r) => r is null ? null : J(
        ("plan", EffectPlan(r.Plan)), ("error", EffectError(r.Error)), ("succeeded", r.Succeeded),
        ("coverage", r.Coverage.Select(Coverage)),
        ("semanticBindings", r.SemanticBindings.Select(EveNativeStaticOutput.SemanticBinding)),
        ("stateDiagnostics", r.StateDiagnostics.Select(d => J(("kind", d.Kind), ("reason", d.Reason),
            ("code", d.Code), ("message", d.Message), ("instanceId", d.InstanceId), ("details", d.Details),
            ("module", d.Module.Id), ("declaredState", State(d.DeclaredState)), ("moduleIndex", d.ModuleIndex),
            ("instanceIndex", d.InstanceIndex), ("dogmaSource", Record(d.DogmaSource)),
            ("typeSource", Record(d.TypeSource))))),
        ("installationValidation", Installation(r.InstallationValidation)),
        ("skillDiagnostics", r.SkillDiagnostics.Select(d => J(("diagnostic", Diagnostic(d.Diagnostic)),
            ("code", d.Code), ("message", d.Message), ("instanceId", d.InstanceId),
            ("details", Details(d.Details.FieldPath, d.Details.TypeId, d.Details.InstanceId, d.Details.ResourceId,
                d.Details.Used, d.Details.Limit, d.Details.SkillTypeId, d.Details.Dependencies)),
            ("origin", SkillOrigin(d.Origin))))), ("hullValidation", Hull(r.HullValidation)));
    private static object? EffectPlan(EveOrdinaryEffectPlan? p) => p is null ? null : J(
        ("instancePlan", PlanRef(p.InstancePlan)), ("inputSha256", p.InputSha256),
        ("binding", EveNativeStaticOutput.Binding(p.Binding)), ("subsetSha256", p.SubsetSha256),
        ("sourceManifestSha256", p.SourceManifestSha256), ("expansions", p.Expansions.Select(Expansion)),
        ("coverage", p.Coverage.Select(Coverage)),
        ("semanticBindings", p.SemanticBindings.Select(EveNativeStaticOutput.SemanticBinding)));
    private static object Expansion(EveDeclarativeEffectPlan p) => J(("inputSha256", p.InputSha256),
        ("binding", EveNativeStaticOutput.Binding(p.Binding)), ("subsetSha256", p.SubsetSha256),
        ("sourceManifestSha256", p.SourceManifestSha256), ("sourceId", p.SourceId), ("effectId", p.EffectId),
        ("state", p.State), ("effectSource", Record(p.EffectSource)),
        ("edges", p.Edges.Select(EveNativeStaticOutput.Edge)));
    private static object? EffectError(EveOrdinaryEffectError? e) => e is null ? null : J(
        ("category", e.Category), ("code", e.Code), ("path", e.Path), ("coverageIndex", e.CoverageIndex),
        ("declaration", EveNativeStaticOutput.EffectError(e.Declaration)));
    private static object Coverage(EveOrdinaryEffectCoverage c) => J(("instanceOrdinal", c.InstanceOrdinal),
        ("effectOrdinal", c.EffectOrdinal), ("sourceId", c.SourceId), ("typeId", c.TypeId), ("groupId", c.GroupId),
        ("categoryId", c.CategoryId), ("effectId", c.EffectId), ("name", c.Name),
        ("effectCategoryId", c.EffectCategoryId), ("isDefault", c.IsDefault), ("online", c.Online),
        ("overheated", c.Overheated), ("declaredState", State(c.DeclaredState)),
        ("typeDogmaSource", Record(c.TypeDogmaSource)), ("effectSource", Record(c.EffectSource)),
        ("state", c.State), ("targetCount", c.TargetCount), ("error", EffectError(c.Error)));
    private static object SkillOrigin(EveOrdinarySkillOrigin s) => J(("target", s.Target.Id), ("skill", s.Skill.Id),
        ("attributeId", s.AttributeId), ("levelAttributeId", s.LevelAttributeId),
        ("requiredSkill", Value(s.RequiredSkill)), ("requiredLevel", Value(s.RequiredLevel)),
        ("skillDefinition", Definition(s.SkillDefinition)), ("levelDefinition", Definition(s.LevelDefinition)),
        ("skillLevel", Value(s.SkillLevel)), ("skillLevelDefinition", Definition(s.SkillLevelDefinition)));

    private static object? Installation(EveInstallationValidationResult? r) => r is null ? null : J(
        ("instances", PlanRef(r.Instances)), ("slots", r.Slots.Select(Slot)),
        ("diagnostics", r.Diagnostics.Select(d => J(("kind", d.Kind), ("code", d.Code), ("message", d.Message),
            ("instanceId", d.InstanceId), ("details", d.Details is { } x ? Details(x.FieldPath, x.TypeId,
                x.InstanceId, x.ResourceId, x.Used, x.Limit, x.SkillTypeId, x.Dependencies) : null),
            ("origin", Module(d.Origin))))), ("succeeded", r.Succeeded));
    private static object Module(EveInstallationModule m) => J(("module", m.Module.Id),
        ("declaredState", State(m.DeclaredState)), ("moduleIndex", m.ModuleIndex), ("instanceIndex", m.InstanceIndex),
        ("instanceId", m.InstanceId), ("typeDogma", Dogma(m.TypeDogma)), ("typeSource", Record(m.TypeSource)),
        ("dogmaSource", Record(m.DogmaSource)));
    private static object Slot(EveInstallationSlotDescription s) => J(("origin", Module(s.Origin)),
        ("slot", s.Slot), ("slotIndex", s.SlotIndex), ("capacityAttributeId", s.CapacityAttributeId),
        ("markerReference", EffectReference(s.MarkerReference)), ("markerSource", Effect(s.MarkerSource)));
    private static object? Hull(EveOrdinaryHullResult? r) => r is null ? null : J(("plan", PlanRef(r.Plan)),
        ("scope", r.Scope), ("status", r.Status), ("checkedModules", r.CheckedModules.Select(HullModule)),
        ("diagnostics", r.Diagnostics.Select(d => J(("code", d.Code), ("message", d.Message),
            ("instanceId", d.InstanceId), ("details", HullDetails(d.Details)), ("origin", HullModule(d.Origin))))),
        ("sourceFault", HullFault(r.SourceFault)));
    private static object HullModule(EveOrdinaryHullModule m) => J(("module", m.Module.Id),
        ("moduleIndex", m.ModuleIndex), ("instanceIndex", m.InstanceIndex), ("instanceId", m.InstanceId),
        ("typeDogma", Dogma(m.TypeDogma)), ("rules", m.Rules.Select(r => J(("attributeId", r.AttributeId),
            ("kind", r.Kind), ("identifier", r.Identifier), ("value", Value(r.Value)),
            ("definition", Definition(r.Definition))))));
    private static object? HullDetails(EveOrdinaryHullDetails? d) => d is null ? null : Details(d.FieldPath,
        d.TypeId, d.InstanceId, d.ResourceId, d.Used, d.Limit, d.SkillTypeId, d.Dependencies);
    private static object? HullFault(EveOrdinaryHullSourceFault? f) => f is null ? null : J(("code", f.Code),
        ("message", f.Message), ("details", HullDetails(f.Details)), ("issues", f.Issues), ("module", f.Module.Id),
        ("moduleIndex", f.ModuleIndex), ("instanceIndex", f.InstanceIndex), ("instanceId", f.InstanceId),
        ("attributeId", f.AttributeId), ("value", Value(f.Value)), ("definition", Definition(f.Definition)));
}
