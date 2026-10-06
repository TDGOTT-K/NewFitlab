using NEngine.Admission.EveStaticData;
using NEngine.Dogma;
using NEngine.Kernel.Attributes;

namespace NEngine.Admission.NativeFitting;

public enum EveDeclarativeEffectState { RequiresAdapter, ResolvedNoTargets, ResolvedTargets }
public enum EveDeclarativeFailure { DataBinding, Source, Effect, Declaration, Operation, Selector, Payload }
public enum EveSemanticBindingState { UnverifiedSignature, BoundPayload, ResolvedNoMountedPayload }
public enum EveSemanticConsumerState { Unknown, UnsupportedLauncherConsumer, ConventionalMissileAttributeConsumer }
public enum EveSemanticExecutionState { NotEvaluated, RequiresRuntimeAdmissionAndActionValidation }

public sealed record EveDeclarativeEffectError(EveDeclarativeFailure Category, string Code, string Path,
    int? ModifierIndex, string Detail, EveStaticRecord? Source = null);
public sealed record EveDeclarativeEdge(string Id, string SourceId, int SourceAttribute, string TargetId,
    int TargetAttribute, int Operation, bool PenaltyEligible, int EffectId, string PenaltyGroup)
{
    // Public declarations cannot supply a formula; only the fixed internal producer binds one.
    public object? Formula => BoundFormula;
    internal AttributeFormula? BoundFormula { get; init; }
}
public sealed record EveDeclarativeSemanticBinding(string SourceId, int EffectId, int ModifierIndex,
    int TargetAttribute, EveSemanticBindingState BindingState, IReadOnlyList<string> TargetIds,
    EveSemanticConsumerState ConsumerState, EveSemanticExecutionState ExecutionState, string RuleVersion);

public sealed class EveDeclarativeEffectResult
{
    internal EveDeclarativeEffectResult(EveDeclarativeEffectPlan? expansion, EveDeclarativeEffectError? error,
        List<EveDeclarativeSemanticBinding> bindings)
    { Expansion = expansion; Error = error; SemanticBindings = bindings.AsReadOnly(); }
    public EveDeclarativeEffectPlan? Expansion { get; }
    public EveDeclarativeEffectError? Error { get; }
    public IReadOnlyList<EveDeclarativeSemanticBinding> SemanticBindings { get; }
    public bool Succeeded => Expansion is not null;
}

public sealed class EveDeclarativeEffectPlan
{
    internal EveDeclarativeEffectPlan(EveFitInstancePlan instances, AdmittedEveStaticData data,
        EveFitInstance source, EveEffectMetadata effect, List<EveDeclarativeEdge> edges,
        List<EveDeclarativeSemanticBinding> bindings)
    {
        InstancePlan = instances;
        SemanticBindings = bindings.AsReadOnly();
        InputSha256 = instances.InputSha256; Binding = data.Binding; SubsetSha256 = data.SubsetSha256;
        SourceManifestSha256 = data.SourceManifestSha256; SourceId = source.Id; EffectId = effect.Record.Id;
        EffectSource = effect.Record; Edges = edges.AsReadOnly();
        State = effect.Modifiers.Count == 0 ? EveDeclarativeEffectState.RequiresAdapter
            : edges.Count == 0 ? EveDeclarativeEffectState.ResolvedNoTargets
            : EveDeclarativeEffectState.ResolvedTargets;
    }
    // Only the admitted post-dispatch resource stage uses this fixed, non-declarative expansion.
    internal static EveDeclarativeEffectPlan OnlineResources(EveFitInstancePlan instances,
        AdmittedEveStaticData data, EveFitInstance module, EveEffectMetadata online)
        => new(instances, data, module, online);

    private EveDeclarativeEffectPlan(EveFitInstancePlan instances, AdmittedEveStaticData data,
        EveFitInstance module, EveEffectMetadata online)
    {
        InstancePlan = instances; SemanticBindings = Array.Empty<EveDeclarativeSemanticBinding>();
        InputSha256 = instances.InputSha256; Binding = data.Binding; SubsetSha256 = data.SubsetSha256;
        SourceManifestSha256 = data.SourceManifestSha256; SourceId = module.Id; EffectId = 16;
        EffectSource = online.Record;
        Edges = new List<EveDeclarativeEdge>
        {
            new(module.Id + ".cpu-load", module.Id, 50, module.ShipId, 49, 2, false, 16, "default"),
            new(module.Id + ".power-load", module.Id, 30, module.ShipId, 15, 2, false, 16, "default"),
        }.AsReadOnly();
        State = EveDeclarativeEffectState.ResolvedTargets;
    }
    // Only the ordinary dispatch's reviewed empty-declaration skill branch can create this expansion.
    internal static EveDeclarativeEffectPlan ImperativeMissileSkill(EveFitInstancePlan instances,
        AdmittedEveStaticData data, EveFitInstance source, EveEffectMetadata effect, int targetAttribute)
        => new(instances, data, source, effect, targetAttribute);

    private EveDeclarativeEffectPlan(EveFitInstancePlan instances, AdmittedEveStaticData data,
        EveFitInstance source, EveEffectMetadata effect, int targetAttribute)
        : this(instances, data, source, effect,
            EveImperativeMissileSkills.Edges(instances, source, effect.Record.Id, targetAttribute), [])
    {
        State = Edges.Count == 0 ? EveDeclarativeEffectState.ResolvedNoTargets
            : EveDeclarativeEffectState.ResolvedTargets;
    }

    // Only ordinary dispatch's specialization decision selects this fixed internal edge producer.
    internal static EveDeclarativeEffectPlan ImperativeMissileSpecialization(EveFitInstancePlan instances,
        AdmittedEveStaticData data, EveFitInstance source, EveEffectMetadata effect)
        => new(instances, data, source, effect, EveImperativeMissileSpecializations.Edges(instances, source, effect));

    // Only ordinary dispatch's reviewed cloaking skill decision selects this fixed edge producer.
    internal static EveDeclarativeEffectPlan ImperativeCloakingSkill(EveFitInstancePlan instances,
        AdmittedEveStaticData data, EveFitInstance source, EveEffectMetadata effect)
        => new(instances, data, source, effect, EveImperativeCloakingSkill.Edges(instances, source, effect));

    // Ordinary instance admission excludes drone targets; only its reviewed skill decision trusts this empty plan.
    internal static EveDeclarativeEffectPlan ImperativeCombatDroneSkill(EveFitInstancePlan instances,
        AdmittedEveStaticData data, EveFitInstance source, EveEffectMetadata effect)
        => new(instances, data, source, effect, new List<EveDeclarativeEdge>());

    // Only the validated pre-state local sensor branch can bind these six ordered ship edges.
    internal static EveDeclarativeEffectPlan LocalSensorBoost(EveFitInstancePlan instances,
        AdmittedEveStaticData data, EveFitInstance module, EveEffectMetadata effect)
        => new(instances, data, module, effect, EveLocalSensorBoostExpansion.Edges(module));

    // Only the validated pre-state stabilizer branch binds this fixed ship edge.
    internal static EveDeclarativeEffectPlan WarpStabilizer(EveFitInstancePlan instances,
        AdmittedEveStaticData data, EveFitInstance module, EveEffectMetadata effect)
        => new(instances, data, module, effect, EveOrdinaryWarpStabilizer.Edges(module));

    // Only the validated pre-state nullifier branch binds this fixed nonpenalty ship assignment.
    internal static EveDeclarativeEffectPlan Nullifier(EveFitInstancePlan instances,
        AdmittedEveStaticData data, EveFitInstance module, EveEffectMetadata effect)
        => new(instances, data, module, effect, EveOrdinaryNullifier.Edges(module));

    // Only validated post-state personal MJD dispatch binds this nonpenalty signature snapshot.
    internal static EveDeclarativeEffectPlan PersonalMicroJump(EveFitInstancePlan instances,
        AdmittedEveStaticData data, EveFitInstance module, EveEffectMetadata effect)
        => new(instances, data, module, effect, EveOrdinaryPersonalMicroJump.Edges(module));

    // Only ordinary dispatch's successful explicit propulsion binding selects this fixed producer.
    internal static EveDeclarativeEffectPlan Propulsion(EveFitInstancePlan instances, AdmittedEveStaticData data,
        EveFitInstance module, EveFitInstance ship, EveEffectMetadata effect)
        => new(instances, data, module, effect, EvePropulsionExpansion.Edges(module, ship, effect.Record.Id));

    private EveDeclarativeEffectPlan(EveFitInstancePlan instances, AdmittedEveStaticData data,
        EveFitInstance source, EveEffectMetadata effect, List<EveDeclarativeEdge> edges)
        : this(instances, data, source, effect, edges, [])
    {
        State = edges.Count == 0 ? EveDeclarativeEffectState.ResolvedNoTargets
            : EveDeclarativeEffectState.ResolvedTargets;
    }

    internal static EveDeclarativeEffectPlan PilotMissileDamage(EveFitInstancePlan instances,
        AdmittedEveStaticData data, EveFitInstance module, EveEffectMetadata effect)
        => new(instances, data, module, effect,
            new AttributeFormula(FormulaOp.Slot, Reference: new("pilot", 212), RequirePositive: true));

    private EveDeclarativeEffectPlan(EveFitInstancePlan instances, AdmittedEveStaticData data,
        EveFitInstance module, EveEffectMetadata effect, AttributeFormula formula)
        : this(instances, data, module, effect, new[] { 114, 116, 117, 118 }.Select(attribute =>
            new EveDeclarativeEdge($"{module.Id}.pilot-missile-damage.{attribute}", module.OtherId!, 212,
                module.OtherId!, attribute, 4, false, 763, "default") { BoundFormula = formula }).ToList(), [])
    {
        State = EveDeclarativeEffectState.ResolvedTargets;
        IsPilotMissileDamage = true;
        // Frozen binding uses literal edge763; its real data trigger is the original effect101 record.
        EffectId = 763;
    }

    internal bool IsPilotMissileDamage { get; }
    public string InputSha256 { get; }
    internal EveFitInstancePlan InstancePlan { get; }
    public IReadOnlyList<EveDeclarativeSemanticBinding> SemanticBindings { get; }
    public EveStaticDataBinding Binding { get; }
    public string SubsetSha256 { get; }
    public string SourceManifestSha256 { get; }
    public string SourceId { get; }
    public int EffectId { get; }
    public EveStaticRecord EffectSource { get; }
    public IReadOnlyList<EveDeclarativeEdge> Edges { get; }
    public EveDeclarativeEffectState State { get; }
}

internal sealed class EveDeclarativeException(EveDeclarativeEffectError error) : Exception(error.Detail)
{
    internal EveDeclarativeEffectError Error { get; } = error;
}
