using NEngine.Admission.EveStaticData;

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
    // This entry point only expands ordinary declarations, never arithmetic formulas.
    public object? Formula => null;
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
